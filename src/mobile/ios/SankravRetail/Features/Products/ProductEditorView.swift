import SwiftUI

struct ProductEditorView: View {
    @Environment(RetailModel.self) private var model
    @Environment(\.brand) private var brand
    private enum Field: Hashable { case name, description, barcode, unit, hsn, rate }
    @FocusState private var editing: Field?
    private let precisionKeys = ["precision_0", "precision_1", "precision_2", "precision_3"]

    private var state: ProductsState { model.products }
    private var replacingBarcode: Binding<Bool> {
        Binding(
            get: { state.replacementBarcode != nil },
            set: { shown in if !shown { model.resolveBarcode(replace: false) } }
        )
    }
    private var draft: Binding<ProductDraft> {
        Binding(get: { state.edit?.draft ?? ProductDraft() }, set: model.updateProduct)
    }

    var body: some View {
        NavigationStack {
            Form {
                if state.loading {
                    ProgressView()
                } else if state.mode == nil {
                    Section {
                        if let error = state.errorKey { Text(LocalizedStringKey(error)) }
                        Button("retry", action: model.loadProductMode).disabled(state.cooling)
                    }
                } else {
                    identity
                    units
                    if state.mode != .noGST { classification }
                }
            }
            .disabled(state.saving)
            .scrollDismissesKeyboard(.interactively)
            .safeAreaInset(edge: .top) {
                if state.mode != nil, let key = state.errorKey {
                    Label(LocalizedStringKey(key), systemImage: "exclamationmark.circle")
                        .font(.callout)
                        .foregroundStyle(brand.dangerFg)
                        .padding()
                        .frame(maxWidth: .infinity)
                        .background(.bar)
                }
            }
            .navigationTitle(Text("product_add_new_product"))
            .navigationBarTitleDisplayMode(.inline)
            .toolbar {
                ToolbarItem(placement: .cancellationAction) {
                    Button("cancel", systemImage: "xmark", role: .cancel, action: model.closeProduct)
                        .disabled(state.saving)
                        .accessibilityIdentifier("product-cancel")
                }
                ToolbarItem(placement: .confirmationAction) {
                    if state.saving {
                        ProgressView()
                    } else {
                        Button("product_save_product", systemImage: "checkmark", action: model.saveProduct)
                            .disabled(state.mode == nil || state.cooling)
                            .accessibilityIdentifier("product-save")
                    }
                }
                ToolbarItemGroup(placement: .keyboard) {
                    Spacer()
                    Button("done") { editing = nil }
                }
            }
        }
        .interactiveDismissDisabled(state.saving || draft.wrappedValue != ProductDraft())
    }

    @ViewBuilder private var identity: some View {
        Section {
            TextField("product_name", text: draft.name)
                .focused($editing, equals: .name)
                .accessibilityIdentifier("product-name")
            TextField("product_description", text: draft.description, axis: .vertical)
                .focused($editing, equals: .description)
            Toggle("common_active", isOn: draft.active)
        }
        Section("product_barcode") {
            VStack(spacing: Measure.small) {
                TextField("product_barcode", text: draft.barcode)
                    .textInputAutocapitalization(.never)
                    .autocorrectionDisabled()
                    .focused($editing, equals: .barcode)
                    .accessibilityIdentifier("product-barcode")
                HStack(spacing: Measure.regular) {
                    ProductScanButton(accept: model.scanProductBarcode)
                        .accessibilityIdentifier("product-scan")
                    Button("product_generate_barcode", systemImage: "wand.and.stars") {
                        editing = nil
                        model.generateProductBarcode()
                    }
                    .accessibilityIdentifier("product-generate")
                }
                .frame(maxWidth: .infinity)
                .labelStyle(.iconOnly)
                .buttonStyle(.bordered)
                .buttonBorderShape(.circle)
                .controlSize(.large)
                .foregroundStyle(brand.primaryInk)
                .disabled(state.cooling)
            }
            .alert("replace_barcode", isPresented: replacingBarcode, presenting: state.replacementBarcode) { _ in
                Button("replace_code") { model.resolveBarcode(replace: true) }
                Button("keep_barcode", role: .cancel) { model.resolveBarcode(replace: false) }
            } message: { code in
                Text(verbatim: code)
            }
        }
    }

    private var units: some View {
        Section("product_unit") {
            HStack {
                TextField("product_unit", text: draft.unit)
                    .textInputAutocapitalization(.characters)
                    .autocorrectionDisabled()
                    .focused($editing, equals: .unit)
                Menu {
                    ForEach(ProductUnits.codes, id: \.self) { unit in
                        Button {
                            draft.unit.wrappedValue = unit
                        } label: {
                            Text(verbatim: unit)
                        }
                    }
                } label: {
                    Label("product_unit", systemImage: "chevron.up.chevron.down")
                }
                .frame(maxWidth: .infinity)
                .labelStyle(.iconOnly)
                .buttonStyle(.bordered)
            }
            if let fixed = draft.wrappedValue.fixedScale {
                LabeledContent("product_scale") { Text(LocalizedStringKey(precisionKeys[fixed])) }
            } else {
                Picker("product_scale", selection: draft.precision) {
                    ForEach(precisionKeys.indices, id: \.self) { index in
                        Text(LocalizedStringKey(precisionKeys[index])).tag(index)
                    }
                }
            }
        }
    }

    private var classification: some View {
        Section {
            Picker("supply_label", selection: draft.supply) {
                ForEach(ProductSupply.allCases, id: \.self) { supply in
                    Text(LocalizedStringKey(supply.label)).tag(supply)
                }
            }
            LabeledContent("product_hsn") {
                TextField("product_hsn", text: draft.hsn)
                    .keyboardType(.numberPad)
                    .multilineTextAlignment(.trailing)
                    .focused($editing, equals: .hsn)
            }
            if draft.wrappedValue.supply == .taxable {
                LabeledContent("product_tax_rate_percent") {
                    TextField("product_tax_rate_percent", text: draft.rate)
                        .keyboardType(.decimalPad)
                        .multilineTextAlignment(.trailing)
                        .focused($editing, equals: .rate)
                }
            }
        }
    }
}
