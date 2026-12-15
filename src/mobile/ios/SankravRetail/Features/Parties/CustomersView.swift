import SwiftUI

struct CustomersView: View {
    @Environment(RetailModel.self) private var model
    @Environment(\.brand) private var brand
    @Environment(\.dynamicTypeSize) private var textSize
    let isOwner: Bool
    let canManageCredit: Bool
    let wideBody: Bool

    var body: some View {
        if model.parties.addingCustomer {
            AddCustomerView(isOwner: isOwner, canManageCredit: canManageCredit, wideBody: wideBody)
        } else {
            directoryView
        }
    }

    private var directoryView: some View {
        NavigationStack {
            let layout =
                textSize.isAccessibilitySize
                ? AnyLayout(VStackLayout(alignment: .trailing, spacing: Measure.none))
                : AnyLayout(ZStackLayout(alignment: .bottomTrailing))
            layout {
                ScrollView {
                    VStack(alignment: .leading, spacing: Measure.regular) {
                        if model.parties.customersLoading {
                            ProgressView()
                                .frame(maxWidth: .infinity)
                        }
                        if let errorKey = model.parties.errorKey { Notice(key: errorKey, tone: .error) }
                        if model.parties.pending != nil {
                            Text("party_save_unknown")
                        }
                        if model.parties.customers.isEmpty && !model.parties.customersLoading
                            && model.parties.errorKey == nil
                        {
                            GroupedSection {
                                Text("customer_empty")
                                    .font(DashboardTypeScale.sectionTitle)
                                    .foregroundStyle(brand.ink)
                                if model.parties.pending == nil && model.parties.customerSearch.trimmed.isEmpty
                                    && model.parties.customerPage == 1
                                {
                                    Text("customer_empty_desc")
                                        .font(TypeScale.subheadline)
                                        .foregroundStyle(brand.muted)
                                }
                            }
                        } else {
                            let columns = Array(repeating: GridItem(.flexible()), count: wideBody ? 2 : 1)
                            LazyVGrid(columns: columns, spacing: Measure.regular) {
                                ForEach(model.parties.customers) { customerCard($0) }
                            }
                            .id(model.parties.customerPage)
                        }
                        if model.parties.customerPage > 1 || model.parties.customerHasNext {
                            HStack {
                                Button("dashboard_prev") { model.browseCustomers(page: model.parties.customerPage - 1) }
                                    .disabled(model.parties.customerPage <= 1)
                                Spacer()
                                Button("dashboard_next") { model.browseCustomers(page: model.parties.customerPage + 1) }
                                    .disabled(!model.parties.customerHasNext)
                            }
                            .buttonStyle(.bordered)
                            .disabled(model.parties.customersLoading)
                        }
                        if model.parties.pending == .customer {
                            Text(verbatim: model.parties.customerDraft.name)
                            Group {
                                Button("party_found") { model.resolveParty(.customer, resume: false) }
                                Button("party_review_retry") { model.resolveParty(.customer, resume: true) }
                                    .disabled(model.parties.customerHasNext)
                            }
                            .buttonStyle(.bordered)
                            .disabled(!model.parties.canResolve(.customer))
                        }
                    }
                    .padding(.horizontal, Measure.regular)
                    .padding(.top, Measure.regular)
                    .padding(.bottom, textSize.isAccessibilitySize ? Measure.regular : Measure.fabClearance)
                }
                .scrollDismissesKeyboard(.interactively)
                .scrollBounceBehavior(.always)
                .refreshable {
                    if !model.parties.customersLoading { model.refreshCustomers() }
                    await model.workspaceTasks.customers?.value
                }

                Button(action: model.openAddCustomer) {
                    HStack(spacing: Measure.compact) {
                        Image(systemName: "plus")
                            .font(DashboardTypeScale.bodyStrong)
                        Text("customer_add")
                    }
                }
                .buttonStyle(.borderedProminent)
                .foregroundStyle(brand.primaryFg)
                .disabled(model.parties.pending != nil)
                .padding(Measure.regular)
                .accessibilityIdentifier("add-customer-button")
            }
            .background(brand.bg)
            .navigationTitle(Text("nav_customers"))
            .navigationBarTitleDisplayMode(.inline)
            .searchable(
                text: Binding(
                    get: { model.parties.customerSearch },
                    set: { if model.parties.pending == nil { model.browseCustomers(page: 1, search: $0) } }
                ),
                prompt: Text("common_search")
            )
        }
    }

