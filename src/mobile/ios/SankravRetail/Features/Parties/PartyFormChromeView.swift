import SwiftUI

struct PartyFormHeaderView: View {
    @Environment(\.brand) private var brand
    let titleKey: String
    let subtitleKey: String
    let onBack: () -> Void

    var body: some View {
        HStack(spacing: Measure.small) {
            Button(action: onBack) {
                Image(systemName: "chevron.backward")
                    .font(TypeScale.headline)
                    .foregroundStyle(brand.ink)
                    .frame(minWidth: Measure.touch, minHeight: Measure.touch)
                    .contentShape(Rectangle())
            }
            .accessibilityLabel(Text("back"))
            .accessibilityIdentifier("party-back")
            VStack(alignment: .leading, spacing: Measure.none) {
                Heading(titleKey)
                Text(LocalizedStringKey(subtitleKey))
                    .font(DashboardTypeScale.micro)
                    .foregroundStyle(brand.muted)
                    .lineLimit(2)
            }
            .frame(maxWidth: .infinity, alignment: .leading)
        }
        .modifier(TopBarSurface())
    }
}

struct PartyStepStripView: View {
    @Environment(\.brand) private var brand
    let onStepTwo: Bool
    let stepTwoKey: String

    var body: some View {
        HStack(spacing: Measure.small) {
            stepBadge(done: onStepTwo, active: !onStepTwo, number: 1, key: "supplier_gst_title")
            Rectangle()
                .fill(brand.borderStrong)
                .frame(width: Measure.section, height: Measure.hairline)
            stepBadge(done: false, active: onStepTwo, number: 2, key: stepTwoKey)
            Spacer(minLength: Measure.none)
        }
        .padding(.horizontal, Measure.regular)
        .padding(.vertical, Measure.small)
        .background(brand.surface)
        .overlay(alignment: .bottom) { SectionDivider() }
    }

    private func stepBadge(done: Bool, active: Bool, number: Int, key: String) -> some View {
        let bg = done ? brand.success : (active ? brand.primary : brand.surface2)
        let fg = done ? brand.successFg : (active ? brand.primaryInk : brand.muted)
        return HStack(spacing: Measure.compact) {
            ZStack {
                Circle().fill(bg)
                if done {
                    Image(systemName: "checkmark")
                        .font(DashboardTypeScale.microStrong)
                        .foregroundStyle(brand.primaryFg)
                } else {
                    Text(number, format: .number)
                        .font(DashboardTypeScale.microStrong)
                        .foregroundStyle(active ? brand.primaryFg : brand.muted)
                }
            }
            .frame(width: Measure.iconMedium, height: Measure.iconMedium)
            Text(LocalizedStringKey(key))
                .font(active || done ? DashboardTypeScale.bodyStrong : DashboardTypeScale.body)
                .foregroundStyle(fg)
                .lineLimit(1)
        }
    }
}

struct PartyCardHeaderView: View {
    @Environment(\.brand) private var brand
    let titleKey: String
    var actionKey: String?
    var onAction: (() -> Void)?

    var body: some View {
        HStack(spacing: Measure.small) {
            Text(LocalizedStringKey(titleKey))
                .font(DashboardTypeScale.sectionTitle)
                .foregroundStyle(brand.ink)
                .lineLimit(1)
                .frame(maxWidth: .infinity, alignment: .leading)
            if let actionKey, let onAction {
                Button(action: onAction) {
                    Text(LocalizedStringKey(actionKey))
                        .font(DashboardTypeScale.bodyStrong)
                        .foregroundStyle(brand.primaryInk)
                        .lineLimit(1)
                }
                .buttonStyle(.plain)
            }
        }
    }
}

struct PartyCrossCheckRowView: View {
    @Environment(\.brand) private var brand
    let key: String
    @Binding var checked: Bool

    var body: some View {
        Toggle(isOn: $checked) {
            Text(LocalizedStringKey(key))
                .font(TypeScale.subheadline)
                .foregroundStyle(brand.ink)
        }
        .tint(brand.primary)
        .padding(.horizontal, Measure.regular)
        .padding(.vertical, Measure.small)
        .frame(minHeight: Measure.touch)
        .background(brand.surface2, in: .rect(cornerRadius: Measure.fieldRadius))
        .overlay {
            RoundedRectangle(cornerRadius: Measure.fieldRadius)
                .stroke(brand.border, lineWidth: Measure.hairline)
        }
    }
}

