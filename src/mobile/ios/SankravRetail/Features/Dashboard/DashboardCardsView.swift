import SwiftUI

struct DashboardQuickAction: Identifiable {
    let id: String
    let labelKey: String
    let symbol: String
    let destination: String
}

enum DashboardQuickActions {
    static let all = [
        DashboardQuickAction(
            id: "quick-add-stock",
            labelKey: "dashboard_action_add_stock",
            symbol: "plus",
            destination: "nav_stock_batches"
        ),
        DashboardQuickAction(
            id: "quick-expenses",
            labelKey: "dashboard_action_expenses",
            symbol: "building.columns",
            destination: "nav_expenses"
        ),
        DashboardQuickAction(
            id: "quick-po",
            labelKey: "dashboard_action_po",
            symbol: "cart",
            destination: "nav_purchase_orders"
        ),
        DashboardQuickAction(
            id: "quick-pnl",
            labelKey: "dashboard_action_pnl",
            symbol: "chart.line.uptrend.xyaxis",
            destination: "nav_profit_loss"
        ),
    ]
}

struct HeroEarningsCardView: View {
    @Environment(\.brand) private var brand
    @Environment(\.dynamicTypeSize) private var textSize
    let shopName: String
    let overview: DashboardOverviewDTO
    let detailsExpanded: Bool
    let onToggleDetails: () -> Void

    private var rangeText: String? {
        guard !overview.startDate.isEmpty, !overview.endDate.isEmpty else { return nil }
        return DashboardFormat.formatDateRange(start: overview.startDate, end: overview.endDate)
    }

    var body: some View {
        VStack(alignment: .leading, spacing: Measure.tilePadding) {
            Text(verbatim: shopName)
                .font(DashboardTypeScale.sectionTitle)
                .foregroundStyle(brand.primaryInk)
                .lineLimit(1)
            heroMetrics
            Rectangle().fill(brand.primaryBorder).frame(height: Measure.hairline)
            economicsSummary
            economicsDisclosure
        }
        .padding(Measure.cardCompact)
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(brand.primarySoft, in: .rect(cornerRadius: Measure.sectionRadius))
        .overlay {
            RoundedRectangle(cornerRadius: Measure.sectionRadius)
                .stroke(brand.primaryBorder, lineWidth: Measure.hairline)
        }
        .accessibilityIdentifier("dashboard-hero")
    }

    @ViewBuilder private var heroMetrics: some View {
        let delta = overview.profitChangePercent
        let deltaColor: Color =
            if let delta, delta > .zero {
                brand.successFg
            } else if let delta, delta < .zero {
                brand.dangerFg
            } else {
                brand.muted
            }
        let revenueCard = HeroMetricTile(
            labelKey: "dashboard_sales_revenue",
            value: DashboardFormat.formatINR(overview.salesRevenue),
            valueColor: brand.primary,
            subtitle: rangeText,
            subtitleKey: rangeText == nil ? "dashboard_subtitle" : nil,
            subtitleColor: brand.muted
        )
        .accessibilityIdentifier("sales-revenue-card")

        let profitCard = HeroMetricTile(
            labelKey: "dashboard_gross_profit",
            value: DashboardFormat.formatINR(overview.tradingProfit),
            valueColor: brand.successFg,
            subtitle: delta.map { DashboardFormat.formatSignedPercent($0) },
            subtitleKey: delta == nil ? nil : "dashboard_vs_previous",
            subtitleColor: deltaColor
        )
        .accessibilityIdentifier("gross-profit-card")

        if textSize.isAccessibilitySize {
            VStack(spacing: Measure.small) {
                revenueCard
                profitCard
            }
        } else {
            HStack(spacing: Measure.small) {
                revenueCard
                profitCard
            }
        }
    }

