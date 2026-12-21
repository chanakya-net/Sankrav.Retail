import Foundation
import Observation
import UIKit

enum Destination: Equatable {
    case startup
    case identity
    case selection([Membership])
    case shop
    case recovery
    case uncertain
    case trial
}

@MainActor @Observable
final class RetailModel {
    private let session: MerchantSession
    private(set) var destination = Destination.startup
    private(set) var account: Account?
    private(set) var busy = false
    @ObservationIgnored private let browser: any AccountPresenting
    @ObservationIgnored private var browserID: UUID?
    @ObservationIgnored private var returnLink: URL?
    @ObservationIgnored private var guidedURL: URL?
    private(set) var logoutIncomplete = false
    var notice: String?
    private(set) var retryAt: Date?
    private(set) var trial = TrialState.loading
    var products = ProductsState()
    @ObservationIgnored var productTask: Task<Void, Never>?
    @ObservationIgnored var productDraftTask: Task<Void, Never>?
    @ObservationIgnored var productCooldown: Task<Void, Never>?
    var dashboard = DashboardState()
    var subscription = SubscriptionViewState()
    var parties = PartiesState() {
        didSet { recordEditChange(from: oldValue) }
    }
    var shop = ShopDraft() {
        didSet { if destination == .shop { saveShopEdit() } }
    }
    @ObservationIgnored var draftTask: Task<Void, Never>?
    @ObservationIgnored var shopTask: Task<Void, Never>?
    var consent = false
    var billingName = ""
    var showingShopPicker = false
    @ObservationIgnored private var poll: Task<Void, Never>?
    @ObservationIgnored var dashboardTask: Task<Void, Never>?
    @ObservationIgnored var workspaceTasks = WorkspaceTasks()
    @ObservationIgnored private var attempts = 0
    @ObservationIgnored private var inForeground = false

    var sessionService: MerchantSession { session }

    init(session: MerchantSession, browser: any AccountPresenting = AccountBrowser()) {
        self.session = session
        self.browser = browser
    }

    var dashboardShop: Membership? {
        guard destination == .trial, case .active = trial else { return nil }
        return account?.shop
    }

    func start() {
        guard destination == .startup else { return }
        execute {
            if let account = try await self.session.restore() {
                try await self.open(account)
            } else {
                self.destination = .identity
                await self.session.flushSignOuts()
            }
        }
    }

    func changeActivity(active: Bool) {
        inForeground = active
        if active {
            resumeBrowser()
            Task { await session.flushSignOuts() }
            guard destination == .trial else { return }
            if dashboardShop != nil, !subscription.loading { refreshSubscription() }
            switch trial {
            case .pending, .affiliation(.applied), .affiliation(.awaitingConsentRead): refreshTrial()
            case .affiliation(.consent(let detail)) where detail.status == "Accepted": refreshTrial()
            default: break
            }
        } else {
            poll?.cancel()
        }
    }

    func login() {
        guard !busy else { return }
        resetBrowser()
        let intent: OwnerIntent? = notice == "account_mfa" ? .signIn : nil
        let retry = notice == "account_unavailable"
        execute {
            if retry, let session = try await self.session.restore() {
                try await self.open(session)
            } else {
                try await self.launch(intent)
            }
        }
    }

    func openAccount() {
        execute {
            let url = try await self.session.accountPortal()
            if !(await UIApplication.shared.open(url)) { throw MerchantFailure.unconfigured }
        }
    }

    private func launch(_ owner: OwnerIntent?) async throws {
        try await presentBrowser(session.beginLogin(owner))
    }

    private func resetBrowser() {
        guidedURL = nil
        browserID = nil
        browser.cancel()
    }

    func resumeBrowser() {
        guard !busy, inForeground, let url = guidedURL, let id = browserID else { return }
        execute(ignoreBackoff: true) {
            guard self.browserID == id else { return }
            try await self.presentBrowser(url)
        }
    }

    private func presentBrowser(_ url: URL) async throws {
        resetBrowser()
        guidedURL = url
        let id = UUID()
        browserID = id
        let completion: @MainActor (URL?) -> Void = { [weak self] result in
            guard let self, self.browserID == id else { return }
            self.browserID = nil
            if let result {
                self.returned(result)
            } else {
                Task { try? await self.session.cancelLogin(matching: url) }
            }
        }
        // The prior authentication sheet can still be dismissing when its callback arrives.
        for attempt in 0...1 {
            guard inForeground, browserID == id else { return }
            switch browser.present(url, completion: completion) {
            case .deferred: return
            case .started:
                guidedURL = nil
                return
            case .refused:
                if attempt == 0 { try await Task.sleep(for: .milliseconds(350)) }
            }
        }
        resetBrowser()
        try await session.cancelLogin(matching: url)
        throw MerchantFailure.rejected(status: 503, code: "Account.AccessUnavailable", retryAfter: nil)
    }

