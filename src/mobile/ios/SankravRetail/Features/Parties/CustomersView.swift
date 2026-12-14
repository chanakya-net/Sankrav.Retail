import SwiftUI

struct CustomersView: View {
    @Environment(RetailModel.self) private var model
    @Environment(\.brand) private var brand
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
            ZStack(alignment: .bottomTrailing) {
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
                                Text("customer_empty_desc")
                                    .font(TypeScale.subheadline)
                                    .foregroundStyle(brand.muted)
                                Button("customer_add", action: model.openAddCustomer)
                                    .disabled(model.parties.pending != nil)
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
                    .padding(.bottom, Measure.fabClearance)
                }
                .scrollDismissesKeyboard(.interactively)
                .refreshable { model.refreshCustomers() }

                Button(action: model.openAddCustomer) {
                    HStack(spacing: Measure.compact) {
                        Image(systemName: "plus")
                            .font(DashboardTypeScale.bodyStrong)
                        Text("customer_add")
                    }
                }
                .buttonStyle(.borderedProminent)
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
            .toolbar {
                ToolbarItem(placement: .topBarTrailing) {
                    Button(action: model.refreshCustomers) {
                        Image(systemName: "arrow.clockwise")
                    }
                    .disabled(model.parties.customersLoading)
                    .accessibilityLabel(Text("refresh"))
                    .accessibilityIdentifier("customers-refresh")
                }
            }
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
            HStack {
                amountDetail("customer_credit_limit", amount: customer.creditLimit)
                Spacer()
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
    let isOwner: Bool
    let canManageCredit: Bool
    let wideBody: Bool

    var body: some View {
        @Bindable var bindable = model
        let draft = model.parties.customerDraft
        VStack(spacing: Measure.none) {
            PartyFormHeaderView(
                titleKey: "customer_add",
                subtitleKey: "customer_add_desc",
                onBack: model.closeAddCustomer
            )
            PartyStepStripView(onStepTwo: draft.step == .form, stepTwoKey: "customer_form_title")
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
            if draft.step != .form {
                PartyGstStepView(
                    step: draft.step,
                    registeredChoice: draft.registeredChoice,
                    lookupGstin: $bindable.parties.customerDraft.lookupGstin,
                    lookupExpired: draft.lookupExpired,
                    submitting: model.parties.submitting,
                    coolingDown: model.parties.throttled.keys.contains(.customerLookup),
                    errorKey: model.parties.errorKey,
                    wideBody: wideBody,
                    onSelectChoice: { choice in
                        model.parties.customerDraft.registeredChoice = choice
                        if !choice { model.parties.customerDraft.lookupGstin = "" }
                    },
                    onContinueChoice: continueFromChoice,
                    onBackToChoice: { model.parties.customerDraft.step = .choice },
                    onLookup: model.lookupCustomerGST,
                    onSkipManual: skipToManual,
                    onCancel: model.closeAddCustomer
                )
                .onChange(of: draft.lookupGstin) {
                    model.invalidateCustomerLookup()
                }
            } else {
                formStepBody
            }
        }
        .disabled(model.parties.writing)
    }

    private func continueFromChoice() {
        if model.parties.customerDraft.registeredChoice == true {
            model.parties.customerDraft.step = .lookup
        } else {
            skipToManual()
        }
    }

    private func skipToManual() {
        model.parties.customerDraft.useManualEntry()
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
