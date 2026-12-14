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
    private(set) var notice: String?
    private(set) var retryAt: Date?
    private(set) var trial = TrialState.loading
    private(set) var dashboard = DashboardState()
    var subscription = SubscriptionViewState()
    var parties = PartiesState()
    private(set) var deletionRequested = false
    var identity = IdentityForm()
    var shop = ShopDraft()
    var consent = false
    var billingName = ""
    @ObservationIgnored private var poll: Task<Void, Never>?
    @ObservationIgnored private var dashboardTask: Task<Void, Never>?
    @ObservationIgnored var subscriptionTask: Task<Void, Never>?
    @ObservationIgnored var customersTask: Task<Void, Never>?
    @ObservationIgnored var suppliersTask: Task<Void, Never>?
    @ObservationIgnored var partyLookupTask: Task<Void, Never>?
    @ObservationIgnored var partyWriteTask: Task<Void, Never>?
    @ObservationIgnored var customerDraftGeneration: UInt64 = 0
    @ObservationIgnored var supplierDraftGeneration: UInt64 = 0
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
        guard phoneEnabled, let number = identity.phone.nonempty else {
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
        guard phoneEnabled, identity.step == .code(purpose, challenge) else { return }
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
            try await self.session.signOut()
        }
    }

    func requestDeletion() {
        guard let account, !deletionRequested else { return }
        execute {
            try await self.session.requestDeletion(for: account)
            self.deletionRequested = true
        }
    }

    func chooseShop() {
        guard !busy, let account, account.memberships.count > 1 else { return }
        resetTrial()
        destination = .selection(account.memberships)
        notice = nil
    }

    func select(_ membership: Membership) {
        guard let account, case .selection(let available) = destination, available.contains(membership) else { return }
        execute {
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
            self.present(state)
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
            self.present(.affiliation(result))
        }
    }

    func acceptTrial() {
        guard let account, consent, case .eligible(let preview, _) = trial, destination == .trial else { return }
        execute {
            self.consent = false
            self.trial = .pending(nil)
            let result = try await self.session.acceptTrial(preview, for: account)
            self.present(result)
        }
    }

    func retryTrial() {
        guard let account, trial == .uncertain, destination == .trial else { return }
        execute {
            let result = try await self.session.retryTrial(for: account)
            self.present(result)
        }
    }

    func refreshDashboard() {
        loadDashboard()
    }

    func selectDashboardPeriod(_ period: DashboardPeriod) {
        let cal = Calendar(identifier: .gregorian)
        let today = cal.startOfDay(for: .now)
        var next = dashboard
        next.period = period
        if period == .custom && next.customFrom == nil {
            next.customFrom = cal.date(byAdding: .day, value: -6, to: today)
            next.customTo = today
        }
        next.alertsPage = 1
        next.selectedBarIndex = nil
        next.errorKey = nil
        dashboard = next
        loadDashboard()
    }

    func selectDashboardCustomDates(from: Date, to: Date) {
        var next = dashboard
        next.period = .custom
        next.customFrom = from
        next.customTo = to
        next.alertsPage = 1
        next.selectedBarIndex = nil
        next.errorKey = nil
        dashboard = next
        loadDashboard()
    }

    func selectDashboardChartMode(_ mode: DashboardChartMode) {
        dashboard.chartMode = mode
        dashboard.selectedBarIndex = nil
    }

    func selectDashboardBar(_ index: Int) {
        dashboard.selectedBarIndex = index
    }

    func setDashboardAlertsPage(_ page: Int) {
        dashboard.alertsPage = max(1, page)
    }

    func toggleDashboardDetails() {
        dashboard.detailsExpanded.toggle()
    }

    private func loadDashboard() {
        guard let active = account, dashboardShop != nil else { return }
        dashboardTask?.cancel()
        guard DashboardFormat.isRoleAllowed(active.shop?.role) else {
            dashboard = DashboardState(restricted: true)
            return
        }
        guard
            let range = DashboardFormat.resolveRange(
                period: dashboard.period,
                customFrom: dashboard.customFrom,
                customTo: dashboard.customTo
            )
        else { return }
        dashboard.loading = true
        dashboard.restricted = false
        dashboard.errorKey = nil
        dashboardTask = Task { [weak self, session] in
            do {
                let overview = try await session.dashboard(from: range.from, to: range.to, for: active)
                guard let self, !Task.isCancelled, self.matchesScope(active) else { return }
                self.dashboard.loading = false
                self.dashboard.errorKey = nil
                self.dashboard.overview = overview
                self.dashboard.alertsPage = 1
            } catch {
                guard let self, !Task.isCancelled, self.matchesScope(active) else { return }
                self.handleDashboardError(error)
            }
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

    private func matchesScope(_ expected: Account) -> Bool {
        matchesActiveScope(expected)
    }

    private func handleDashboardError(_ error: Error) {
        dashboard.loading = false
        guard let failure = error as? MerchantFailure else {
            dashboard.errorKey = "dashboard_load_failed"
            return
        }
        switch failure {
        case .expired:
            resetIdentity()
            notice = "session_expired"
        case .superseded:
            return
        default:
            dashboard.errorKey = failure.message
        }
    }

    private func open(_ account: Account) async throws {
        self.account = account
        identity = IdentityForm()
        destination = .uncertain
        try await route(session.openShops(for: account))
    }

    private func route(_ result: ShopDestination) async throws {
        switch result {
        case .create: destination = .shop
        case .expired(let draft):
            shop.restore(draft)
            notice = "gst_expired"
            destination = .shop
        case .select(let choices): destination = .selection(choices)
        case .recovery: destination = .recovery
        case .uncertain: destination = .uncertain
        case .current(let current):
            account = current
            shop = ShopDraft()
            resetTrial()
            destination = .trial
            present(try await session.trial(for: current))
        }
    }

    private func present(_ result: TrialState) {
        poll?.cancel()
        trial = result
        if case .active = result {
            dashboard = DashboardState()
            loadDashboard()
            refreshSubscription()
            return
        }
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

    private func loadAvailability() {
        Task { [weak self, session] in
            let enabled = await session.phoneEnabled()
            guard let self, self.destination == .identity else { return }
            self.phoneEnabled = enabled
        }
    }

    private func resetTrial() {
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
        resetTrial()
        identity = IdentityForm()
        shop = ShopDraft()
        account = nil
        destination = .identity
        deletionRequested = false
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
        case .rejected(_, "Shop.GstLookupExpired", _):
            shop.step = .registration
        case .rejected(_, "Shop.SelectExistingShop", _):
            destination = .recovery
        case .rejected(_, "Auth.PhoneEnrollmentUnavailable", _):
            phoneEnabled = false
            identity.move(to: .login)
        case .rejected(403, _, _) where destination == .trial:
            trial = .denied
        default: break
        }
        notice = failure.message
        if let delay = failure.retryAt { retryAt = delay }
    }
}
