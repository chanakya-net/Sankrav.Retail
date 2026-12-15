import SwiftUI

struct BrandMark: View {
    let size: CGFloat

    var body: some View {
        Image("ReceiptMark")
            .resizable()
            .scaledToFit()
            .frame(width: size, height: size)
            .accessibilityHidden(true)
    }
}

struct BrandPanelView: View {
    @Environment(RetailModel.self) private var model
    @Environment(\.brand) private var brand

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: Measure.section) {
                VStack(alignment: .leading, spacing: Measure.small) {
                    BrandMark(size: Measure.sidebarMarkSize)
                    Text("app_name")
                        .font(TypeScale.title3)
                        .foregroundStyle(brand.ink)
                        .fixedSize(horizontal: false, vertical: true)
                }
                SectionDivider()
                contextContent
            }
            .padding(Measure.section)
            .frame(maxWidth: .infinity, alignment: .leading)
        }
        .modifier(SidebarSurface())
        .accessibilityIdentifier("brandPanel")
    }

    @ViewBuilder private var contextContent: some View {
        switch model.destination {
        case .shop:
            VStack(alignment: .leading, spacing: Measure.small) {
                Text("shop_setup")
                    .font(TypeScale.footnote)
                    .foregroundStyle(brand.muted)
                ForEach(ShopStep.allCases, id: \.self) { step in
                    sidebarStep(step)
                }
            }
        case .trial where isLinkingAccount:
            VStack(alignment: .leading, spacing: Measure.small) {
                Text("billing_account").font(TypeScale.headline)
                Text("billing_intro")
                    .font(TypeScale.subheadline)
                    .foregroundStyle(brand.ink2)
                    .fixedSize(horizontal: false, vertical: true)
            }
        case .trial:
            HighlightCard {
                Text("trial_title")
                    .font(TypeScale.headline)
                    .foregroundStyle(brand.ink)
                    .fixedSize(horizontal: false, vertical: true)
                Text("trial_capabilities")
                    .font(TypeScale.footnote)
                    .foregroundStyle(brand.ink2)
                    .fixedSize(horizontal: false, vertical: true)
                Text("trial_no_charge")
                    .font(TypeScale.footnote)
                    .foregroundStyle(brand.primaryInk)
                    .fixedSize(horizontal: false, vertical: true)
            }
        case .selection:
            VStack(alignment: .leading, spacing: Measure.compact) {
                Text("select_shop")
                    .font(TypeScale.headline)
                    .foregroundStyle(brand.ink)
                Text("welcome")
                    .font(TypeScale.footnote)
                    .foregroundStyle(brand.muted)
                    .fixedSize(horizontal: false, vertical: true)
            }
        default:
            Text("welcome")
                .font(TypeScale.subheadline)
                .foregroundStyle(brand.ink2)
                .fixedSize(horizontal: false, vertical: true)
        }
    }

    private var isLinkingAccount: Bool {
        if case .affiliation = model.trial { return true }
        return false
    }

    private func sidebarStep(_ step: ShopStep) -> some View {
        let active = step == model.shop.step
        let completed = step.rawValue < model.shop.step.rawValue
        return Button {
            model.shopStep(step)
        } label: {
            HStack(spacing: Measure.small) {
                Image(systemName: completed ? "checkmark.circle.fill" : (active ? "record.circle.fill" : "circle"))
                    .font(TypeScale.subheadline)
                    .foregroundStyle(completed ? brand.success : (active ? brand.primary : brand.muted))
                    .accessibilityHidden(true)
                Text(LocalizedStringKey(step.shortTitle))
                    .font(active ? TypeScale.subheadline.bold() : TypeScale.subheadline)
                    .foregroundStyle(active ? brand.primaryInk : (completed ? brand.ink : brand.muted))
                    .multilineTextAlignment(.leading)
                    .fixedSize(horizontal: false, vertical: true)
                Spacer(minLength: Measure.micro)
            }
            .modifier(CardRowSurface(selected: active))
        }
        .disabled(step.rawValue > model.shop.step.rawValue || model.busy)
        .accessibilityAddTraits(active ? .isSelected : [])
    }
}