struct PartyToggleRowView: View {
    @Environment(\.brand) private var brand
    let key: String
    @Binding var isOn: Bool

    var body: some View {
        VStack(spacing: Measure.small) {
            SectionDivider()
            Toggle(isOn: $isOn) {
                Text(LocalizedStringKey(key))
                    .font(TypeScale.subheadline)
                    .foregroundStyle(brand.ink)
            }
            .tint(brand.primary)
            .frame(minHeight: Measure.touch)
        }
    }
}

struct PartyFooterBarView: View {
    let submitKey: String
    let submitId: String
    let submitting: Bool
    let onCancel: () -> Void
    let onSubmit: () -> Void

    var body: some View {
        HStack {
            Button(action: onCancel) {
                Text("cancel")
            }
            .buttonStyle(NativePillButtonStyle(primary: false))
            .disabled(submitting)
            Spacer(minLength: Measure.small)
            Button(action: onSubmit) {
                HStack(spacing: Measure.compact) {
                    Image(systemName: "checkmark.circle.fill")
                        .font(DashboardTypeScale.bodyStrong)
                    Text(LocalizedStringKey(submitKey))
                }
            }
            .buttonStyle(NativePillButtonStyle(primary: true))
            .disabled(submitting)
            .accessibilityIdentifier(submitId)
        }
        .modifier(BottomFooterBarSurface())
    }
}

struct PartyStatePickerView: View {
    @Environment(\.brand) private var brand
    let labelKey: String
    @Binding var stateCode: String
    let placeholderKey: String
    @State private var open = false

    var body: some View {
        VStack(alignment: .leading, spacing: Measure.compact) {
            Text(LocalizedStringKey(labelKey))
                .font(TypeScale.subheadline)
                .foregroundStyle(brand.ink2)
            Button {
                open = true
            } label: {
                HStack {
                    if stateCode.isEmpty {
                        Text(LocalizedStringKey(placeholderKey))
                            .foregroundStyle(brand.muted)
                    } else {
                        Text(verbatim: GSTRegistration.stateLabel(stateCode))
                            .foregroundStyle(brand.ink)
                    }
                    Spacer()
                    Image(systemName: "chevron.forward")
                        .font(TypeScale.footnote)
                        .foregroundStyle(brand.muted)
                }
                .modifier(FormFieldStyle(focused: false))
                .contentShape(Rectangle())
            }
            .buttonStyle(.plain)
            .accessibilityIdentifier("party-state-picker")
        }
        .sheet(isPresented: $open) {
            stateSheet
        }
    }

    private var stateSheet: some View {
        NavigationStack {
            List(GstStates.all, id: \.code) { state in
                Button {
                    stateCode = state.code
                    open = false
                } label: {
                    HStack {
                        Text(verbatim: "\(state.name) (\(state.code))")
                            .foregroundStyle(brand.ink)
                        Spacer()
                        if stateCode == state.code {
                            Image(systemName: "checkmark")
                                .foregroundStyle(brand.primary)
                        }
                    }
                }
            }
            .navigationTitle(Text(LocalizedStringKey(labelKey)))
            .navigationBarTitleDisplayMode(.inline)
            .toolbar {
                ToolbarItem(placement: .cancellationAction) {
                    Button("cancel") { open = false }
                }
            }
        }
        .presentationDragIndicator(.visible)
    }
}

struct PartyBadgeView: View {
    @Environment(\.brand) private var brand
    let key: String
    let active: Bool
    var primary = false

    var body: some View {
        let bg = primary ? brand.primarySoft : (active ? brand.successBg : brand.surface2)
        let border = primary ? brand.primaryBorder : (active ? brand.successBorder : brand.border)
        let fg = primary ? brand.primaryInk : (active ? brand.successFg : brand.muted)
        Text(LocalizedStringKey(key))
            .font(DashboardTypeScale.microStrong)
            .foregroundStyle(fg)
            .padding(.horizontal, Measure.small)
            .padding(.vertical, Measure.micro)
            .background(bg, in: .rect(cornerRadius: Measure.pillRadius))
            .overlay {
                RoundedRectangle(cornerRadius: Measure.pillRadius)
                    .stroke(border, lineWidth: Measure.hairline)
            }
    }
}
