import SwiftUI

struct SuppliersView: View {
    @Environment(RetailModel.self) private var model
    @Environment(\.brand) private var brand
    let isOwner: Bool
    let wideBody: Bool

    var body: some View {
        if model.parties.addingSupplier && isOwner {
            AddSupplierView(wideBody: wideBody)
        } else {
            directoryView
        }
    }

    private var directoryView: some View {
        NavigationStack {
            ZStack(alignment: .bottomTrailing) {
                ScrollView {
                    VStack(alignment: .leading, spacing: Measure.regular) {
                        if model.parties.suppliersLoading {
                            ProgressView()
                                .frame(maxWidth: .infinity)
                        }
                        if !isOwner { Notice(key: "access_denied", tone: .attention) }
                        if let errorKey = model.parties.errorKey { Notice(key: errorKey, tone: .error) }
                        if model.parties.pending != nil {
                            Text("party_save_unknown")
                        }
                        if model.parties.suppliers.isEmpty && !model.parties.suppliersLoading
                            && model.parties.errorKey == nil
                        {
                            GroupedSection {
                                Text("supplier_empty")
                                    .font(DashboardTypeScale.sectionTitle)
                                    .foregroundStyle(brand.ink)
                                Text("supplier_empty_desc")
                                    .font(TypeScale.subheadline)
                                    .foregroundStyle(brand.muted)
                                if isOwner {
                                    Button("supplier_add", action: model.openAddSupplier)
                                        .disabled(model.parties.pending != nil)
                                }
                            }
                        } else {
                            let columns = Array(repeating: GridItem(.flexible()), count: wideBody ? 2 : 1)
                            LazyVGrid(columns: columns, spacing: Measure.regular) {
                                ForEach(model.parties.suppliers) { supplierCard($0) }
                            }
                            .id(model.parties.supplierPage)
                        }
                        if model.parties.supplierPage > 1 || model.parties.supplierHasNext {
                            HStack {
                                Button("dashboard_prev") { model.browseSuppliers(page: model.parties.supplierPage - 1) }
                                    .disabled(model.parties.supplierPage <= 1)
                                Spacer()
                                Button("dashboard_next") { model.browseSuppliers(page: model.parties.supplierPage + 1) }
                                    .disabled(!model.parties.supplierHasNext)
                            }
                            .buttonStyle(.bordered)
                            .disabled(model.parties.suppliersLoading)
                        }
                        if model.parties.pending == .supplier {
                            Text(verbatim: model.parties.supplierDraft.name)
                            Group {
                                Button("party_found") { model.resolveParty(.supplier, resume: false) }
                                Button("party_review_retry") { model.resolveParty(.supplier, resume: true) }
                                    .disabled(model.parties.supplierHasNext)
                            }
                            .buttonStyle(.bordered)
                            .disabled(!model.parties.canResolve(.supplier))
                        }
                    }
                    .padding(.horizontal, Measure.regular)
                    .padding(.top, Measure.regular)
                    .padding(.bottom, Measure.fabClearance)
                }
                .scrollDismissesKeyboard(.interactively)
                .refreshable { model.refreshSuppliers() }

                if isOwner {
                    Button(action: model.openAddSupplier) {
                        HStack(spacing: Measure.compact) {
                            Image(systemName: "plus")
                                .font(DashboardTypeScale.bodyStrong)
                            Text("supplier_add")
                        }
                    }
                    .buttonStyle(.borderedProminent)
                    .disabled(model.parties.pending != nil)
                    .padding(Measure.regular)
                    .accessibilityIdentifier("add-supplier-button")
                }
            }
            .background(brand.bg)
            .navigationTitle(Text("nav_suppliers"))
            .navigationBarTitleDisplayMode(.inline)
            .searchable(
                text: Binding(
                    get: { model.parties.supplierSearch },
                    set: { if model.parties.pending == nil { model.browseSuppliers(page: 1, search: $0) } }
                ),
                prompt: Text("common_search")
            )
            .toolbar {
                ToolbarItem(placement: .topBarTrailing) {
                    Button(action: model.refreshSuppliers) {
                        Image(systemName: "arrow.clockwise")
                    }
                    .disabled(model.parties.suppliersLoading)
                    .accessibilityLabel(Text("refresh"))
                    .accessibilityIdentifier("suppliers-refresh")
                }
            }
        }
    }