    func returned(_ url: URL) {
        guard RetailLinks.code(url) != nil else { return }
        returnLink = url
        consumeReturn()
    }

    private func consumeReturn() {
        guard let url = returnLink, !busy, destination != .startup, !logoutIncomplete else { return }
        returnLink = nil
        let prior = notice
        execute(ignoreBackoff: true) {
            switch try await self.session.finishLogin(url) {
            case nil: self.notice = prior
            case .guidance(let message):
                self.resetBrowser()
                self.notice = message
            case .guideFirstShop(let url): try await self.presentBrowser(url)
            case .signedIn(let account, let intent):
                self.resetBrowser()
                try await self.resume(account, intent)
            }
        }
    }

    private func resume(_ account: Account, _ intent: OwnerIntent?) async throws {
        self.account = account
        switch intent {
        case .select(_, let shop) where account.memberships.contains(where: { $0.shopId == shop }):
            destination = .selection(account.memberships)
            try await open(session.switchShop(shop, for: account))
        case .create(_, let body) where account.memberships.isEmpty && body.gstLookupId == nil:
            shop.restore(body)
            shop.step = .review
            destination = .shop
            try await route(session.createFirstShop(body, for: account))
        default: try await open(account)
        }
    }

    func logout() {
        guard !busy else { return }
        resetIdentity()
        execute(ignoreBackoff: true) {
            do {
                try await self.session.signOut()
                self.logoutIncomplete = false
            } catch MerchantFailure.storage {
                self.logoutIncomplete = true
                throw MerchantFailure.storage
            }
        }
    }

    var canSwitchShop: Bool {
        guard let account, account.shop != nil, account.memberships.count > 1 else { return false }
        switch destination {
        case .trial, .uncertain, .recovery, .shop: return true
        case .startup, .identity, .selection: return false
        }
    }

    func chooseShop() {
        guard !busy, canSwitchShop else { return }
        showingShopPicker = true
    }

    func select(_ membership: Membership) {
        guard !busy, let account else { return }
        let switching = showingShopPicker
        if switching {
            guard canSwitchShop, account.memberships.contains(membership),
                membership.shopId != account.activeShopID
            else { return }
        } else {
            guard case .selection(let available) = destination, available.contains(membership) else { return }
        }
        execute {
            if switching {
                self.destination = .selection(account.memberships)
                self.resetTrial()
            }
            do {
                let next = try await self.session.switchShop(membership.shopId, for: account)
                try await self.open(next)
            } catch MerchantFailure.rejected(403, "Account.SecondFactorNeeded", _, _) {
                self.notice = "account_mfa"
                try await self.launch(.select(account.userID, membership.shopId))
            }
        }
    }

    func lookup() {
        guard let account, !busy else { return }
        let gstin = shop.normalizedGST
        guard GSTRegistration.valid(gstin) else {
            notice = "gst_invalid"
            return
        }
        execute {
            let result = try await self.session.lookupGST(gstin, for: account)
            self.shop.acceptLookup(result)
        }
    }

    func manualDetails() {
        guard !busy else { return }
        notice = nil
        do {
            try shop.enterManually()
        } catch {
            show(error)
        }
    }

    func shopStep(_ step: ShopStep) {
        guard !busy, step.rawValue <= shop.step.rawValue || shop.step == .details else { return }
        notice = nil
        do {
            if step == .review { _ = try shop.payload() }
            shop.step = step
        } catch {
            show(error)
        }
    }

    func saveShop() {
        guard let account, destination == .shop, shop.step == .review else { return }
        execute {
            let body = try self.shop.payload()
            do {
                let result = try await self.session.createFirstShop(body, for: account)
                try await self.route(result)
            } catch MerchantFailure.rejected(403, "Account.SecondFactorNeeded", _, _) {
                self.notice = "account_mfa"
                try await self.launch(.create(account.userID, body))
            }
        }
    }

    func recover() {
        guard let account else { return }
        execute {
            let result = try await self.session.recoverFirstShop(for: account)
            try await self.route(result)
        }
    }

    func refreshTrial() {
        guard let account, destination == .trial else { return }
        execute {
            self.consent = false
            let state = try await self.session.trial(for: account)
            try await self.present(state)
        }
    }

    func selectBilling(_ account: BillingAccount) {
        guard !busy, case .affiliation(.accounts(let accounts)) = trial, accounts.contains(account) else { return }
        trial = .affiliation(.confirm(account))
    }

