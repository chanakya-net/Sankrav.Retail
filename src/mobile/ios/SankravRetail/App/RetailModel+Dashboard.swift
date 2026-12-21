import Foundation

extension RetailModel {
    func refreshDashboard() {
        loadDashboard()
    }

    func selectDashboardPeriod(_ period: DashboardPeriod) {
        let cal = Calendar(identifier: .gregorian)
        let today = DashboardFormat.businessDay(.now, zone: account?.shop?.businessZone ?? .gmt)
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

    func loadDashboard() {
        guard let active = account, dashboardShop != nil else { return }
        dashboardTask?.cancel()
        dashboard.loading = false
        guard DashboardFormat.isRoleAllowed(active.shop?.role) else {
            dashboard = DashboardState(restricted: true)
            return
        }
        guard
            let range = DashboardFormat.resolveRange(
                period: dashboard.period,
                today: DashboardFormat.businessDay(.now, zone: active.shop?.businessZone ?? .gmt),
                customFrom: dashboard.customFrom,
                customTo: dashboard.customTo
            )
        else {
            dashboard.overview = nil
            return
        }
        if dashboard.overview?.startDate != range.from || dashboard.overview?.endDate != range.to {
            dashboard.overview = nil
        }
        dashboard.loading = true
        dashboard.restricted = false
        dashboard.errorKey = nil
        dashboardTask = Task { [weak self, session = sessionService] in
            do {
                let overview = try await session.dashboard(from: range.from, to: range.to, for: active)
                guard let self, !Task.isCancelled, self.matchesActiveScope(active) else { return }
                self.dashboard.loading = false
                self.dashboard.errorKey = nil
                self.dashboard.overview = overview
                self.dashboard.alertsPage = 1
            } catch {
                guard let self, !Task.isCancelled, self.matchesActiveScope(active) else { return }
                self.handleDashboardError(error)
            }
        }
    }

    private func handleDashboardError(_ error: Error) {
        dashboard.loading = false
        guard let failure = error as? MerchantFailure else {
            dashboard.errorKey = "dashboard_load_failed"
            return
        }
        switch failure {
        case .expired, .secondFactor, .superseded:
            expireSessionFromWorkspace(failure)
        case .rejected(403, _, _, _):
            dashboard.overview = nil
            dashboard.errorKey = failure.message
        default:
            dashboard.errorKey = failure.message
        }
    }
}