    @ViewBuilder private var economicsSummary: some View {
        let operating = overview.economics?.operatingProfit
        let statusKey = DashboardFormat.operatingStatusKey(overview.economics?.operatingProfitStatus)
        let cancelText =
            "\(DashboardFormat.formatINR(overview.cancellationAmount)) · \(DashboardFormat.formatCount(overview.cancellationCount))"

        let operatingBlock = VStack(alignment: .leading, spacing: Measure.pillInset) {
            if let operating {
                Text("dashboard_operating_profit")
                    .font(DashboardTypeScale.micro)
                    .foregroundStyle(brand.muted)
                Text(verbatim: DashboardFormat.formatINR(operating, decimals: 2))
                    .font(DashboardTypeScale.econValue)
                    .foregroundStyle(brand.ink)
                    .lineLimit(1)
                if let statusKey {
                    Text(LocalizedStringKey(statusKey))
                        .font(DashboardTypeScale.micro)
                        .foregroundStyle(brand.ink2)
                        .lineLimit(2)
                }
            }
        }
        .frame(maxWidth: .infinity, alignment: .leading)

        let cancelBlock = VStack(alignment: .leading, spacing: Measure.pillInset) {
            Text("dashboard_cancellations")
                .font(DashboardTypeScale.micro)
                .foregroundStyle(brand.muted)
                .lineLimit(2)
            Text(verbatim: cancelText)
                .font(DashboardTypeScale.econValue)
                .foregroundStyle(brand.ink)
                .lineLimit(1)
        }
        .frame(maxWidth: .infinity, alignment: .leading)

        if textSize.isAccessibilitySize || operating == nil {
            VStack(alignment: .leading, spacing: Measure.small) {
                if operating != nil { operatingBlock }
                cancelBlock
            }
        } else {
            HStack(alignment: .top, spacing: Measure.medium) {
                operatingBlock
                cancelBlock
            }
        }
    }

    @ViewBuilder private var economicsDisclosure: some View {
        let limitations = (overview.economics?.limitations ?? []).compactMap(DashboardFormat.limitationKey)
        VStack(alignment: .leading, spacing: Measure.micro) {
            Rectangle().fill(brand.primaryBorder).frame(height: Measure.hairline)
            if limitations.isEmpty {
                Text("dashboard_cost_basis")
                    .font(DashboardTypeScale.micro)
                    .foregroundStyle(brand.ink2)
            } else {
                Button(action: onToggleDetails) {
                    HStack(spacing: Measure.compact) {
                        HStack(spacing: Measure.micro) {
                            Text("dashboard_cost_basis")
                            Text("dashboard_calc_details")
                        }
                        .font(DashboardTypeScale.microStrong)
                        .foregroundStyle(brand.primaryInk)
                        .lineLimit(1)
                        Spacer(minLength: Measure.none)
                        Image(systemName: detailsExpanded ? "chevron.down" : "chevron.forward")
                            .font(DashboardTypeScale.microStrong)
                            .foregroundStyle(brand.primaryInk)
                    }
                    .frame(minHeight: Measure.segmentHeight)
                    .contentShape(Rectangle())
                }
                .buttonStyle(.plain)
                .accessibilityIdentifier("dashboard-calc-details")
                if detailsExpanded {
                    VStack(alignment: .leading, spacing: Measure.micro) {
                        ForEach(limitations, id: \.self) { key in
                            Text(LocalizedStringKey(key))
                                .font(DashboardTypeScale.micro)
                                .foregroundStyle(brand.ink2)
                        }
                    }
                }
            }
        }
    }
}

private struct HeroMetricTile: View {
    @Environment(\.brand) private var brand
    let labelKey: String
    let value: String
    let valueColor: Color
    let subtitle: String?
    let subtitleKey: String?
    let subtitleColor: Color

    var body: some View {
        VStack(alignment: .leading, spacing: Measure.pillInset) {
            Text(LocalizedStringKey(labelKey))
                .font(DashboardTypeScale.micro)
                .foregroundStyle(brand.muted)
                .lineLimit(1)
            Text(verbatim: value)
                .font(DashboardTypeScale.heroValue)
                .foregroundStyle(valueColor)
                .lineLimit(1)
                .minimumScaleFactor(0.85)
            subtitleView
        }
        .padding(Measure.tilePadding)
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(brand.surface, in: .rect(cornerRadius: Measure.controlRadius))
        .overlay {
            RoundedRectangle(cornerRadius: Measure.controlRadius)
                .stroke(brand.primaryBorder, lineWidth: Measure.hairline)
        }
    }

    @ViewBuilder private var subtitleView: some View {
        if let subtitle, let subtitleKey {
            HStack(spacing: Measure.micro) {
                Text(verbatim: subtitle)
                Text(LocalizedStringKey(subtitleKey))
            }
            .font(DashboardTypeScale.microStrong)
            .foregroundStyle(subtitleColor)
            .lineLimit(2)
        } else if let subtitle {
            Text(verbatim: subtitle)
                .font(DashboardTypeScale.microStrong)
                .foregroundStyle(subtitleColor)
                .lineLimit(2)
        } else if let subtitleKey {
            Text(LocalizedStringKey(subtitleKey))
                .font(DashboardTypeScale.microStrong)
                .foregroundStyle(subtitleColor)
                .lineLimit(2)
        }
    }
}