    private func customerCard(_ customer: CustomerDTO) -> some View {
        let taxId = customer.gstin?.nonempty ?? customer.uin?.nonempty
        return GroupedSection(spacing: Measure.small) {
            HStack(alignment: .center, spacing: Measure.small) {
                VStack(alignment: .leading, spacing: Measure.micro) {
                    Text(verbatim: customer.name)
                        .font(DashboardTypeScale.sectionTitle)
                        .foregroundStyle(brand.ink)
                    Text(verbatim: customer.phoneNumber)
                        .font(DashboardTypeScale.body)
                        .foregroundStyle(brand.muted)
                }
                .frame(maxWidth: .infinity, alignment: .leading)
                PartyBadgeView(
                    key: customer.isActive ? "common_active" : "common_inactive",
                    active: customer.isActive
                )
            }
            if let taxId {
                Text(verbatim: taxId)
                    .font(DashboardTypeScale.micro)
                    .foregroundStyle(brand.ink2)
            } else {
                Text("supplier_gst_unregistered")
                    .font(DashboardTypeScale.micro)
                    .foregroundStyle(brand.ink2)
            }
            SectionDivider()
            let layout =
                textSize.isAccessibilitySize
                ? AnyLayout(VStackLayout(alignment: .leading, spacing: Measure.small))
                : AnyLayout(HStackLayout(spacing: Measure.small))
            layout {
                amountDetail("customer_credit_limit", amount: customer.creditLimit)
                if !textSize.isAccessibilitySize { Spacer() }
                amountDetail("dashboard_customer_due", amount: customer.outstandingDue)
            }
        }
    }

    private func amountDetail(_ key: String, amount: Decimal?) -> some View {
        VStack(alignment: .leading, spacing: Measure.micro) {
            Text(LocalizedStringKey(key))
                .font(DashboardTypeScale.micro)
                .foregroundStyle(brand.muted)
            Text(verbatim: amount.map(PartyLogic.formatAmount) ?? "—")
                .font(DashboardTypeScale.bodyStrong)
                .foregroundStyle(brand.ink)
        }
    }
}

private struct AddCustomerView: View {
    @Environment(RetailModel.self) private var model
    @Environment(\.brand) private var brand
    @Environment(\.dynamicTypeSize) private var textSize
    let isOwner: Bool
    let canManageCredit: Bool
    let wideBody: Bool

    var body: some View {
        let draft = model.parties.customerDraft
        VStack(spacing: Measure.none) {
            PartyFormHeaderView(
                titleKey: "customer_add",
                subtitleKey: "customer_add_desc",
                onBack: model.closeAddCustomer
            )
            if !textSize.isAccessibilitySize {
                PartyStepStripView(onStepTwo: draft.step == .form, stepTwoKey: "customer_form_title")
            }
            let operation: PartyOperation = draft.step == .lookup ? .customerLookup : .customerSave
            if let deadline = model.parties.throttled[operation] {
                HStack {
                    Text("throttled")
                    Text(deadline, style: .timer).monospacedDigit()
                }
            }
            if model.parties.submitting {
                ProgressView()
                    .frame(maxWidth: .infinity)
                    .padding(.vertical, Measure.micro)
            }
            switch draft.step {
            case .choice: gstChoice
            case .lookup: gstLookup
            case .form: formStepBody
            }
        }
        .disabled(model.parties.writing)
    }

