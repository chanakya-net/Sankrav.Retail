import SwiftUI

struct ShopSetupView: View {
    @Environment(RetailModel.self) private var model
    @Environment(\.brand) private var brand
    @Environment(\.dynamicTypeSize) private var textSize
    @Environment(\.isExpandedLayout) private var isExpanded

    var body: some View {
        if !isExpanded {
            StepStrip(title: "first_shop", items: stepItems)
        }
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
        Heading("gst_question")
        GroupedRows {
            registrationChoice(
                true,
                title: "gst_registered",
                hint: "shop_registered_hint",
                icon: "doc.text.magnifyingglass"
            )
            registrationChoice(
                false,
                title: "gst_unregistered",
                hint: "shop_unregistered_hint",
                icon: "square.and.pencil"
            )
        }
        if model.shop.registered == true {
            GroupedSection {
                Text("shop_lookup_hint")
                    .font(TypeScale.subheadline)
                    .foregroundStyle(brand.muted)
                    .fixedSize(horizontal: false, vertical: true)
                FormField(
                    key: "gstin",
                    value: Binding(get: { model.shop.gstin }, set: { model.shop.updateNumber($0) }),
                    keyboard: .asciiCapable,
                    uppercase: true
                )
                MainAction("gst_lookup", action: model.lookup)
                SecondaryAction(
                    model.shop.lookup == nil ? "gst_manual" : "gst_keep_manual",
                    action: model.manualDetails
                )
            }
        } else if model.shop.registered == false {
            MainAction("next", action: model.manualDetails)
        }
    }

