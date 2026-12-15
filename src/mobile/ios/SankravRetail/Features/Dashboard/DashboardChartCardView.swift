import Charts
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

    @Environment(\.locale) private var locale

    private var points: [ChartPointItem] {
        if mode == .compare {
            return overview.revenueVsExpenses.enumerated()
                .map { index, point in
                    ChartPointItem(
                        id: index,
                        dayLabel: DashboardFormat.formatShortDay(point.date),
                        primary: point.revenue,
                        secondary: point.expenses
                    )
                }
        }
        return overview.salesTrendSeries.enumerated()
            .map { index, point in
                ChartPointItem(
                    id: index,
                    dayLabel: DashboardFormat.formatShortDay(point.date),
                    primary: point.amount,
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
        VStack(alignment: .leading) {
            Text(LocalizedStringKey(mode == .compare ? "dashboard_chart_compare" : "dashboard_chart_sales"))
                .font(DashboardTypeScale.sectionTitle)
            Picker("dashboard_chart_compare", selection: Binding(get: { mode }, set: { onModeChange($0) })) {
                Text("dashboard_chart_tab_compare").tag(DashboardChartMode.compare)
                Text("dashboard_chart_tab_trend").tag(DashboardChartMode.sales)
            }
            .pickerStyle(.segmented)
            .frame(minHeight: Measure.touch)
        }
    }

    private func readoutStrip(_ point: ChartPointItem) -> some View {
        VStack(alignment: .leading) {
            LabeledContent(LocalizedStringKey(mode == .compare ? "dashboard_chart_revenue" : "dashboard_chart_gross")) {
                Text(verbatim: DashboardFormat.formatINR(point.primary, decimals: 2))
            }
            if let expenses = point.secondary {
                LabeledContent("dashboard_action_expenses") {
                    Text(verbatim: DashboardFormat.formatINR(expenses, decimals: 2))
                }
            }
        }
        .monospacedDigit()
    }

    private func barsArea(_ items: [ChartPointItem], activeIndex: Int) -> some View {
        let dayAxis = locale.catalogValue("dashboard_range_from")
        let series = locale.catalogValue("dashboard_chart_compare")
        let primary = locale.catalogValue(mode == .compare ? "dashboard_chart_revenue" : "dashboard_chart_gross")
        let expense = locale.catalogValue("dashboard_action_expenses")
        let date = Binding(
            get: { items[activeIndex].dayLabel },
            set: { day in
                if let index = items.firstIndex(where: { $0.dayLabel == day }) { onSelectBar(index) }
            }
        )
        return VStack {
            Picker("dashboard_chart_sales", selection: date) {
                ForEach(items) { point in
                    Text(verbatim: point.dayLabel).tag(point.dayLabel)
                }
            }
            .pickerStyle(.menu)
            .frame(minHeight: Measure.touch)
            ScrollView(.horizontal) {
                Chart(items) { point in
                    BarMark(
                        x: .value(dayAxis, point.dayLabel),
                        y: .value(primary, NSDecimalNumber(decimal: point.primary).doubleValue),
                        width: .fixed(Measure.chartBarWidth)
                    )
                    .position(by: .value(series, primary))
                    .foregroundStyle(brand.primary)
                    .accessibilityLabel(Text(verbatim: "\(point.dayLabel), \(primary)"))
                    .accessibilityValue(Text(verbatim: DashboardFormat.formatINR(point.primary, decimals: 2)))
                    if let other = point.secondary {
                        BarMark(
                            x: .value(dayAxis, point.dayLabel),
                            y: .value(expense, NSDecimalNumber(decimal: other).doubleValue),
                            width: .fixed(Measure.chartBarWidth)
                        )
                        .position(by: .value(series, expense))
                        .foregroundStyle(expenseColor)
                        .accessibilityLabel(Text(verbatim: "\(point.dayLabel), \(expense)"))
                        .accessibilityValue(Text(verbatim: DashboardFormat.formatINR(other, decimals: 2)))
                    }
                    if activeIndex == point.id {
                        RuleMark(x: .value(dayAxis, point.dayLabel)).foregroundStyle(brand.muted)
                    }
                }
                .chartXAxis {
                    AxisMarks(values: items.map(\.dayLabel)) { tick in
                        AxisGridLine()
                        AxisValueLabel(collisionResolution: .greedy) {
                            if let day = tick.as(String.self) {
                                Text(verbatim: day).fixedSize()
                            }
                        }
                    }
                }
                .chartXSelection(
                    value: Binding(get: { date.wrappedValue }, set: { if let value = $0 { date.wrappedValue = value } })
                )
                .frame(minWidth: CGFloat(items.count) * Measure.touch)
                .frame(height: Measure.chartBarHeight + Measure.touch)
                .padding(.vertical, Measure.small)
            }
            .defaultScrollAnchor(.trailing)
        }
    }
}