    private var gstChoice: some View {
        VStack(spacing: Measure.none) {
            List {
                if let error = model.parties.errorKey { Notice(key: error, tone: .error) }
                Section {
                    registrationOption(
                        title: "party_gst_registered",
                        hint: "party_gst_registered_hint",
                        symbol: "doc.text.magnifyingglass"
                    ) {
                        model.parties.customerDraft.registeredChoice = true
                        model.parties.customerDraft.step = .lookup
                    }
                    registrationOption(
                        title: "party_gst_unregistered",
                        hint: "party_gst_unregistered_hint",
                        symbol: "square.and.pencil"
                    ) {
                        model.parties.customerDraft.registeredChoice = false
                        model.parties.customerDraft.lookupGstin = ""
                        model.parties.customerDraft.useManualEntry()
                    }
                } header: {
                    Heading("party_gst_title")
                        .textCase(nil)
                        .foregroundStyle(brand.ink)
                        .padding(.bottom, Measure.small)
                }
            }
            .listStyle(.insetGrouped)
            .disabled(model.parties.submitting)
            HStack {
                Button("cancel", action: model.closeAddCustomer)
                    .buttonStyle(.bordered)
                    .tint(brand.ink2)
                    .disabled(model.parties.submitting)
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
        @Bindable var bindable = model
        let draft = model.parties.customerDraft
        let manualKey = draft.lookupExpired ? "gst_keep_manual" : "gst_manual"
        return VStack(spacing: Measure.none) {
            ScrollView {
                VStack(alignment: .leading, spacing: Measure.regular) {
                    if let error = model.parties.errorKey { Notice(key: error, tone: .error) }
                    GroupedSection {
                        Heading("party_gst_lookup_title")
                        Text("party_gst_lookup_hint").font(TypeScale.subheadline).foregroundStyle(brand.muted)
                        if draft.lookupExpired { Notice(key: "gst_expired", tone: .attention) }
                        FormField(key: "gstin", value: $bindable.parties.customerDraft.lookupGstin, uppercase: true)
                        Button {
                            model.parties.customerDraft.useManualEntry()
                        } label: {
                            Text(LocalizedStringKey(manualKey))
                                .foregroundStyle(brand.primaryInk)
                                .frame(maxWidth: .infinity)
                        }
                        .buttonStyle(.bordered)
                        .controlSize(.large)
                        .disabled(model.parties.submitting)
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
                submitting: model.parties.submitting,
                canSubmit: !model.parties.throttled.keys.contains(.customerLookup),
                onCancel: { model.parties.customerDraft.step = .choice },
                onSubmit: model.lookupCustomerGST,
                secondaryKey: "back",
                submitIcon: nil
            )
        }
        .onChange(of: draft.lookupGstin) { model.invalidateCustomerLookup() }
    }

    private var formStepBody: some View {
        VStack(spacing: Measure.none) {
            ScrollView {
                VStack(alignment: .leading, spacing: Measure.regular) {
                    notices
                    let layout =
                        wideBody
                        ? AnyLayout(HStackLayout(alignment: .top, spacing: Measure.hingeGap))
                        : AnyLayout(VStackLayout(alignment: .leading, spacing: Measure.regular))
                    layout {
                        identityCard.frame(maxWidth: .infinity)
                        creditCard.frame(maxWidth: .infinity)
                    }
                }
                .padding(Measure.regular)
            }
            .scrollDismissesKeyboard(.interactively)
            PartyFooterBarView(
                submitKey: "customer_add",
                submitId: "submit-customer",
                submitting: model.parties.submitting,
                canSubmit: !model.parties.throttled.keys.contains(.customerSave)
                    && !model.parties.customerDraft.lookupExpired,
                onCancel: model.closeAddCustomer,
                onSubmit: model.submitCustomer
            )
        }
        .id(model.parties.customerDraft.prefillVersion)
    }

    @ViewBuilder private var notices: some View {
        if let errorKey = model.parties.errorKey { Notice(key: errorKey, tone: .error) }
        if model.parties.customerDraft.lookupExpired {
            Notice(key: "gst_expired", tone: .attention)
            SecondaryAction("gst_keep_manual") {
                model.parties.customerDraft.lookupId = nil
                model.parties.customerDraft.lookupExpired = false
            }
        } else if model.parties.customerDraft.lookupId != nil {
            RegistrationStatusView(status: model.parties.customerDraft.lookupStatus)
        }
    }

    private var identityCard: some View {
        @Bindable var bindable = model
        let draft = model.parties.customerDraft
        let isUin = draft.registrationType == .uin
        let alsoSupplier = isOwner && draft.alsoAddAsSupplier && !isUin
        let regTypes = CustomerRegType.allCases
        return GroupedSection {
            PartyCardHeaderView(titleKey: "customer_form_title", actionKey: "party_gst_find") {
                model.parties.customerDraft.registeredChoice = true
                model.parties.customerDraft.lookupGstin = draft.gstin
                model.parties.customerDraft.step = .lookup
            }
            FormField(key: "customer_name", value: $bindable.parties.customerDraft.name)
            FormField(key: "customer_phone", value: $bindable.parties.customerDraft.phoneNumber, keyboard: .phonePad)
            FormField(key: "customer_address", value: $bindable.parties.customerDraft.address)
            FormField(
                key: isUin ? "customer_uin" : "customer_gstin_opt",
                value: Binding(get: { draft.gstin }, set: { model.parties.customerDraft.editTaxNumber($0) }),
                uppercase: true
            )
            if !draft.gstin.trimmed.isEmpty {
                MenuPickerControl(
                    labelKey: "customer_gst_type",
                    optionKeys: regTypes.map {
                        $0 == .automatic && draft.registeredChoice == true ? "customer_gst_type" : $0.labelKey
                    },
                    selectedIndex: regTypes.firstIndex(of: draft.registrationType) ?? 0
                ) { index in
                    model.parties.customerDraft.selectType(regTypes[index])
                }
            }
            PartyStatePickerView(
                labelKey: alsoSupplier ? "supplier_state" : "customer_state_opt",
                stateCode: $bindable.parties.customerDraft.stateCode,
                placeholderKey: "supplier_gst_choose_state"
            )
            if alsoSupplier {
                FormField(key: "supplier_city", value: $bindable.parties.customerDraft.supplierCity)
                FormField(key: "supplier_pin", value: $bindable.parties.customerDraft.supplierPin, keyboard: .numberPad)
            }
        }
    }

    private var creditCard: some View {
        @Bindable var bindable = model
        let draft = model.parties.customerDraft
        let modes = CreditPolicyMode.allCases
        return GroupedSection {
            PartyCardHeaderView(titleKey: "customer_credit_policy")
            if !canManageCredit {
                Notice(key: "customer_credit_staff_readonly", tone: .information)
            } else {
                SegmentedChoiceControl(
                    keys: modes.map(\.labelKey),
                    selectedIndex: modes.firstIndex(of: draft.creditPolicyMode) ?? 0
                ) { index in
                    model.parties.customerDraft.creditPolicyMode = modes[index]
                }
                Text(LocalizedStringKey(draft.creditPolicyMode.hintKey))
                    .font(DashboardTypeScale.body)
                    .foregroundStyle(brand.muted)
                if draft.creditPolicyMode == .enforced {
                    PrefixedFormField(
                        key: "customer_credit_limit",
                        prefix: PartyConstants.rupeePrefix,
                        value: $bindable.parties.customerDraft.creditLimit
                    )
                    FormField(
                        key: "customer_credit_terms",
                        value: $bindable.parties.customerDraft.creditTermsDays,
                        keyboard: .numberPad
                    )
                    Text("customer_credit_terms_hint")
                        .font(DashboardTypeScale.micro)
                        .foregroundStyle(brand.muted)
                }
            }
            if isOwner && draft.registrationType != .uin {
                PartyCrossCheckRowView(
                    key: "party_also_supplier",
                    checked: $bindable.parties.customerDraft.alsoAddAsSupplier
                )
            }
            PartyToggleRowView(key: "customer_is_active", isOn: $bindable.parties.customerDraft.isActive)
        }
    }
}