    private func registrationChoice(_ value: Bool, title: String, hint: LocalizedStringKey, icon: String) -> some View {
        let selected = model.shop.registered == value
        return Button {
            model.shop.chooseRegistration(value)
        } label: {
            HStack(spacing: Measure.medium) {
                if !textSize.isAccessibilitySize {
                    Image(systemName: icon)
                        .font(.title2)
                        .foregroundStyle(brand.primaryInk)
                        .accessibilityHidden(true)
                }
                VStack(alignment: .leading, spacing: Measure.micro) {
                    Text(LocalizedStringKey(title)).font(.headline).foregroundStyle(brand.ink)
                    if model.shop.registered != true {
                        Text(hint).font(.subheadline).foregroundStyle(brand.muted)
                    }
                }
                .fixedSize(horizontal: false, vertical: true)
                .multilineTextAlignment(.leading)
                .frame(maxWidth: .infinity, alignment: .leading)
                if selected {
                    Image(systemName: "checkmark")
                        .foregroundStyle(brand.primaryInk)
                        .accessibilityHidden(true)
                }
            }
            .padding(.vertical, Measure.small)
            .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .accessibilityIdentifier(title)
        .accessibilityAddTraits(selected ? .isSelected : [])
    }

    @ViewBuilder private var details: some View {
        @Bindable var state = model
        Heading("shop_business")
        if let lookup = model.shop.lookup {
            RegistrationStatusView(status: lookup.status)
        }
        GroupedSection {
            AdaptiveRow(split: .nameLegal) {
                FormField(key: "shop_name", value: $state.shop.name, contentType: .organizationName)
                FormField(key: "legal_name", value: $state.shop.legalName)
            }
            FormField(key: "address", value: $state.shop.address, contentType: .fullStreetAddress)
            AdaptiveRow(split: .equal) {
                FormField(key: "city", value: $state.shop.city, contentType: .addressCity)
                FormField(
                    key: "pincode",
                    value: $state.shop.pincode,
                    contentType: .postalCode,
                    keyboard: .numbersAndPunctuation
                )
            }
            if model.shop.registered == true {
                Fact(key: "gst_state") { Text(verbatim: stateLabel) }
            } else {
                statePicker
            }
        }
        GroupedSection {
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
        if model.shop.registered == true { tax }
        GroupedSection(header: "shop_tax") {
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
        SecondaryAction("back") { model.shopStep(.registration) }
    }

    private var stateLabel: String {
        let shop = model.shop
        return shop.stateCode.isEmpty ? shop.state : "\(shop.state) (\(shop.stateCode))"
    }

    private var statePicker: some View {
        VStack(alignment: .leading, spacing: Measure.micro) {
            Text("state").font(TypeScale.subheadline).foregroundStyle(brand.ink2)
            Menu {
                Picker(
                    "state",
                    selection: Binding(get: { model.shop.stateCode }, set: { model.shop.selectState($0) })
                ) {
                    Text("shop_state_placeholder").tag("")
                    ForEach(GstStates.all, id: \.code) { item in
                        Text(verbatim: item.code + " · " + item.name).tag(item.code)
                    }
                }
                .pickerStyle(.inline)
            } label: {
                HStack {
                    if model.shop.stateCode.isEmpty {
                        Text("shop_state_placeholder")
                    } else {
                        Text(verbatim: stateLabel)
                    }
                    Spacer(minLength: Measure.small)
                    Image(systemName: "chevron.up.chevron.down").accessibilityHidden(true)
                }
                .multilineTextAlignment(.leading)
                .fixedSize(horizontal: false, vertical: true)
                .frame(minHeight: Measure.touch)
                .contentShape(Rectangle())
            }
            .accessibilityLabel(Text("state"))
            .accessibilityValue(
                model.shop.stateCode.isEmpty ? Text("shop_state_placeholder") : Text(verbatim: stateLabel)
            )
            .accessibilityIdentifier("gst_state")
        }
    }

    @ViewBuilder private var tax: some View {
        GroupedRows(header: "gst_regime") {
            Fact(key: "gstin") { Text(verbatim: model.shop.normalizedGST) }
            selection("gst_regular", selected: model.shop.regime == .regular) {
                model.shop.regime = .regular
            }
            selection("gst_composition", selected: model.shop.regime == .composition) {
                model.shop.regime = .composition
                model.shop.attestation = nil
            }
        }
        if model.shop.regime == .regular {
            GroupedRows(header: "einvoice") {
                selection("einvoice_below", selected: model.shop.attestation == .below) {
                    model.shop.attestation = .below
                }
                selection("einvoice_exempt", selected: model.shop.attestation == .exempt) {
                    model.shop.attestation = .exempt
                }
                selection("einvoice_required", selected: model.shop.attestation == .required) {
                    model.shop.attestation = .required
                }
            }
            if model.shop.attestation == .required { Notice(key: "einvoice_warning", tone: .attention) }
        }
    }

    private func selection(_ key: String, selected: Bool, action: @escaping () -> Void) -> some View {
        Button(action: action) {
            HStack {
                Text(LocalizedStringKey(key))
                    .foregroundStyle(brand.ink)
                    .fixedSize(horizontal: false, vertical: true)
                    .multilineTextAlignment(.leading)
                Spacer(minLength: Measure.small)
                if selected {
                    Image(systemName: "checkmark")
                        .foregroundStyle(brand.primaryInk)
                        .accessibilityHidden(true)
                }
            }
            .frame(minHeight: Measure.touch)
            .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .accessibilityAddTraits(selected ? .isSelected : [])
        .accessibilityIdentifier(key)
    }

    @ViewBuilder private var review: some View {
        let shop = model.shop
        Heading("gst_review")
        AdaptiveRow(split: .equal) {
            reviewIdentity(shop)
            reviewTax(shop)
        }
        MainAction("create_shop", action: model.saveShop)
        SecondaryAction("edit") { model.shopStep(.details) }
    }

    private func reviewIdentity(_ shop: ShopDraft) -> some View {
        GroupedRows(header: "shop_business") {
            Fact(key: "shop_name") { Text(verbatim: shop.name) }
            Fact(key: "address") {
                Text(verbatim: [shop.address, shop.city, shop.state, shop.pincode].joined(separator: ", "))
            }
            if let name = shop.contact.nonempty { Fact(key: "shop_review_contact") { Text(verbatim: name) } }
            if let phone = shop.phone.nonempty { Fact(key: "shop_review_phone") { Text(verbatim: phone) } }
            if let legal = shop.legalName.nonempty { Fact(key: "shop_review_legal") { Text(verbatim: legal) } }
        }
    }

    private func reviewTax(_ shop: ShopDraft) -> some View {
        GroupedRows(header: "shop_tax") {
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
                Fact(key: "gst_regime") { Text("shop_not_registered") }
            }
            if shop.registered == true {
                Fact(key: "gst_state") { Text(verbatim: stateLabel) }
            }
            if let series = shop.invoiceSeries.nonempty { Fact(key: "shop_review_series") { Text(verbatim: series) } }
            if let credit = shop.creditSeries.nonempty { Fact(key: "shop_review_credit") { Text(verbatim: credit) } }
        }
    }
}

extension Membership {
    var roleKey: String {
        switch role {
        case "Owner": "shop_role_owner"
        case "Manager": "shop_role_manager"
        default: "shop_role_staff"
        }
    }
}

struct ShopSwitchSheet: View {
    @Environment(\.locale) private var locale
    @Environment(RetailModel.self) private var model
    @Environment(\.dismiss) private var dismiss
    let account: Account

    var body: some View {
        NavigationStack {
            Group {
                if let retryAt = model.retryAt, retryAt > .now {
                    TimelineView(.periodic(from: .now, by: 1)) { time in
                        choices(throttled: time.date < retryAt)
                    }
                } else {
                    choices(throttled: false)
                }
            }
            .disabled(model.busy)
            .navigationTitle(Text(verbatim: locale.catalogValue("switch_shop")))
            .navigationBarTitleDisplayMode(.inline)
            .toolbar {
                ToolbarItem(placement: .cancellationAction) {
                    Button("cancel") { dismiss() }
                }
            }
        }
    }

    private func choices(throttled: Bool) -> some View {
        List {
            if throttled {
                Notice(key: "throttled", tone: .attention)
                    .listRowInsets(EdgeInsets())
                    .listRowBackground(FormSurface.transparent)
            }
            ForEach(account.memberships) { shop in
                ShopChoice(shop: shop, current: shop.shopId == account.activeShopID)
                    .disabled(throttled)
            }
        }
    }
}

struct ShopSelectionView: View {
    let choices: [Membership]

    var body: some View {
        Heading("select_shop")
        GroupedRows {
            ForEach(choices) { shop in
                ShopChoice(shop: shop, current: false)
            }
        }
    }
}

private struct ShopChoice: View {
    @Environment(RetailModel.self) private var model
    @Environment(\.brand) private var brand
    let shop: Membership
    let current: Bool

    @Environment(\.dynamicTypeSize) private var textSize

    var body: some View {
        if current {
            row.accessibilityElement(children: .combine)
                .accessibilityAddTraits(.isSelected)
        } else {
            Button {
                model.select(shop)
            } label: {
                row
            }
            .buttonStyle(.plain)
            .accessibilityIdentifier("shop-choice")
        }
    }

    private var row: some View {
        HStack(spacing: Measure.medium) {
            if !textSize.isAccessibilitySize { ShopMonogram(name: shop.shopName) }
            VStack(alignment: .leading, spacing: Measure.micro) {
                Text(verbatim: shop.shopName).font(.headline).foregroundStyle(brand.ink)
                Text(LocalizedStringKey(shop.roleKey))
                    .font(.subheadline)
                    .foregroundStyle(brand.muted)
                if let city = shop.city?.nonempty {
                    Text(verbatim: city).font(.subheadline).foregroundStyle(brand.muted)
                }
                if current {
                    Text("current_shop").font(.subheadline.bold()).foregroundStyle(brand.primaryInk)
                }
            }
            .multilineTextAlignment(.leading)
            .fixedSize(horizontal: false, vertical: true)
            Spacer(minLength: Measure.small)
            if !textSize.isAccessibilitySize {
                Image(systemName: current ? "checkmark" : "chevron.forward")
                    .foregroundStyle(current ? brand.primaryInk : brand.muted)
                    .accessibilityHidden(true)
            }
        }
        .frame(minHeight: Measure.touch)
        .contentShape(Rectangle())
    }
}
