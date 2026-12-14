import SwiftUI

struct AttentionDotView: View {
    @Environment(\.brand) private var brand
    let level: AttentionLevel

    var body: some View {
        if level != .none {
            Circle()
                .fill(level == .danger ? brand.danger : brand.warn)
                .frame(width: Measure.attentionDot, height: Measure.attentionDot)
                .accessibilityHidden(true)
        }
    }
}

struct StatusPillBadge: View {
    @Environment(\.brand) private var brand
    let key: String
    let tone: SubscriptionTone

    var body: some View {
        let style = colors
        Text(LocalizedStringKey(key))
            .font(DashboardTypeScale.microStrong)
            .foregroundStyle(style.fg)
            .padding(.horizontal, Measure.small)
            .padding(.vertical, Measure.micro)
            .background(style.bg, in: .rect(cornerRadius: Measure.pillRadius))
            .overlay {
                RoundedRectangle(cornerRadius: Measure.pillRadius)
                    .stroke(style.border, lineWidth: Measure.hairline)
            }
    }

    private var colors: (bg: Color, border: Color, fg: Color) {
        switch tone {
        case .success: (brand.successBg, brand.successBorder, brand.successFg)
        case .warning: (brand.warnBg, brand.warnBorder, brand.warnFg)
        case .danger: (brand.dangerBg, brand.dangerBorder, brand.dangerFg)
        case .info: (brand.infoBg, brand.infoBorder, brand.infoFg)
        case .neutral: (brand.surface2, brand.border, brand.ink2)
        }
    }
}

struct SegmentedChoiceControl: View {
    @Environment(\.brand) private var brand
    @Environment(\.dynamicTypeSize) private var textSize
    let keys: [String]
    let selectedIndex: Int
    let onSelect: (Int) -> Void

    var body: some View {
        if !textSize.isAccessibilitySize && keys.count >= 2 && keys.count <= 3 {
            let selection = Binding<Int>(
                get: { selectedIndex },
                set: { onSelect($0) }
            )
            Picker(selection: selection) {
                ForEach(Array(keys.enumerated()), id: \.offset) { index, key in
                    Text(LocalizedStringKey(key)).tag(index)
                }
            } label: {
                Text(LocalizedStringKey(keys.first ?? ""))
            }
            .pickerStyle(.segmented)
            .tint(brand.primary)
        } else {
            CheckmarkChipGroup(keys: keys, selectedIndex: selectedIndex, onSelect: onSelect)
        }
    }
}

struct MenuPickerControl: View {
    @Environment(\.brand) private var brand
    let labelKey: String
    let optionKeys: [String]
    let selectedIndex: Int
    let onSelect: (Int) -> Void

    var body: some View {
        let selection = Binding<Int>(
            get: { selectedIndex },
            set: { onSelect($0) }
        )
        VStack(alignment: .leading, spacing: Measure.compact) {
            Text(LocalizedStringKey(labelKey))
                .font(TypeScale.subheadline)
                .foregroundStyle(brand.ink2)
            HStack {
                Picker(selection: selection) {
                    ForEach(Array(optionKeys.enumerated()), id: \.offset) { index, key in
                        Text(LocalizedStringKey(key)).tag(index)
                    }
                } label: {
                    Text(LocalizedStringKey(labelKey))
                }
                .pickerStyle(.menu)
                .tint(brand.ink)
                Spacer(minLength: Measure.none)
            }
            .modifier(FormFieldStyle(focused: false))
        }
    }
}

struct CheckmarkChipGroup: View {
    @Environment(\.brand) private var brand
    let keys: [String]
    let selectedIndex: Int
    let onSelect: (Int) -> Void

    var body: some View {
        WrappingChipLayout(spacing: Measure.small) {
            ForEach(Array(keys.enumerated()), id: \.offset) { index, key in
                let selected = index == selectedIndex
                Button {
                    onSelect(index)
                } label: {
                    HStack(spacing: Measure.compact) {
                        if selected {
                            Image(systemName: "checkmark.circle.fill")
                                .font(DashboardTypeScale.body)
                                .foregroundStyle(brand.primaryInk)
                                .accessibilityHidden(true)
                        }
                        Text(LocalizedStringKey(key))
                            .font(selected ? DashboardTypeScale.bodyStrong : DashboardTypeScale.body)
                            .foregroundStyle(selected ? brand.primaryInk : brand.ink)
                    }
                    .padding(.horizontal, Measure.regular)
                    .frame(minHeight: Measure.touch)
                    .background(selected ? brand.primarySoft : brand.surface, in: Capsule())
                    .overlay {
                        Capsule()
                            .stroke(
                                selected ? brand.primary : brand.border,
                                lineWidth: selected ? Measure.focusStroke : Measure.hairline
                            )
                    }
                    .contentShape(Capsule())
                }
                .buttonStyle(.plain)
                .accessibilityAddTraits(selected ? .isSelected : [])
            }
        }
    }
}

struct PrefixedFormField: View {
    @Environment(\.brand) private var brand
    let key: String
    let prefix: String
    @Binding var value: String
    var keyboard: UIKeyboardType = .decimalPad
    @State private var focused = false

    var body: some View {
        VStack(alignment: .leading, spacing: Measure.compact) {
            Text(LocalizedStringKey(key))
                .font(TypeScale.subheadline)
                .foregroundStyle(brand.ink2)
                .fixedSize(horizontal: false, vertical: true)
                .accessibilityHidden(true)
            HStack(spacing: Measure.compact) {
                Text(verbatim: prefix)
                    .font(TypeScale.headline)
                    .foregroundStyle(brand.muted)
                    .accessibilityHidden(true)
                TouchTextField(
                    key: key,
                    value: $value,
                    focused: $focused,
                    keyboard: keyboard
                )
            }
            .modifier(FormFieldStyle(focused: focused))
        }
    }
}
