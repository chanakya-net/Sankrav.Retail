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

    private var filteredSuppliers: [SupplierDTO] {
        let query = model.parties.supplierSearch.trimmed.lowercased()
        guard !query.isEmpty else { return model.parties.suppliers }
        return model.parties.suppliers.filter { supplier in
            supplier.name.lowercased().contains(query)
                || (supplier.city ?? "").lowercased().contains(query)
                || (supplier.gstin ?? "").lowercased().contains(query)
        }
    }

    private var directoryView: some View {
        @Bindable var bindable = model
        return NavigationStack {
            ZStack(alignment: .bottomTrailing) {
                ScrollView {
                    VStack(alignment: .leading, spacing: Measure.regular) {
                        if model.parties.suppliersLoading {
                            ProgressView()
                                .frame(maxWidth: .infinity)
                        }
                        if !isOwner { Notice(key: "access_denied", tone: .attention) }
                        if let errorKey = model.parties.errorKey { Notice(key: errorKey, tone: .error) }
                        if filteredSuppliers.isEmpty && !model.parties.suppliersLoading {
                            GroupedSection {
                                Text("supplier_empty")
                                    .font(DashboardTypeScale.sectionTitle)
                                    .foregroundStyle(brand.ink)
                                Text("supplier_empty_desc")
                                    .font(TypeScale.subheadline)
                                    .foregroundStyle(brand.muted)
                                if isOwner {
                                    MainAction("supplier_add", action: model.openAddSupplier)
                                }
                            }
                        } else if wideBody {
                            AdaptiveRow(split: .equal, spacing: Measure.regular, minExpandedWidth: Measure.twoPaneMin) {
                                ForEach(filteredSuppliers) { supplierCard($0) }
                            }
                        } else {
                            ForEach(filteredSuppliers) { supplierCard($0) }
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
                    .buttonStyle(FloatingCapsuleActionStyle())
                    .padding(Measure.regular)
                    .accessibilityIdentifier("add-supplier-button")
                }
            }
            .background(brand.bg)
            .navigationTitle(Text("nav_suppliers"))
            .navigationBarTitleDisplayMode(.inline)
            .searchable(text: $bindable.parties.supplierSearch, prompt: Text("common_search"))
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
        let taxLabel = supplier.gstin?.nonempty ?? supplier.registrationType?.nonempty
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
                    Text("supplier_gst_unregistered")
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
                    errorKey: model.parties.errorKey,
                    wideBody: wideBody,
                    onSelectChoice: { model.parties.supplierDraft.registeredChoice = $0 },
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
    }

    private func continueFromChoice() {
        let registered = model.parties.supplierDraft.registeredChoice == true
        model.parties.supplierDraft.step = registered ? .lookup : .form
        if !registered { model.parties.supplierDraft.registrationType = .unregistered }
    }

    private func skipToManual() {
        model.parties.supplierDraft.step = .form
        model.parties.supplierDraft.lookupId = nil
        model.parties.supplierDraft.lookupExpired = false
    }

    private var formStepBody: some View {
        VStack(spacing: Measure.none) {
            ScrollView {
                VStack(alignment: .leading, spacing: Measure.regular) {
                    notices
                    if wideBody {
                        HStack(alignment: .top, spacing: Measure.hingeGap) {
                            infoCard.frame(maxWidth: .infinity)
                            gstCard.frame(maxWidth: .infinity)
                        }
                    } else {
                        infoCard
                        gstCard
                    }
                }
                .padding(Measure.regular)
            }
            .scrollDismissesKeyboard(.interactively)
            PartyFooterBarView(
                submitKey: "supplier_add",
                submitId: "submit-supplier",
                submitting: model.parties.submitting,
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
            Notice(key: "gst_fetched", tone: .success)
        }
    }

    private var infoCard: some View {
        @Bindable var bindable = model
        let draft = model.parties.supplierDraft
        return GroupedSection {
            PartyCardHeaderView(titleKey: "supplier_info", actionKey: "party_gst_find") {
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
                applyRegType(regTypes[index])
            }
            if draft.registrationType.requiresGSTIN {
                FormField(key: "gstin", value: $bindable.parties.supplierDraft.gstin, uppercase: true)
                    .onChange(of: model.parties.supplierDraft.gstin) { _, value in
                        inferFromGSTIN(value)
                    }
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

    private func applyRegType(_ regType: SupplierRegType) {
        model.parties.supplierDraft.registrationType = regType
        if regType == .overseas {
            model.parties.supplierDraft.gstin = ""
            model.parties.supplierDraft.pan = ""
            model.parties.supplierDraft.stateCode = "96"
            model.parties.supplierDraft.alsoAddAsCustomer = false
        } else {
            if regType == .unregistered { model.parties.supplierDraft.gstin = "" }
            if model.parties.supplierDraft.stateCode == "96" {
                model.parties.supplierDraft.stateCode = ""
            }
        }
    }

    private func inferFromGSTIN(_ raw: String) {
        let normalized = raw.trimmed.uppercased()
        if model.parties.supplierDraft.stateCode.isEmpty && normalized.count >= 2 {
            model.parties.supplierDraft.stateCode = String(normalized.prefix(2))
        }
        if model.parties.supplierDraft.pan.isEmpty && normalized.count >= 12 {
            model.parties.supplierDraft.pan = String(normalized.dropFirst(2).prefix(10))
        }
    }
}