struct QuickActionsStripView: View {
    @Environment(\.brand) private var brand
    @Environment(\.dynamicTypeSize) private var textSize
    let gridLayout: Bool
    let onSelect: (String) -> Void

    var body: some View {
        if gridLayout && !textSize.isAccessibilitySize {
            VStack(spacing: Measure.small) {
                HStack(spacing: Measure.small) {
                    chip(DashboardQuickActions.all[0], expand: true)
                    chip(DashboardQuickActions.all[1], expand: true)
                }
                HStack(spacing: Measure.small) {
                    chip(DashboardQuickActions.all[2], expand: true)
                    chip(DashboardQuickActions.all[3], expand: true)
                }
            }
        } else {
            ScrollView(.horizontal, showsIndicators: false) {
                HStack(spacing: Measure.small) {
                    ForEach(DashboardQuickActions.all) { item in
                        chip(item, expand: false)
                    }
                }
            }
        }
    }

    private func chip(_ item: DashboardQuickAction, expand: Bool) -> some View {
        Button {
            onSelect(item.destination)
        } label: {
            HStack(spacing: Measure.small) {
                Image(systemName: item.symbol)
                    .font(DashboardTypeScale.bodyStrong)
                    .foregroundStyle(brand.primaryInk)
                Text(LocalizedStringKey(item.labelKey))
                    .font(DashboardTypeScale.bodyStrong)
                    .foregroundStyle(brand.ink)
                    .lineLimit(1)
            }
            .padding(.horizontal, Measure.tilePadding)
            .padding(.vertical, Measure.small)
            .frame(maxWidth: expand ? .infinity : nil, minHeight: Measure.touch, alignment: .leading)
            .background(brand.surface, in: .rect(cornerRadius: Measure.controlRadius))
            .overlay {
                RoundedRectangle(cornerRadius: Measure.controlRadius)
                    .stroke(brand.border, lineWidth: Measure.hairline)
            }
            .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .accessibilityIdentifier(item.id)
    }
}

struct SecondaryKpiGridView: View {
    @Environment(\.brand) private var brand
    @Environment(\.dynamicTypeSize) private var textSize
    let overview: DashboardOverviewDTO

    var body: some View {
        let items: [(String, String, Color)] = [
            ("dashboard_invoices", DashboardFormat.formatCount(overview.salesCount), brand.ink),
            ("dashboard_low_stock", DashboardFormat.formatCount(overview.lowStockItemCount), brand.dangerFg),
            ("dashboard_stock_value", DashboardFormat.formatINR(overview.stockValue), brand.ink),
            ("dashboard_customer_due", DashboardFormat.formatINR(overview.customerCreditDue), brand.warnFg),
            ("dashboard_supplier_payables", DashboardFormat.formatINR(overview.supplierPayables), brand.ink),
            ("dashboard_expenses", DashboardFormat.formatINR(overview.netExpense), brand.dangerFg),
        ]
        if textSize.isAccessibilitySize {
            VStack(spacing: Measure.small) {
                ForEach(Array(items.enumerated()), id: \.offset) { _, item in
                    kpiTile(labelKey: item.0, value: item.1, color: item.2)
                }
            }
        } else {
            VStack(spacing: Measure.small) {
                ForEach(0..<3, id: \.self) { row in
                    HStack(spacing: Measure.small) {
                        let left = items[row * 2]
                        let right = items[row * 2 + 1]
                        kpiTile(labelKey: left.0, value: left.1, color: left.2)
                        kpiTile(labelKey: right.0, value: right.1, color: right.2)
                    }
                }
            }
        }
    }

    private func kpiTile(labelKey: String, value: String, color: Color) -> some View {
        VStack(alignment: .leading, spacing: Measure.pillInset) {
            Text(LocalizedStringKey(labelKey))
                .font(DashboardTypeScale.micro)
                .foregroundStyle(brand.muted)
                .lineLimit(1)
            Text(verbatim: value)
                .font(DashboardTypeScale.kpiValue)
                .foregroundStyle(color)
                .lineLimit(1)
                .minimumScaleFactor(0.85)
        }
        .padding(Measure.tilePadding)
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(brand.surface, in: .rect(cornerRadius: Measure.controlRadius))
        .overlay {
            RoundedRectangle(cornerRadius: Measure.controlRadius)
                .stroke(brand.border, lineWidth: Measure.hairline)
        }
    }
}
