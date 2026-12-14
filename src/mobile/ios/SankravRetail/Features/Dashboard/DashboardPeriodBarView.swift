import SwiftUI

struct DashboardPeriodToggle: View {
    let period: DashboardPeriod
    let onSelect: (DashboardPeriod) -> Void

    var body: some View {
        Picker("dashboard_title", selection: Binding(get: { period }, set: { onSelect($0) })) {
            Text("dashboard_range_last7").tag(DashboardPeriod.last7)
            Text("dashboard_range_last30").tag(DashboardPeriod.last30)
            Text("dashboard_range_custom").tag(DashboardPeriod.custom)
        }
        .pickerStyle(.menu)
        .frame(minHeight: Measure.touch)
    }
}

struct DashboardCustomRangeCard: View {
    @Environment(\.brand) private var brand
    let dashboard: DashboardState
    let onUpdate: (Date, Date) -> Void

    private var fromBinding: Binding<Date> {
        Binding(
            get: { dashboard.customFrom ?? .now },
            set: { next in onUpdate(next, dashboard.customTo ?? next) }
        )
    }

    private var toBinding: Binding<Date> {
        Binding(
            get: { dashboard.customTo ?? .now },
            set: { next in onUpdate(dashboard.customFrom ?? next, next) }
        )
    }

    var body: some View {
        VStack(alignment: .leading, spacing: Measure.small) {
            HStack(spacing: Measure.small) {
                VStack(alignment: .leading, spacing: Measure.micro) {
                    Text("dashboard_range_from")
                        .font(DashboardTypeScale.micro)
                        .foregroundStyle(brand.muted)
                    DatePicker("dashboard_range_from", selection: fromBinding, displayedComponents: .date)
                        .labelsHidden()
                        .accessibilityIdentifier("dashboard-from-date")
                }
                .frame(maxWidth: .infinity, alignment: .leading)
                VStack(alignment: .leading, spacing: Measure.micro) {
                    Text("dashboard_range_to")
                        .font(DashboardTypeScale.micro)
                        .foregroundStyle(brand.muted)
                    DatePicker("dashboard_range_to", selection: toBinding, displayedComponents: .date)
                        .labelsHidden()
                        .accessibilityIdentifier("dashboard-to-date")
                }
                .frame(maxWidth: .infinity, alignment: .leading)
            }
            if dashboard.reversedRange { Notice(key: "range_reversed", tone: .attention) }
            if dashboard.customRangeTooLong {
                Notice(key: "dashboard_range_too_long", tone: .attention)
            }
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
