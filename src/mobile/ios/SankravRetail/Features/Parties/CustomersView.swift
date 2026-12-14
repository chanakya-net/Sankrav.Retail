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

    private var filteredCustomers: [CustomerDTO] {
        let query = model.parties.customerSearch.trimmed.lowercased()
        guard !query.isEmpty else { return model.parties.customers }
        return model.parties.customers.filter { customer in
            customer.name.lowercased().contains(query)
                || customer.phoneNumber.lowercased().contains(query)
                || (customer.gstin ?? "").lowercased().contains(query)
        }
    }

    private var directoryView: some View {
        @Bindable var bindable = model
        return NavigationStack {
            ZStack(alignment: .bottomTrailing) {
                ScrollView {
                    VStack(alignment: .leading, spacing: Measure.regular) {
                        if model.parties.customersLoading {
                            ProgressView()
                                .frame(maxWidth: .infinity)
                        }
                        if let errorKey = model.parties.errorKey { Notice(key: errorKey, tone: .error) }
                        if filteredCustomers.isEmpty && !model.parties.customersLoading {
                            GroupedSection {
                                Text("customer_empty")
                                    .font(DashboardTypeScale.sectionTitle)
                                    .foregroundStyle(brand.ink)
                                Text("customer_empty_desc")
                                    .font(TypeScale.subheadline)
                                    .foregroundStyle(brand.muted)
                                MainAction("customer_add", action: model.openAddCustomer)
                            }
                        } else if wideBody {
                            AdaptiveRow(split: .equal, spacing: Measure.regular, minExpandedWidth: Measure.twoPaneMin) {
                                ForEach(filteredCustomers) { customerCard($0) }
                            }
                        } else {
                            ForEach(filteredCustomers) { customerCard($0) }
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
                .buttonStyle(FloatingCapsuleActionStyle())
                .padding(Measure.regular)
                .accessibilityIdentifier("add-customer-button")
            }
            .background(brand.bg)
            .navigationTitle(Text("nav_customers"))
            .navigationBarTitleDisplayMode(.inline)
            .searchable(text: $bindable.parties.customerSearch, prompt: Text("common_search"))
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
                amountDetail("dashboard_customer_due", amount: customer.outstandingDue ?? 0)
            }
        }
    }

    private func amountDetail(_ key: String, amount: Decimal) -> some View {
        VStack(alignment: .leading, spacing: Measure.micro) {
            Text(LocalizedStringKey(key))
                .font(DashboardTypeScale.micro)
                .foregroundStyle(brand.muted)
            Text(verbatim: PartyLogic.formatAmount(amount))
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
                    errorKey: model.parties.errorKey,
                    wideBody: wideBody,
                    onSelectChoice: { model.parties.customerDraft.registeredChoice = $0 },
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
    }

    private func continueFromChoice() {
        model.parties.customerDraft.step = model.parties.customerDraft.registeredChoice == true ? .lookup : .form
    }

    private func skipToManual() {
        model.parties.customerDraft.step = .form
        model.parties.customerDraft.lookupId = nil
        model.parties.customerDraft.lookupExpired = false
    }

    private var formStepBody: some View {
        VStack(spacing: Measure.none) {
            ScrollView {
                VStack(alignment: .leading, spacing: Measure.regular) {
                    notices
                    if wideBody {
                        HStack(alignment: .top, spacing: Measure.hingeGap) {
                            identityCard.frame(maxWidth: .infinity)
                            creditCard.frame(maxWidth: .infinity)
                        }
                    } else {
                        identityCard
                        creditCard
                    }
                }
                .padding(Measure.regular)
            }
            .scrollDismissesKeyboard(.interactively)
            PartyFooterBarView(
                submitKey: "customer_add",
                submitId: "submit-customer",
                submitting: model.parties.submitting,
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
            Notice(key: "gst_fetched", tone: .success)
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
                model.parties.customerDraft.lookupGstin = draft.gstin
                model.parties.customerDraft.step = .lookup
            }
            FormField(key: "customer_name", value: $bindable.parties.customerDraft.name)
            FormField(key: "customer_phone", value: $bindable.parties.customerDraft.phoneNumber, keyboard: .phonePad)
            FormField(key: "customer_address", value: $bindable.parties.customerDraft.address)
            FormField(
                key: isUin ? "customer_uin" : "customer_gstin_opt",
                value: $bindable.parties.customerDraft.gstin,
                uppercase: true
            )
            .onChange(of: model.parties.customerDraft.gstin) { _, value in
                let normalized = value.trimmed.uppercased()
                if model.parties.customerDraft.stateCode.isEmpty && normalized.count >= 2 {
                    model.parties.customerDraft.stateCode = String(normalized.prefix(2))
                }
            }
            if !draft.gstin.trimmed.isEmpty {
                MenuPickerControl(
                    labelKey: "customer_gst_type",
                    optionKeys: regTypes.map(\.labelKey),
                    selectedIndex: regTypes.firstIndex(of: draft.registrationType) ?? 0
                ) { index in
                    model.parties.customerDraft.registrationType = regTypes[index]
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