    private func supplierCard(_ supplier: SupplierDTO) -> some View {
        let location = [supplier.city, supplier.pin]
            .compactMap { $0?.nonempty }
            .joined(separator: ", ")
        let taxLabel = supplier.gstin?.nonempty
        let type = SupplierRegType(rawValue: supplier.registrationType ?? "Unregistered")
        return GroupedSection(spacing: Measure.small) {
            HStack(alignment: .center, spacing: Measure.small) {
                VStack(alignment: .leading, spacing: Measure.micro) {
                    Text(verbatim: supplier.name)
                        .font(DashboardTypeScale.sectionTitle)
                        .foregroundStyle(brand.ink)
                    if !location.isEmpty {
                        Text(verbatim: location)
                            .font(DashboardTypeScale.body)
                            .foregroundStyle(brand.muted)
                    }
                }
                .frame(maxWidth: .infinity, alignment: .leading)
                if supplier.isPreferred {
                    PartyBadgeView(key: "supplier_preferred", active: true, primary: true)
                }
                PartyBadgeView(
                    key: supplier.isActive ? "common_active" : "common_inactive",
                    active: supplier.isActive
                )
            }
            HStack {
                if let taxLabel {
                    Text(verbatim: taxLabel)
                        .font(DashboardTypeScale.micro)
                        .foregroundStyle(brand.ink2)
                } else {
                    Text(LocalizedStringKey(type?.labelKey ?? "sub_not_recorded"))
                        .font(DashboardTypeScale.micro)
                        .foregroundStyle(brand.ink2)
                }
                Spacer()
                VStack(alignment: .trailing, spacing: Measure.micro) {
                    Text("supplier_balance_due")
                        .font(DashboardTypeScale.micro)
                        .foregroundStyle(brand.muted)
                    Text(verbatim: PartyLogic.formatAmount(supplier.balanceDue))
                        .font(DashboardTypeScale.bodyStrong)
                        .foregroundStyle(brand.ink)
                }
            }
        }
    }
}

private struct AddSupplierView: View {
    @Environment(RetailModel.self) private var model
    @Environment(\.brand) private var brand
    let wideBody: Bool

