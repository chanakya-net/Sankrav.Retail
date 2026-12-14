import SwiftUI

struct ShopSetupView: View {
    @Environment(RetailModel.self) private var model
    @Environment(\.brand) private var brand
    @Environment(\.isExpandedLayout) private var isExpanded

    var body: some View {
        if !isExpanded {
            StepStrip(items: stepItems)
        }
        Heading(model.shop.step == .review ? "gst_review" : "first_shop")
        switch model.shop.step {
        case .registration: registration
        case .details: details
        case .review: review
        }
    }

    private var stepItems: [StepItem] {
        ShopStep.allCases.map { step in
            StepItem(
                id: step.rawValue,
                key: step.shortTitle,
                completed: step.rawValue < model.shop.step.rawValue,
                active: step == model.shop.step,
                enabled: step.rawValue <= model.shop.step.rawValue && !model.busy
            ) {
                model.shopStep(step)
            }
        }
    }

    @ViewBuilder private var registration: some View {
        GroupedSection(header: "gst_question", spacing: Measure.small) {
            ChoiceRow(key: "gst_registered", selected: model.shop.registered == true) {
                model.shop.chooseRegistration(true)
            }
            ChoiceRow(key: "gst_unregistered", selected: model.shop.registered == false) {
                model.shop.chooseRegistration(false)
            }
        }
        if model.shop.registered == true {
            GroupedSection(header: "gstin") {
                FormField(
                    key: "gstin",
                    value: Binding(get: { model.shop.gstin }, set: { model.shop.updateNumber($0) }),
                    keyboard: .asciiCapable,
                    uppercase: true
                )
                MainAction("gst_lookup", action: model.lookup)
            }
            LinkAction(model.shop.lookup == nil ? "gst_manual" : "gst_keep_manual", action: model.manualDetails)
        } else if model.shop.registered == false {
            MainAction("next", action: model.manualDetails)
        }
    }

    @ViewBuilder private var details: some View {
        @Bindable var state = model
        if let lookup = model.shop.lookup {
            RegistrationStatusView(status: lookup.status)
        }
        GroupedSection(header: "shop_setup") {
            AdaptiveRow(split: .nameLegal) {
                FormField(key: "shop_name", value: $state.shop.name, contentType: .organizationName)
                FormField(key: "legal_name", value: $state.shop.legalName)
            }
            FormField(key: "address", value: $state.shop.address, contentType: .fullStreetAddress)
            AdaptiveRow(split: .addressTriple) {
                FormField(key: "city", value: $state.shop.city, contentType: .addressCity)
                if !model.shop.state.isEmpty {
                    Fact(key: "state") { Text(verbatim: model.shop.state) }
                }
                FormField(
                    key: "pincode",
                    value: $state.shop.pincode,
                    contentType: .postalCode,
                    keyboard: .numbersAndPunctuation
                )
            }
            AdaptiveRow(split: .contactPair) {
                FormField(key: "contact", value: $state.shop.contact, contentType: .name)
                FormField(
                    key: "mobile_number",
                    value: $state.shop.phone,
                    contentType: .telephoneNumber,
                    keyboard: .phonePad
                )
            }
        }
        GroupedSection(header: "gst_regime") {
            tax
            AdaptiveRow(split: .equal) {
                FormField(key: "series", value: $state.shop.invoiceSeries, keyboard: .asciiCapable, uppercase: true)
                FormField(
                    key: "credit_series",
                    value: $state.shop.creditSeries,
                    keyboard: .asciiCapable,
                    uppercase: true
                )
            }
        }
        MainAction("next") { model.shopStep(.review) }
        LinkAction("back") { model.shopStep(.registration) }
    }

    @ViewBuilder private var tax: some View {
        if model.shop.registered == true {
            Fact(key: "gstin") { Text(verbatim: model.shop.normalizedGST) }
            SectionDivider()
            VStack(alignment: .leading, spacing: Measure.small) {
                Text("gst_regime").font(TypeScale.subheadline).foregroundStyle(brand.ink2)
                ChoiceRow(key: "gst_regular", selected: model.shop.regime == .regular) {
                    model.shop.regime = .regular
                }
                ChoiceRow(key: "gst_composition", selected: model.shop.regime == .composition) {
                    model.shop.regime = .composition
                    model.shop.attestation = nil
                }
            }
            if model.shop.regime == .regular { attestation }
            SectionDivider()
            Fact(key: "gst_state") { Text(verbatim: model.shop.stateCode) }
        } else {
            HStack {
                Text("gst_state").font(TypeScale.subheadline).foregroundStyle(brand.ink2)
                Spacer(minLength: Measure.small)
                Picker(
                    "gst_state",
                    selection: Binding(get: { model.shop.stateCode }, set: { model.shop.selectState($0) })
                ) {
                    Text("gst_state").tag("")
                    ForEach(GstStates.all, id: \.code) { item in
                        Text(verbatim: item.code + " · " + item.name).tag(item.code)
                    }
                }
                .pickerStyle(.menu)
                .frame(minHeight: Measure.touch)
                .accessibilityIdentifier("gst_state")
            }
        }
    }

