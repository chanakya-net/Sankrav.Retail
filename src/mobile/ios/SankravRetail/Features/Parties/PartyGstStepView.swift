import SwiftUI

struct PartyGstStepView: View {
    @Environment(\.brand) private var brand
    let step: PartyGstStep
    @Binding var lookupGstin: String
    let lookupExpired: Bool
    let submitting: Bool
    let coolingDown: Bool
    let errorKey: String?
    let onChooseLookup: () -> Void
    let onChooseManual: () -> Void
    let onBackToChoice: () -> Void
    let onLookup: () -> Void
    let onSkipManual: () -> Void
    let onCancel: () -> Void

    var body: some View {
        if step == .choice {
            gstChoice
        } else {
            gstLookup
        }
    }

    private var gstChoice: some View {
        VStack(spacing: Measure.none) {
            List {
                if let error = errorKey { Notice(key: error, tone: .error) }
                Section {
                    registrationOption(
                        title: "party_gst_registered",
                        hint: "party_gst_registered_hint",
                        symbol: "doc.text.magnifyingglass"
                    ) { onChooseLookup() }
                    registrationOption(
                        title: "party_gst_unregistered",
                        hint: "party_gst_unregistered_hint",
                        symbol: "square.and.pencil"
                    ) { onChooseManual() }
                } header: {
                    Heading("party_gst_title")
                        .textCase(nil)
                        .foregroundStyle(brand.ink)
                        .padding(.bottom, Measure.small)
                }
            }
            .listStyle(.insetGrouped)
            .disabled(submitting)
            HStack {
                Button("cancel", action: onCancel)
                    .buttonStyle(.bordered)
                    .tint(brand.ink2)
                    .disabled(submitting)
                Spacer()
            }
            .modifier(BottomFooterBarSurface())
        }
    }

    private func registrationOption(
        title: LocalizedStringKey,
        hint: LocalizedStringKey,
        symbol: String,
        action: @escaping () -> Void
    ) -> some View {
        Button(action: action) {
            HStack(spacing: Measure.medium) {
                Image(systemName: symbol)
                    .font(.title2)
                    .foregroundStyle(brand.primaryInk)
                    .accessibilityHidden(true)
                VStack(alignment: .leading, spacing: Measure.micro) {
                    Text(title).font(.headline).foregroundStyle(brand.ink)
                    Text(hint).font(.subheadline).foregroundStyle(brand.ink2)
                }
                .fixedSize(horizontal: false, vertical: true)
                .frame(maxWidth: .infinity, alignment: .leading)
                Image(systemName: "chevron.forward")
                    .foregroundStyle(.tertiary)
                    .accessibilityHidden(true)
            }
            .padding(.vertical, Measure.small)
        }
    }

    private var gstLookup: some View {
        let manualKey = lookupExpired ? "gst_keep_manual" : "gst_manual"
        return VStack(spacing: Measure.none) {
            ScrollView {
                VStack(alignment: .leading, spacing: Measure.regular) {
                    if let error = errorKey { Notice(key: error, tone: .error) }
                    GroupedSection {
                        Heading("party_gst_lookup_title")
                        Text("party_gst_lookup_hint").font(TypeScale.subheadline).foregroundStyle(brand.muted)
                        if lookupExpired { Notice(key: "gst_expired", tone: .attention) }
                        FormField(key: "gstin", value: $lookupGstin, uppercase: true)
                        Button(action: onSkipManual) {
                            Text(LocalizedStringKey(manualKey))
                                .foregroundStyle(brand.primaryInk)
                                .frame(maxWidth: .infinity)
                        }
                        .buttonStyle(.bordered)
                        .controlSize(.large)
                        .disabled(submitting)
                        .accessibilityIdentifier(manualKey)
                    }
                }
                .frame(maxWidth: Measure.formWidth)
                .padding(Measure.regular)
            }
            .scrollDismissesKeyboard(.interactively)
            PartyFooterBarView(
                submitKey: "party_gst_find",
                submitId: "party-gst-find",
                submitting: submitting,
                canSubmit: !coolingDown,
                onCancel: onBackToChoice,
                onSubmit: onLookup,
                secondaryKey: "back",
                submitIcon: nil
            )
        }
    }
}
