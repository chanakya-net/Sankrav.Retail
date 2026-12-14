import SwiftUI

struct PartyGstStepView: View {
    @Environment(\.brand) private var brand
    let step: PartyGstStep
    let registeredChoice: Bool?
    @Binding var lookupGstin: String
    let lookupExpired: Bool
    let submitting: Bool
    let coolingDown: Bool
    let errorKey: String?
    let wideBody: Bool
    let onSelectChoice: (Bool) -> Void
    let onContinueChoice: () -> Void
    let onBackToChoice: () -> Void
    let onLookup: () -> Void
    let onSkipManual: () -> Void
    let onCancel: () -> Void

    private var isChoice: Bool { step == .choice }

    var body: some View {
        VStack(spacing: Measure.none) {
            ScrollView {
                VStack(alignment: .leading, spacing: Measure.regular) {
                    if let errorKey { Notice(key: errorKey, tone: .error) }
                    let layout =
                        wideBody
                        ? AnyLayout(HStackLayout(alignment: .top, spacing: Measure.hingeGap))
                        : AnyLayout(VStackLayout(alignment: .leading, spacing: Measure.regular))
                    layout {
                        primaryCard.frame(maxWidth: .infinity)
                        if wideBody { guideCard.frame(maxWidth: .infinity) }
                    }
                }
                .padding(Measure.regular)
            }
            .scrollDismissesKeyboard(.interactively)
            footerBar
        }
    }

    @ViewBuilder private var primaryCard: some View {
        if isChoice {
            choiceCard
        } else {
            lookupCard
        }
    }

    private var choiceCard: some View {
        GroupedSection {
            Heading("party_gst_title")
            Text("party_gst_hint")
                .font(TypeScale.subheadline)
                .foregroundStyle(brand.muted)
            Picker(
                "party_gst_title",
                selection: Binding(
                    get: { registeredChoice },
                    set: { if let selected = $0 { onSelectChoice(selected) } }
                )
            ) {
                Text("party_gst_hint").tag(nil as Bool?).disabled(true)
                Text("party_gst_registered").tag(true as Bool?)
                Text("party_gst_unregistered").tag(false as Bool?)
            }
            .pickerStyle(.inline)
        }
    }

    private var lookupCard: some View {
        GroupedSection {
            Heading("party_gst_lookup_title")
            Text("party_gst_lookup_hint")
                .font(TypeScale.subheadline)
                .foregroundStyle(brand.muted)
            if lookupExpired {
                Notice(key: "gst_expired", tone: .attention)
            }
            FormField(key: "gstin", value: $lookupGstin, uppercase: true)
            LinkAction(lookupExpired ? "gst_keep_manual" : "gst_manual", action: onSkipManual)
                .disabled(submitting)
        }
    }

    private var guideCard: some View {
        SubtleSectionCard {
            Text(LocalizedStringKey(isChoice ? "party_gst_registered" : "supplier_gst_title"))
                .font(DashboardTypeScale.sectionTitle)
                .foregroundStyle(brand.ink)
            Text("party_gst_lookup_hint")
                .font(TypeScale.subheadline)
                .foregroundStyle(brand.ink2)
            Text("party_gst_unregistered_hint")
                .font(DashboardTypeScale.body)
                .foregroundStyle(brand.muted)
        }
    }

    private var footerBar: some View {
        let primaryEnabled = !submitting && (isChoice ? registeredChoice != nil : !coolingDown)
        return HStack {
            Button(action: isChoice ? onCancel : onBackToChoice) {
                Text(LocalizedStringKey(isChoice ? "cancel" : "back"))
            }
            .buttonStyle(.bordered)
            .disabled(submitting)
            Spacer(minLength: Measure.small)
            Button(action: isChoice ? onContinueChoice : onLookup) {
                Text(LocalizedStringKey(isChoice ? "next" : "party_gst_find"))
            }
            .buttonStyle(.borderedProminent)
            .disabled(!primaryEnabled)
            .accessibilityIdentifier(isChoice ? "party-gst-next" : "party-gst-find")
        }
        .modifier(BottomFooterBarSurface())
    }
}