    func link(_ action: BillingAction) {
        guard let account, case .affiliation(let state) = trial else { return }
        switch (state, action) {
        case (.interrupted(let saved), _) where saved.action == action: break
        case (.accounts, .create): break
        case (.confirm(let expected), .request(let target)) where expected == target: break
        case (.consent(let detail), .decide(let request, let decision))
        where request == detail.request && decision.allowed(for: detail.status): break
        default: return
        }
        execute {
            let result = try await self.session.link(action, for: account)
            try await self.present(.affiliation(result))
        }
    }

    func acceptTrial() {
        guard let account, consent, case .eligible(let preview, _) = trial, destination == .trial else { return }
        execute {
            self.consent = false
            self.trial = .pending(nil)
            let result = try await self.session.acceptTrial(preview, for: account)
            try await self.present(result)
        }
    }

    func retryTrial() {
        guard let account, trial == .uncertain, destination == .trial else { return }
        execute {
            let result = try await self.session.retryTrial(for: account)
            try await self.present(result)
        }
    }

    func matchesActiveScope(_ expected: Account) -> Bool {
        account?.userID == expected.userID
            && account?.sessionID == expected.sessionID
            && account?.activeShopID == expected.activeShopID
    }

    func expireSessionFromWorkspace(_ failure: MerchantFailure = .expired) {
        resetIdentity()
        notice = failure == .secondFactor ? "account_mfa" : "session_expired"
    }

    private func open(_ account: Account) async throws {
        self.account = account
        destination = .uncertain
        try await route(session.openShops(for: account))
    }

    private func route(_ result: ShopDestination) async throws {
        switch result {
        case .create:
            guard let account else { throw MerchantFailure.expired }
            shop = try await session.restoreShopEdit(for: account)
            destination = .shop
        case .busy(let draft):
            shop.restore(draft)
            shop.step = draft.gstLookupId == nil ? .review : .registration
            notice = "sub_authority_busy"
            destination = .shop
        case .expired(let draft):
            shop.restore(draft)
            notice = "gst_expired"
            destination = .shop
        case .select(let choices): destination = .selection(choices)
        case .recovery: destination = .recovery
        case .uncertain: destination = .uncertain
        case .current(let current):
            account = current
            shopTask?.cancel()
            destination = .trial
            shop = ShopDraft()
            resetTrial()
            try await present(session.trial(for: current))
        }
    }

    private func present(_ result: TrialState) async throws {
        poll?.cancel()
        if case .active = result, let account {
            let restored = try await session.restoreEdits(for: account)
            let catalogue = try await session.restoreProducts(for: account)
            guard matchesActiveScope(account) else { return }
            products = catalogue
            parties = restored
            trial = result
            dashboard = DashboardState()
            loadDashboard()
            refreshSubscription()
            return
        }
        trial = result
        guard inForeground, attempts < 20 else { return }
        switch result {
        case .pending, .affiliation(.applied): break
        case .affiliation(.consent(let consent)) where consent.status == "Accepted": break
        default: return
        }
        attempts += 1
        poll = Task { [weak self] in
            try? await Task.sleep(for: .seconds(2))
            guard !Task.isCancelled else { return }
            self?.refreshTrial()
        }
    }

    private func resetTrial() {
        showingShopPicker = false
        poll?.cancel()
        dashboardTask?.cancel()
        resetWorkspace()
        dashboard = DashboardState()
        attempts = 0
        billingName = ""
        trial = .loading
        consent = false
    }

    private func resetIdentity() {
        resetBrowser()
        destination = .identity
        resetTrial()
        shop = ShopDraft()
        account = nil
    }

    private func execute(ignoreBackoff: Bool = false, _ action: @escaping @MainActor () async throws -> Void) {
        guard !busy else { return }
        if !ignoreBackoff, let retryAt, retryAt > .now {
            notice = "throttled"
            return
        }
        busy = true
        notice = nil
        Task {
            defer {
                busy = false
                consumeReturn()
            }
            do {
                try await action()
            } catch {
                show(error)
            }
        }
    }

    private func show(_ error: Error) {
        if destination == .startup { resetIdentity() }
        guard let failure = error as? MerchantFailure else {
            notice = "error_generic"
            return
        }
        switch failure {
        case .expired, .superseded, .secondFactor:
            expireSessionFromWorkspace(failure)
            return
        case .rejected(_, "Shop.GstLookupExpired", _, _):
            shop.step = .registration
        case .rejected(_, "Shop.SelectExistingShop", _, _):
            destination = .recovery
        case .rejected(403, "Billing.AccountAccessDenied", _, _) where destination == .trial:
            trial = .affiliation(.review)
        case .rejected(403, _, _, _) where destination == .trial:
            trial = .denied
        default: break
        }
        notice = failure.message
        if let delay = failure.retryAt { retryAt = delay }
    }
}
