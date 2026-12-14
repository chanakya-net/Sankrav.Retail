import SwiftUI

private struct ChartPointItem: Identifiable {
    let id: Int
    let dayLabel: String
    let primary: Decimal
    let secondary: Decimal?
}

struct DashboardChartCardView: View {
    @Environment(\.brand) private var brand
    @Environment(\.chartExpense) private var expenseColor
    let overview: DashboardOverviewDTO
    let mode: DashboardChartMode
    let selectedIndex: Int?
    let onModeChange: (DashboardChartMode) -> Void
    let onSelectBar: (Int) -> Void

    private static let maxInlineBars = 10

    private var points: [ChartPointItem] {
        if mode == .compare {
            return overview.revenueVsExpenses.enumerated()
                .map { index, point in
                    ChartPointItem(
                        id: index,
                        dayLabel: DashboardFormat.formatShortDay(point.date),
                        primary: max(.zero, point.revenue),
                        secondary: max(.zero, point.expenses)
                    )
                }
        }
        return overview.salesTrendSeries.enumerated()
            .map { index, point in
                ChartPointItem(
                    id: index,
                    dayLabel: DashboardFormat.formatShortDay(point.date),
                    primary: max(.zero, point.amount),
                    secondary: nil
                )
            }
    }

    var body: some View {
        let items = points
        VStack(alignment: .leading, spacing: Measure.tilePadding) {
            headerRow
            if items.isEmpty {
                Text("dashboard_sales_empty_body")
                    .font(DashboardTypeScale.body)
                    .foregroundStyle(brand.muted)
            } else {
                let active = min(max(0, selectedIndex ?? (items.count - 1)), items.count - 1)
                readoutStrip(items[active])
                barsArea(items, activeIndex: active)
                legendRow
            }
        }
        .padding(Measure.cardCompact)
        .frame(maxWidth: .infinity, alignment: .leading)
        .background(brand.surface, in: .rect(cornerRadius: Measure.sectionRadius))
        .overlay {
            RoundedRectangle(cornerRadius: Measure.sectionRadius)
                .stroke(brand.border, lineWidth: Measure.hairline)
        }
        .accessibilityIdentifier("dashboard-chart-card")
    }

    private var headerRow: some View {
        HStack(spacing: Measure.small) {
            Text(LocalizedStringKey(mode == .compare ? "dashboard_chart_compare" : "dashboard_chart_sales"))
                .font(DashboardTypeScale.sectionTitle)
                .foregroundStyle(brand.ink)
                .lineLimit(1)
                .frame(maxWidth: .infinity, alignment: .leading)
            CompactPillToggle(
                options: ["dashboard_chart_tab_compare", "dashboard_chart_tab_trend"],
                selectedIndex: mode == .compare ? 0 : 1
            ) { idx in
                onModeChange(idx == 0 ? .compare : .sales)
            }
            .frame(maxWidth: .infinity)
        }
    }

    private func readoutStrip(_ point: ChartPointItem) -> some View {
        HStack(spacing: Measure.small) {
            Text(verbatim: point.dayLabel)
                .font(DashboardTypeScale.bodyStrong)
                .foregroundStyle(brand.ink)
            Spacer(minLength: Measure.none)
            if mode == .compare {
                HStack(spacing: Measure.micro) {
                    Text("dashboard_chart_revenue")
                    Text("\(DashboardFormat.formatINR(point.primary)) ·")
                    Text("dashboard_action_expenses")
                    Text(verbatim: DashboardFormat.formatINR(point.secondary))
                }
                .font(DashboardTypeScale.microStrong)
                .foregroundStyle(brand.ink2)
                .lineLimit(1)
            } else {
                HStack(spacing: Measure.micro) {
                    Text("dashboard_chart_gross")
                    Text(verbatim: DashboardFormat.formatINR(point.primary))
                }
                .font(DashboardTypeScale.microStrong)
                .foregroundStyle(brand.ink2)
                .lineLimit(1)
            }
        }
        .padding(.horizontal, Measure.tilePadding)
        .padding(.vertical, Measure.small)
        .background(brand.surface2, in: .rect(cornerRadius: Measure.pillRadius))
    }

