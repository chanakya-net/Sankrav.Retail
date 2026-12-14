import SwiftUI

struct PartyGstStepView: View {
    @Environment(\.brand) private var brand
    let step: PartyGstStep
    let registeredChoice: Bool?
    @Binding var lookupGstin: String
    let lookupExpired: Bool
    let submitting: Bool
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
                    if wideBody {
                        HStack(alignment: .top, spacing: Measure.hingeGap) {
                            primaryCard.frame(maxWidth: .infinity)
                            guideCard.frame(maxWidth: .infinity)
                        }
                    } else {
                        primaryCard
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
            choiceTile(
                symbol: "doc.text",
                titleKey: "party_gst_registered",
                hintKey: "party_gst_registered_hint",
                selected: registeredChoice == true
            ) { onSelectChoice(true) }
            choiceTile(
                symbol: "storefront",
                titleKey: "party_gst_unregistered",
                hintKey: "party_gst_unregistered_hint",
                selected: registeredChoice == false
            ) { onSelectChoice(false) }
        }
    }

    private func choiceTile(
        symbol: String,
        titleKey: String,
        hintKey: String,
        selected: Bool,
        action: @escaping () -> Void
    ) -> some View {
        Button(action: action) {
            HStack(spacing: Measure.regular) {
                Image(systemName: symbol)
                    .font(TypeScale.headline)
                    .foregroundStyle(selected ? brand.primaryFg : brand.primaryInk)
                    .frame(width: Measure.monogramSize, height: Measure.monogramSize)
                    .background(
                        selected ? brand.primary : brand.primarySoft,
                        in: .rect(cornerRadius: Measure.controlRadius)
                    )
                VStack(alignment: .leading, spacing: Measure.micro) {
                    Text(LocalizedStringKey(titleKey))
                        .font(DashboardTypeScale.bodyStrong)
                        .foregroundStyle(selected ? brand.primaryInk : brand.ink)
                    Text(LocalizedStringKey(hintKey))
                        .font(DashboardTypeScale.micro)
                        .foregroundStyle(brand.muted)
                }
                .frame(maxWidth: .infinity, alignment: .leading)
                if selected {
                    Image(systemName: "checkmark.circle.fill")
                        .font(TypeScale.headline)
                        .foregroundStyle(brand.primaryInk)
                }
            }
            .padding(Measure.medium)
            .frame(minHeight: Measure.action)
            .background(selected ? brand.primarySoft : brand.surface, in: .rect(cornerRadius: Measure.fieldRadius))
            .overlay {
                RoundedRectangle(cornerRadius: Measure.fieldRadius)
                    .stroke(
                        selected ? brand.primary : brand.border,
                        lineWidth: selected ? Measure.focusStroke : Measure.hairline
                    )
            }
            .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .accessibilityAddTraits(selected ? .isSelected : [])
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
        let primaryEnabled = !submitting && (!isChoice || registeredChoice != nil)
        return HStack {
            Button(action: isChoice ? onCancel : onBackToChoice) {
                Text(LocalizedStringKey(isChoice ? "cancel" : "back"))
            }
            .buttonStyle(NativePillButtonStyle(primary: false))
            .disabled(submitting)
            Spacer(minLength: Measure.small)
            Button(action: isChoice ? onContinueChoice : onLookup) {
                Text(LocalizedStringKey(isChoice ? "next" : "party_gst_find"))
            }
            .buttonStyle(NativePillButtonStyle(primary: true))
            .disabled(!primaryEnabled)
            .accessibilityIdentifier(isChoice ? "party-gst-next" : "party-gst-find")
        }
        .modifier(BottomFooterBarSurface())
    }
}
