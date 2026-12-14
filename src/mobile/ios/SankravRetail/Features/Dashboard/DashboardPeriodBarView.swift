import SwiftUI

struct CompactPillToggle: View {
    @Environment(\.brand) private var brand
    let options: [String]
    let selectedIndex: Int
    let onSelect: (Int) -> Void

    var body: some View {
        HStack(spacing: Measure.pillInset) {
            ForEach(Array(options.enumerated()), id: \.offset) { index, key in
                let isSelected = index == selectedIndex
                Button {
                    onSelect(index)
                } label: {
                    Text(LocalizedStringKey(key))
                        .font(isSelected ? DashboardTypeScale.bodyStrong : DashboardTypeScale.label)
                        .foregroundStyle(isSelected ? brand.ink : brand.ink2)
                        .lineLimit(1)
                        .frame(maxWidth: .infinity, minHeight: Measure.segmentHeight)
                        .padding(.horizontal, Measure.micro)
                        .background(
                            isSelected ? brand.surface : brand.surface2,
                            in: .rect(cornerRadius: Measure.pillRadius)
                        )
                        .contentShape(Rectangle())
                }
                .buttonStyle(.plain)
                .accessibilityAddTraits(isSelected ? .isSelected : [])
            }
        }
        .padding(Measure.pillInset)
        .background(brand.surface2, in: .rect(cornerRadius: Measure.fieldRadius))
        .overlay {
            RoundedRectangle(cornerRadius: Measure.fieldRadius)
                .stroke(brand.border, lineWidth: Measure.hairline)
        }
    }
}

struct DashboardPeriodToggle: View {
    let period: DashboardPeriod
    let onSelect: (DashboardPeriod) -> Void

    private var selectedIndex: Int {
        switch period {
        case .last7: 0
        case .last30: 1
        case .custom: 2
        }
    }

    var body: some View {
        CompactPillToggle(
            options: ["dashboard_range_last7", "dashboard_range_last30", "dashboard_range_custom"],
            selectedIndex: selectedIndex
        ) { index in
            switch index {
            case 0: onSelect(.last7)
            case 1: onSelect(.last30)
            default: onSelect(.custom)
            }
        }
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
