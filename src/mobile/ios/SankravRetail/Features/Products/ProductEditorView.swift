import SwiftUI

struct ProductEditorView: View {
    @Environment(RetailModel.self) private var model
    @Environment(\.brand) private var brand
    @Environment(\.locale) private var locale
    @Environment(\.dynamicTypeSize) private var textSize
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
        @Bindable var bindable = model
        return $bindable.productDraft
    }

    var body: some View {
        NavigationStack {
            VStack(spacing: Measure.none) {
                header
                if state.loading {
                    ProgressView().frame(maxWidth: .infinity, maxHeight: .infinity)
                } else if state.mode == nil {
                    VStack(spacing: Measure.regular) {
                        if let error = state.errorKey { Notice(key: error, tone: .error) }
                        Button("retry", action: model.loadProductMode)
                            .buttonStyle(.bordered)
                            .disabled(state.cooling)
                    }
                    .padding(Measure.regular)
                    .frame(maxWidth: .infinity, maxHeight: .infinity)
                } else {
                    editor
                    saveButton
                }
            }
            .background(brand.bg)
            .toolbar {
                ToolbarItemGroup(placement: .keyboard) {
                    Spacer()
                    Button("done") { editing = nil }
                }
            }
        }
        .interactiveDismissDisabled(state.saving || draft.wrappedValue != ProductDraft())
    }

    private var header: some View {
        HStack(spacing: Measure.small) {
            Button(action: model.closeProduct) {
                Image(systemName: "chevron.backward")
                    .font(TypeScale.headline)
                    .foregroundStyle(brand.ink)
                    .frame(minWidth: Measure.touch, minHeight: Measure.touch)
                    .contentShape(Rectangle())
            }
            .accessibilityLabel(Text("cancel"))
            .accessibilityIdentifier("product-cancel")
            .disabled(state.saving)
            if textSize.isAccessibilitySize {
                Text("product_add_new_product").font(.headline).accessibilityAddTraits(.isHeader)
            } else {
                Heading("product_add_new_product")
            }
            Spacer(minLength: Measure.none)
        }
        .modifier(TopBarSurface())
    }

    private var editor: some View {
        GeometryReader { viewport in
            let wide = viewport.size.width >= Measure.expandedWidth && !textSize.isAccessibilitySize
            let layout =
                wide
                ? AnyLayout(HStackLayout(alignment: .top, spacing: Measure.hingeGap))
                : AnyLayout(VStackLayout(alignment: .leading, spacing: Measure.regular))
            ScrollView {
                layout {
                    identity.frame(maxWidth: .infinity)
                    VStack(spacing: Measure.regular) {
                        units
                        if state.mode != .noGST { classification }
                    }
                    .frame(maxWidth: .infinity)
                }
                .padding(Measure.regular)
            }
            .scrollDismissesKeyboard(.interactively)
            .disabled(state.saving)
        }
    }

    private var saveButton: some View {
        VStack(spacing: Measure.small) {
            if let key = state.errorKey { Notice(key: key, tone: .error) }
            Button(action: model.saveProduct) {
                HStack {
                    if state.saving { ProgressView().tint(brand.primaryFg) }
                    Text("product_save_product").font(.headline)
                }
                .frame(maxWidth: .infinity)
                .foregroundStyle(brand.primaryFg)
            }
            .buttonStyle(.borderedProminent)
            .controlSize(.large)
            .disabled(state.saving || state.mode == nil || state.cooling)
            .accessibilityIdentifier("product-save")
        }
        .modifier(BottomFooterBarSurface())
    }

    private var identity: some View {
        GroupedSection {
            entry("product_name", field: .name) {
                TextField(text: draft.name, axis: .vertical) { EmptyView() }
                    .lineLimit(1...4)
                    .submitLabel(.next)
                    .onSubmit { editing = .barcode }
                    .accessibilityIdentifier("product-name")
            }
            VStack(spacing: Measure.small) {
                entry("product_barcode", field: .barcode) {
                    TextField(text: draft.barcode) { EmptyView() }
                        .font(.body.monospacedDigit())
                        .textInputAutocapitalization(.never)
                        .autocorrectionDisabled()
                        .accessibilityIdentifier("product-barcode")
                }
                barcodeActions
            }
            .alert("replace_barcode", isPresented: replacingBarcode, presenting: state.replacementBarcode) { _ in
                Button("replace_code") { model.resolveBarcode(replace: true) }
                Button("keep_barcode", role: .cancel) { model.resolveBarcode(replace: false) }
            } message: { code in
                let current = locale.catalogValue("current_barcode")
                let replacement = locale.catalogValue("new_barcode")
                let lines = [current, draft.wrappedValue.barcode, "", replacement, code]
                Text(verbatim: lines.joined(separator: "\n"))
            }
            entry("product_description", field: .description) {
                TextField(text: draft.description, axis: .vertical) { EmptyView() }
            }
            Toggle("common_active", isOn: draft.active)
                .font(TypeScale.subheadline)
                .tint(brand.primary)
                .frame(minHeight: Measure.touch)
        }
    }

    private func entry<Content: View>(
        _ key: LocalizedStringKey,
        field: Field,
        @ViewBuilder content: () -> Content
    ) -> some View {
        VStack(alignment: .leading, spacing: Measure.compact) {
            Text(key)
                .font(TypeScale.subheadline)
                .foregroundStyle(brand.ink2)
                .fixedSize(horizontal: false, vertical: true)
                .accessibilityHidden(true)
            content()
                .accessibilityLabel(Text(key))
                .focused($editing, equals: field)
                .fixedSize(horizontal: false, vertical: true)
                .frame(minHeight: Measure.touch)
                .modifier(FormFieldStyle(focused: editing == field))
        }
    }

    private var barcodeActions: some View {
        let layout =
            textSize.isAccessibilitySize
            ? AnyLayout(VStackLayout(spacing: Measure.small))
            : AnyLayout(HStackLayout(spacing: Measure.medium))
        return layout {
            ProductScanButton(manual: { editing = .barcode }, accept: model.scanProductBarcode)
                .accessibilityIdentifier("product-scan")
            Button("product_generate_short", systemImage: "barcode") {
                editing = nil
                model.generateProductBarcode()
            }
            .accessibilityLabel(Text("product_generate_barcode"))
            .accessibilityIdentifier("product-generate")
        }
        .frame(maxWidth: .infinity)
        .buttonStyle(.bordered)
        .controlSize(.large)
        .font(.subheadline.weight(.semibold))
        .foregroundStyle(brand.primaryInk)
        .disabled(state.cooling)
    }

    private var units: some View {
        GroupedSection {
            VStack(alignment: .leading, spacing: Measure.compact) {
                Text("product_unit").font(TypeScale.subheadline).foregroundStyle(brand.ink2)
                HStack {
                    TextField(text: draft.unit) { EmptyView() }
                        .accessibilityLabel(Text("product_unit"))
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
                            .labelStyle(.iconOnly)
                            .frame(minWidth: Measure.touch, minHeight: Measure.touch)
                    }
                }
                .modifier(FormFieldStyle(focused: editing == .unit))
            }
            setting("product_scale") {
                if let fixed = draft.wrappedValue.fixedScale {
                    Text(LocalizedStringKey(precisionKeys[fixed]))
                        .foregroundStyle(brand.ink2)
                } else {
                    Picker("product_scale", selection: draft.precision) {
                        ForEach(precisionKeys.indices, id: \.self) { index in
                            Text(LocalizedStringKey(precisionKeys[index])).tag(index)
                        }
                    }
                    .labelsHidden()
                    .pickerStyle(.menu)
                }
            }
            .font(.subheadline)
        }
    }

    private func setting<Content: View>(_ key: LocalizedStringKey, @ViewBuilder value: () -> Content) -> some View {
        let layout =
            textSize.isAccessibilitySize
            ? AnyLayout(VStackLayout(alignment: .leading, spacing: Measure.micro))
            : AnyLayout(HStackLayout(spacing: Measure.small))
        return layout {
            Text(key).fixedSize(horizontal: false, vertical: true)
            if !textSize.isAccessibilitySize { Spacer(minLength: Measure.none) }
            value()
        }
    }

    private var classification: some View {
        GroupedSection {
            setting("supply_label") {
                Picker("supply_label", selection: draft.supply) {
                    ForEach(ProductSupply.allCases, id: \.self) { supply in
                        Text(LocalizedStringKey(supply.label)).tag(supply)
                    }
                }
                .labelsHidden()
                .pickerStyle(.menu)
            }
            entry("product_hsn", field: .hsn) {
                TextField(text: draft.hsn) { EmptyView() }.keyboardType(.numberPad)
            }
            if draft.wrappedValue.supply == .taxable {
                entry("product_tax_rate_percent", field: .rate) {
                    TextField(text: draft.rate) { EmptyView() }.keyboardType(.decimalPad)
                }
            }
        }
    }
}
