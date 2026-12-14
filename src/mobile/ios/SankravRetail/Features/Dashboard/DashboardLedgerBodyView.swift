import SwiftUI

struct DashboardLedgerBodyView: View {
    @Environment(RetailModel.self) private var model
    @Environment(\.brand) private var brand
    let shopName: String
    let compact: Bool
    let wideBody: Bool

    var body: some View {
        if model.dashboard.restricted {
            ScrollView {
                GroupedSection(header: "dashboard_title") {
                    Notice(key: "access_denied", tone: .attention)
                }
                .padding(Measure.medium)
            }
        } else if let overview = model.dashboard.overview, wideBody {
            wideTwoPaneDashboard(overview)
        } else {
            ZStack(alignment: .bottomTrailing) {
                compactSingleColumnDashboard(showPeriodToggle: compact || !wideBody)

            }
        }
    }

    private func wideTwoPaneDashboard(_ overview: DashboardOverviewDTO) -> some View {
        return VStack(spacing: Measure.none) {
            statusBanners
            GeometryReader { geo in
                let usable = max(Measure.none, geo.size.width - Measure.medium * 2 - Measure.hingeGap)
                let leftWidth = usable * 0.456
                let rightWidth = usable - leftWidth
                HStack(alignment: .top, spacing: Measure.hingeGap) {
                    leftPane(overview: overview)
                        .frame(width: leftWidth)
                    rightPane(overview: overview)
                        .frame(width: rightWidth)
                }
                .padding(.horizontal, Measure.medium)
            }
        }
    }

    private func leftPane(overview: DashboardOverviewDTO) -> some View {
        ScrollView {
            VStack(alignment: .leading, spacing: Measure.medium) {
                if model.dashboard.period == .custom {
                    DashboardCustomRangeCard(dashboard: model.dashboard) { from, to in
                        model.selectDashboardCustomDates(from: from, to: to)
                    }
                }
                HeroEarningsCardView(
                    shopName: shopName,
                    overview: overview,
                    detailsExpanded: model.dashboard.detailsExpanded
                ) { model.toggleDashboardDetails() }

                SecondaryKpiGridView(overview: overview)
            }
            .padding(.vertical, Measure.medium)
        }
        .refreshable { model.refreshDashboard() }
    }

    private func rightPane(overview: DashboardOverviewDTO) -> some View {
        ScrollView {
            VStack(alignment: .leading, spacing: Measure.medium) {
                DashboardChartCardView(
                    overview: overview,
                    mode: model.dashboard.chartMode,
                    selectedIndex: model.dashboard.selectedBarIndex,
                    onModeChange: { model.selectDashboardChartMode($0) },
                    onSelectBar: { model.selectDashboardBar($0) }
                )
                NeedsAttentionCardView(
                    alerts: overview.alerts,
                    page: model.dashboard.alertsPage,
                    onPageChange: { model.setDashboardAlertsPage($0) }
                )
                LatestSalesCardView(sales: overview.latestSales)
            }
            .padding(.vertical, Measure.medium)
        }
        .refreshable { model.refreshDashboard() }
    }

    private func compactSingleColumnDashboard(showPeriodToggle: Bool) -> some View {
        ScrollView {
            VStack(alignment: .leading, spacing: Measure.medium) {
                statusBanners
                if showPeriodToggle {
                    DashboardPeriodToggle(period: model.dashboard.period) { model.selectDashboardPeriod($0) }
                }
                if model.dashboard.period == .custom {
                    DashboardCustomRangeCard(dashboard: model.dashboard) { from, to in
                        model.selectDashboardCustomDates(from: from, to: to)
                    }
                }
                if let overview = model.dashboard.overview {
                    HeroEarningsCardView(
                        shopName: shopName,
                        overview: overview,
                        detailsExpanded: model.dashboard.detailsExpanded
                    ) { model.toggleDashboardDetails() }

                    SecondaryKpiGridView(overview: overview)
                    DashboardChartCardView(
                        overview: overview,
                        mode: model.dashboard.chartMode,
                        selectedIndex: model.dashboard.selectedBarIndex,
                        onModeChange: { model.selectDashboardChartMode($0) },
                        onSelectBar: { model.selectDashboardBar($0) }
                    )
                    NeedsAttentionCardView(
                        alerts: overview.alerts,
                        page: model.dashboard.alertsPage,
                        onPageChange: { model.setDashboardAlertsPage($0) }
                    )
                    LatestSalesCardView(sales: overview.latestSales)
                }
            }
            .padding(.horizontal, Measure.medium)
            .padding(.top, Measure.medium)
            .padding(.bottom, Measure.fabClearance)
        }
        .refreshable { model.refreshDashboard() }
    }

    @ViewBuilder private var statusBanners: some View {
        VStack(alignment: .leading, spacing: Measure.small) {
            if let notice = model.notice { Notice(key: notice, tone: .error) }
            if model.deletionRequested { Notice(key: "deletion_requested", tone: .success) }
            if model.dashboard.loading { ProgressView().frame(maxWidth: .infinity) }
            if let errorKey = model.dashboard.errorKey {
                Notice(key: errorKey, tone: .error)
                MainAction("retry", action: model.refreshDashboard)
            }
        }
    }
}