    @ViewBuilder private var attestation: some View {
        VStack(alignment: .leading, spacing: Measure.small) {
            Text("einvoice").font(TypeScale.subheadline).foregroundStyle(brand.ink2)
            ChoiceRow(key: "einvoice_below", selected: model.shop.attestation == .below) {
                model.shop.attestation = .below
            }
            ChoiceRow(key: "einvoice_exempt", selected: model.shop.attestation == .exempt) {
                model.shop.attestation = .exempt
            }
            ChoiceRow(key: "einvoice_required", selected: model.shop.attestation == .required) {
                model.shop.attestation = .required
            }
            if model.shop.attestation == .required { Notice(key: "einvoice_warning", tone: .attention) }
        }
    }

    @ViewBuilder private var review: some View {
        let shop = model.shop
        HighlightCard {
            Text("review_shop")
                .font(TypeScale.subheadline)
                .foregroundStyle(brand.primaryInk)
                .fixedSize(horizontal: false, vertical: true)
        }
        AdaptiveRow(split: .equal) {
            reviewIdentity(shop)
            reviewTax(shop)
        }
        MainAction("create_shop", action: model.saveShop)
        LinkAction("edit") { model.shopStep(.details) }
    }

    private func reviewIdentity(_ shop: ShopDraft) -> some View {
        GroupedRows(header: "shop_setup") {
            Fact(key: "shop_name") { Text(verbatim: shop.name) }
            Fact(key: "address") {
                Text(verbatim: [shop.address, shop.city, shop.state, shop.pincode].joined(separator: ", "))
            }
            if let name = shop.contact.nonempty { Fact(key: "contact") { Text(verbatim: name) } }
            if let phone = shop.phone.nonempty { Fact(key: "mobile_number") { Text(verbatim: phone) } }
            if let legal = shop.legalName.nonempty { Fact(key: "legal_name") { Text(verbatim: legal) } }
        }
    }

    private func reviewTax(_ shop: ShopDraft) -> some View {
        GroupedRows(header: "gst_regime") {
            if shop.registered == true {
                Fact(key: "gstin") { Text(verbatim: shop.normalizedGST) }
                Fact(key: "gst_regime") {
                    Text(LocalizedStringKey(shop.regime == .regular ? "gst_regular" : "gst_composition"))
                }
                if shop.regime == .regular {
                    Fact(key: "einvoice") {
                        switch shop.attestation {
                        case .below: Text("einvoice_below")
                        case .required: Text("einvoice_required")
                        case .exempt: Text("einvoice_exempt")
                        case nil: EmptyView()
                        }
                    }
                }
            } else {
                Fact(key: "gst_status") { Text("gst_unregistered") }
            }
            Fact(key: "gst_state") { Text(verbatim: shop.stateCode) }
            Fact(key: "series") { Text(verbatim: shop.invoiceSeries) }
            Fact(key: "credit_series") { Text(verbatim: shop.creditSeries) }
        }
    }
}

struct ShopSelectionView: View {
    @Environment(RetailModel.self) private var model
    @Environment(\.brand) private var brand
    let choices: [Membership]

    var body: some View {
        Heading("select_shop")
        AdaptiveRow(split: .equal) {
            ForEach(choices) { shop in
                Button {
                    model.select(shop)
                } label: {
                    HStack(spacing: Measure.regular) {
                        ShopMonogram(name: shop.shopName)
                        VStack(alignment: .leading, spacing: Measure.micro) {
                            Text(verbatim: shop.shopName)
                                .font(TypeScale.headline)
                                .foregroundStyle(brand.ink)
                                .fixedSize(horizontal: false, vertical: true)
                            if let city = shop.city {
                                Text(verbatim: city)
                                    .font(TypeScale.subheadline)
                                    .foregroundStyle(brand.muted)
                                    .fixedSize(horizontal: false, vertical: true)
                            }
                        }
                        .multilineTextAlignment(.leading)
                        Spacer(minLength: Measure.small)
                        Image(systemName: "chevron.forward")
                            .font(TypeScale.subheadline)
                            .foregroundStyle(brand.muted)
                            .accessibilityHidden(true)
                    }
                    .modifier(CardRowSurface(selected: false))
                }
            }
        }
    }
}