    private func barsArea(_ items: [ChartPointItem], activeIndex: Int) -> some View {
        let maxValue = items.reduce(Decimal(1)) { best, item in
            max(best, max(item.primary, item.secondary ?? .zero))
        }
        return VStack(spacing: Measure.micro) {
            ZStack(alignment: .bottom) {
                gridBackdrop
                if items.count <= Self.maxInlineBars {
                    HStack(alignment: .bottom, spacing: Measure.pillInset) {
                        ForEach(items) { point in
                            barColumn(point, maxValue: maxValue, selected: point.id == activeIndex, expand: true)
                        }
                    }
                    .frame(maxWidth: .infinity)
                } else {
                    ScrollViewReader { proxy in
                        ScrollView(.horizontal, showsIndicators: false) {
                            HStack(alignment: .bottom, spacing: Measure.micro) {
                                ForEach(items) { point in
                                    barColumn(
                                        point,
                                        maxValue: maxValue,
                                        selected: point.id == activeIndex,
                                        expand: false
                                    )
                                    .id(point.id)
                                }
                            }
                        }
                        .onAppear { proxy.scrollTo(activeIndex, anchor: .trailing) }
                        .onChange(of: items.count) { _, count in
                            if count > 0 { proxy.scrollTo(count - 1, anchor: .trailing) }
                        }
                    }
                }
            }
            SectionDivider()
        }
    }

    private var gridBackdrop: some View {
        VStack {
            Spacer(minLength: Measure.none)
            SectionDivider()
            Spacer(minLength: Measure.none)
            SectionDivider()
            Spacer(minLength: Measure.none)
        }
        .frame(height: Measure.chartBarHeight)
        .padding(.bottom, Measure.regular)
    }

    private func barColumn(
        _ point: ChartPointItem,
        maxValue: Decimal,
        selected: Bool,
        expand: Bool
    ) -> some View {
        let primaryHeight = barHeight(for: point.primary, maxValue: maxValue)
        let secondaryHeight = point.secondary.map { barHeight(for: $0, maxValue: maxValue) }
        return Button {
            onSelectBar(point.id)
        } label: {
            VStack(spacing: Measure.micro) {
                HStack(alignment: .bottom, spacing: Measure.pillInset) {
                    RoundedRectangle(cornerRadius: Measure.barCorner)
                        .fill(brand.primary)
                        .frame(width: Measure.chartBarWidth, height: primaryHeight)
                    if let secondaryHeight {
                        RoundedRectangle(cornerRadius: Measure.barCorner)
                            .fill(expenseColor)
                            .frame(width: Measure.chartBarWidth, height: secondaryHeight)
                    }
                }
                .frame(height: Measure.chartBarHeight, alignment: .bottom)
                Text(verbatim: point.dayLabel)
                    .font(selected ? DashboardTypeScale.microStrong : DashboardTypeScale.micro)
                    .foregroundStyle(selected ? brand.primaryInk : brand.muted)
                    .lineLimit(1)
            }
            .padding(.horizontal, Measure.pillInset)
            .padding(.vertical, Measure.micro)
            .frame(maxWidth: expand ? .infinity : nil)
            .frame(minWidth: expand ? nil : Measure.touch)
            .background(
                selected ? brand.primarySoft : brand.surface,
                in: .rect(cornerRadius: Measure.pillRadius)
            )
            .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
    }

    private func barHeight(for value: Decimal, maxValue: Decimal) -> CGFloat {
        guard value > .zero, maxValue > .zero else { return Measure.chartBarMin }
        let ratio = NSDecimalNumber(decimal: value).doubleValue / NSDecimalNumber(decimal: maxValue).doubleValue
        let clamped = min(max(ratio, 0), 1)
        return max(Measure.chartBarMin, Measure.chartBarHeight * CGFloat(clamped))
    }

    private var legendRow: some View {
        HStack(spacing: Measure.regular) {
            Spacer(minLength: Measure.none)
            if mode == .compare {
                legendItem(color: brand.primary, key: "dashboard_chart_revenue")
                legendItem(color: expenseColor, key: "dashboard_action_expenses")
            } else {
                legendItem(color: brand.primary, key: "dashboard_chart_gross")
            }
            Spacer(minLength: Measure.none)
        }
    }

    private func legendItem(color: Color, key: String) -> some View {
        HStack(spacing: Measure.micro) {
            RoundedRectangle(cornerRadius: Measure.pillInset)
                .fill(color)
                .frame(width: Measure.chartSwatch, height: Measure.chartSwatch)
            Text(LocalizedStringKey(key))
                .font(DashboardTypeScale.micro)
                .foregroundStyle(brand.ink2)
        }
    }
}
