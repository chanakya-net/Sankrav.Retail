import Foundation
import Observation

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
    private(set) var phoneEnabled = false
    private(set) var phoneUnavailable = false
    private(set) var logoutIncomplete = false
    private(set) var deletionNotice: String?
    @ObservationIgnored private var availabilityTask: Task<Void, Never>?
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
    private(set) var deletionRequested = false
    var identity = IdentityForm()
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
    @ObservationIgnored private var inForeground = true

    var sessionService: MerchantSession { session }

    init(session: MerchantSession) {
        self.session = session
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
                self.loadAvailability()
            }
        }
    }

    func changeActivity(active: Bool) {
        inForeground = active
        if active {
            if destination == .identity { loadAvailability() }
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

    func navigate(_ step: IdentityStep) {
        guard !busy else { return }
        notice = nil
        identity.move(to: step)
    }

    func login() {
        guard !busy else { return }
        guard let name = identity.identifier.nonempty, !identity.password.isEmpty else {
            notice = "validation_failed"
            return
        }
        let secret = identity.password
        execute {
            let account = try await self.session.passwordLogin(identifier: name, password: secret)
            try await self.open(account)
        }
    }

    func sendEmail(_ purpose: EmailPurpose) {
        guard identity.validEmail else {
            notice = "invalid_email"
            return
        }
        execute {
            try await self.session.sendEmail(purpose, to: self.identity.email.trimmed)
            self.identity.move(to: .inbox(purpose))
        }
    }

    func sendCode(_ purpose: PhonePurpose) {
        guard phoneEnabled else {
            notice = "phone_unavailable"
            return
        }
        guard let number = identity.phone.nonempty else {
            notice = "invalid_phone"
            return
        }
        if case .code(_, let challenge) = identity.step, challenge.resendAllowedAt > .now { return }
        execute {
            let challenge = try await self.session.requestCode(purpose, number: number)
            self.identity.move(to: .code(purpose, challenge))
        }
    }

    func verifyCode(_ purpose: PhonePurpose, challenge: PhoneChallenge) {
        guard phoneEnabled else {
            notice = "phone_unavailable"
            return
        }
        guard identity.step == .code(purpose, challenge) else { return }
        execute {
            let input = try self.identity.confirmation(purpose, challenge: challenge)
            let account = try await self.session.confirmCode(input)
            try await self.open(account)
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

    func requestDeletion() {
        guard let account, !deletionRequested else { return }
        if let retryAt, retryAt > .now {
            deletionNotice = "throttled"
            return
        }
        deletionNotice = "loading"
        execute {
            do {
                try await self.session.requestDeletion(for: account)
                self.deletionRequested = true
                self.deletionNotice = "deletion_requested"
            } catch {
                self.deletionNotice = (error as? MerchantFailure)?.message ?? "error_generic"
                throw error
            }
        }
    }

    func dismissDeletionNotice() {
        deletionNotice = nil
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
            let next = try await self.session.switchShop(membership.shopId, for: account)
            try await self.open(next)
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
            let result = try await self.session.createFirstShop(body, for: account)
            try await self.route(result)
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

    func expireSessionFromWorkspace() {
        resetIdentity()
        notice = "session_expired"
    }

    private func open(_ account: Account) async throws {
        self.account = account
        identity = IdentityForm()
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

    func loadAvailability() {
        availabilityTask?.cancel()
        availabilityTask = Task { [weak self, session] in
            let enabled = await session.phoneAvailability()
            guard let self, !Task.isCancelled, self.destination == .identity else { return }
            self.phoneUnavailable = enabled == nil
            self.phoneEnabled = enabled == true
            if enabled != true {
                switch self.identity.step {
                case .phone, .code: self.notice = "phone_unavailable"
                default: break
                }
            } else if self.notice == "phone_unavailable" {
                self.notice = nil
            }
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
        destination = .identity
        resetTrial()
        identity = IdentityForm()
        shop = ShopDraft()
        account = nil
        deletionRequested = false
        deletionNotice = nil
        loadAvailability()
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
            defer { busy = false }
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
        case .expired, .superseded:
            if destination != .identity { resetIdentity() }
            notice = "session_expired"
            return
        case .rejected(_, "Shop.GstLookupExpired", _, _):
            shop.step = .registration
        case .rejected(_, "Shop.SelectExistingShop", _, _):
            destination = .recovery
        case .rejected(_, "Auth.PhoneEnrollmentUnavailable", _, _):
            phoneEnabled = false
            identity.move(to: .login)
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