    var body: some View {
        @Bindable var bindable = model
        let draft = model.parties.supplierDraft
        VStack(spacing: Measure.none) {
            PartyFormHeaderView(
                titleKey: "supplier_add",
                subtitleKey: "supplier_add_desc",
                onBack: model.closeAddSupplier
            )
            PartyStepStripView(onStepTwo: draft.step == .form, stepTwoKey: "supplier_info")
            let operation: PartyOperation = draft.step == .lookup ? .supplierLookup : .supplierSave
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
                    lookupGstin: $bindable.parties.supplierDraft.lookupGstin,
                    lookupExpired: draft.lookupExpired,
                    submitting: model.parties.submitting,
                    coolingDown: model.parties.throttled.keys.contains(.supplierLookup),
                    errorKey: model.parties.errorKey,
                    wideBody: wideBody,
                    onSelectChoice: { choice in
                        model.parties.supplierDraft.registeredChoice = choice
                        if !choice { model.parties.supplierDraft.lookupGstin = "" }
                    },
                    onContinueChoice: continueFromChoice,
                    onBackToChoice: { model.parties.supplierDraft.step = .choice },
                    onLookup: model.lookupSupplierGST,
                    onSkipManual: skipToManual,
                    onCancel: model.closeAddSupplier
                )
                .onChange(of: draft.lookupGstin) {
                    model.invalidateSupplierLookup()
                }
            } else {
                formStepBody
            }
        }
        .disabled(model.parties.writing)
    }

    private func continueFromChoice() {
        if model.parties.supplierDraft.registeredChoice == true {
            model.parties.supplierDraft.step = .lookup
        } else {
            skipToManual()
        }
    }

    private func skipToManual() {
        model.parties.supplierDraft.useManualEntry()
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
                        infoCard.frame(maxWidth: .infinity)
                        gstCard.frame(maxWidth: .infinity)
                    }
                }
                .padding(Measure.regular)
            }
            .scrollDismissesKeyboard(.interactively)
            PartyFooterBarView(
                submitKey: "supplier_add",
                submitId: "submit-supplier",
                submitting: model.parties.submitting,
                canSubmit: !model.parties.throttled.keys.contains(.supplierSave)
                    && !model.parties.supplierDraft.lookupExpired,
                onCancel: model.closeAddSupplier,
                onSubmit: model.submitSupplier
            )
        }
        .id(model.parties.supplierDraft.prefillVersion)
    }

    @ViewBuilder private var notices: some View {
        if let errorKey = model.parties.errorKey { Notice(key: errorKey, tone: .error) }
        if model.parties.supplierDraft.lookupExpired {
            Notice(key: "gst_expired", tone: .attention)
            SecondaryAction("gst_keep_manual") {
                model.parties.supplierDraft.lookupId = nil
                model.parties.supplierDraft.lookupExpired = false
            }
        } else if model.parties.supplierDraft.lookupId != nil {
            RegistrationStatusView(status: model.parties.supplierDraft.lookupStatus)
        }
    }

    private var infoCard: some View {
        @Bindable var bindable = model
        let draft = model.parties.supplierDraft
        return GroupedSection {
            PartyCardHeaderView(titleKey: "supplier_info", actionKey: "party_gst_find") {
                model.parties.supplierDraft.registeredChoice = true
                model.parties.supplierDraft.lookupGstin = draft.gstin
                model.parties.supplierDraft.step = .lookup
            }
            FormField(key: "supplier_name", value: $bindable.parties.supplierDraft.name)
            FormField(key: "supplier_contact", value: $bindable.parties.supplierDraft.contactPersonName)
            FormField(
                key: "supplier_phone",
                value: $bindable.parties.supplierDraft.contactPersonPhone,
                keyboard: .phonePad
            )
            FormField(key: "supplier_address", value: $bindable.parties.supplierDraft.address)
            FormField(key: "supplier_city", value: $bindable.parties.supplierDraft.city)
            FormField(key: "supplier_pin", value: $bindable.parties.supplierDraft.pin, keyboard: .numberPad)
        }
    }

    private var gstCard: some View {
        @Bindable var bindable = model
        let draft = model.parties.supplierDraft
        let isOverseas = draft.registrationType == .overseas
        let regTypes = SupplierRegType.allCases
        return GroupedSection {
            PartyCardHeaderView(titleKey: "supplier_gst_title")
            MenuPickerControl(
                labelKey: "supplier_gst_type",
                optionKeys: regTypes.map(\.labelKey),
                selectedIndex: regTypes.firstIndex(of: draft.registrationType) ?? 0
            ) { index in
                model.parties.supplierDraft.selectType(regTypes[index])
            }
            if draft.registrationType.requiresGSTIN {
                FormField(
                    key: "gstin",
                    value: Binding(get: { draft.gstin }, set: { model.parties.supplierDraft.editTaxNumber($0) }),
                    uppercase: true
                )
            }
            if isOverseas {
                VStack(alignment: .leading, spacing: Measure.micro) {
                    Text("supplier_state")
                        .font(TypeScale.subheadline)
                        .foregroundStyle(brand.ink2)
                    Text("supplier_gst_foreign")
                        .font(TypeScale.headline)
                        .foregroundStyle(brand.ink)
                }
            } else {
                PartyStatePickerView(
                    labelKey: "supplier_state",
                    stateCode: $bindable.parties.supplierDraft.stateCode,
                    placeholderKey: "supplier_gst_choose_state"
                )
                FormField(key: "supplier_gst_pan", value: $bindable.parties.supplierDraft.pan, uppercase: true)
            }
            FormField(key: "supplier_gst_legal_name", value: $bindable.parties.supplierDraft.legalName)
            if !isOverseas {
                PartyCrossCheckRowView(
                    key: "party_also_customer",
                    checked: $bindable.parties.supplierDraft.alsoAddAsCustomer
                )
            }
            PartyToggleRowView(key: "supplier_is_active", isOn: $bindable.parties.supplierDraft.isActive)
            PartyToggleRowView(key: "supplier_is_preferred", isOn: $bindable.parties.supplierDraft.isPreferred)
        }
    }

}
