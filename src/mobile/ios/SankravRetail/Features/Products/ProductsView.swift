import SwiftUI

struct ProductsView: View {
    @Environment(RetailModel.self) private var model
    @Environment(\.brand) private var brand
    @Environment(\.dynamicTypeSize) private var textSize
    @FocusState private var searchFocused: Bool
    let wideBody: Bool
    let back: (() -> Void)?
    private var state: ProductsState { model.products }

    var body: some View {
        NavigationStack {
            Group {
                if state.pending {
                    catalogue
                } else {
                    searchableCatalogue.searchable(
                        text: search,
                        prompt: wideBody || textSize.isAccessibilitySize
                            ? Text("common_search") : Text("product_name_or_barcode")
                    )
                    .searchFocused($searchFocused)
                }
            }
            .navigationTitle(Text("nav_products"))
            .navigationBarTitleDisplayMode(.inline)
            .toolbar {
                if let count = state.page?.totalCount, !state.pending {
                    ToolbarItem(placement: .principal) {
                        HStack(spacing: Measure.compact) {
                            Text("nav_products").font(.headline)
                            Text(count, format: .number).foregroundStyle(.secondary).monospacedDigit()
                        }
                        .accessibilityElement(children: .combine)
                        .accessibilityAddTraits(.isHeader)
                    }
                }
                if let back {
                    ToolbarItem(placement: .topBarLeading) {
                        Button(action: back) { Label("nav_more", systemImage: "chevron.backward") }
                    }
                }
            }
        }
        .onAppear { model.showProducts() }
    }

    private var searchableCatalogue: some View {
        catalogue.safeAreaInset(edge: .bottom, spacing: Measure.none) {
            HStack {
                if #available(iOS 26, *) {
                    scanButton.buttonStyle(.glass)
                    Spacer()
                    addButton.buttonStyle(.glassProminent)
                } else {
                    scanButton.buttonStyle(.bordered)
                    Spacer()
                    addButton.buttonStyle(.borderedProminent)
                }
            }
            .controlSize(textSize.isAccessibilitySize ? .regular : .large)
            .padding(.horizontal, Measure.regular)
            .padding(.vertical, Measure.small)
            .background(.bar)
        }
    }

    private var scanButton: some View {
        ProductScanButton(manual: { searchFocused = true }) { model.browseProducts(page: 1, search: $0, filter: .all) }
            .accessibilityIdentifier("catalogue-scan")
            .fixedSize(horizontal: true, vertical: false)
            .foregroundStyle(brand.primaryInk)
            .disabled(state.cooling)
    }

    private var addButton: some View {
        Button(action: model.addProduct) {
            ViewThatFits(in: .horizontal) {
                Label("product_add_new_product", systemImage: "plus").fixedSize()
                Label("product_add_new_product", systemImage: "plus").labelStyle(.iconOnly)
            }
        }
        .foregroundStyle(brand.primaryFg)
        .accessibilityIdentifier("add-product")
        .disabled(state.cooling)
    }

    private var search: Binding<String> {
        Binding(
            get: { state.query.search },
            set: { value in
                if value != state.query.search { model.browseProducts(page: 1, search: value, debounce: true) }
            }
        )
    }

    private var catalogue: some View {
        List {
            if state.pending {
                Section {
                    Notice(key: "party_save_unknown", tone: .attention)
                    if let draft = state.edit?.draft {
                        VStack(alignment: .leading, spacing: Measure.micro) {
                            Text("recovery_draft").font(.subheadline).foregroundStyle(brand.muted)
                            Text(verbatim: draft.name).font(.headline)
                            Text(verbatim: draft.barcode).font(.body.monospacedDigit()).foregroundStyle(brand.ink2)
                        }
                    }
                }
            } else {
                filters
            }
            if let saved = state.saved {
                Section {
                    Label("product_saved", systemImage: "checkmark.circle.fill")
                    Text(verbatim: saved)
                }
            }
            if let error = state.errorKey {
                Section {
                    Text(LocalizedStringKey(error))
                    Button("retry") { model.browseProducts(page: state.query.page) }
                        .disabled(state.cooling)
                }
            }
            if let page = state.page { results(page) }
        }
        .listStyle(.insetGrouped)
        .scrollDismissesKeyboard(.interactively)
        .refreshable { await model.refreshProductPage() }
        .overlay { if state.loading && state.page == nil { ProgressView() } }
    }

    private var filters: some View {
        Section {
            Menu {
                Picker(
                    "product_filters",
                    selection: Binding(
                        get: { state.filter },
                        set: { model.browseProducts(page: 1, filter: $0) }
                    )
                ) {
                    ForEach(ProductFilter.allCases, id: \.self) { option in
                        Text(LocalizedStringKey(option.label)).tag(option)
                    }
                }
            } label: {
                HStack(spacing: Measure.small) {
                    Image(systemName: "line.3.horizontal.decrease").accessibilityHidden(true)
                    if !textSize.isAccessibilitySize {
                        Text("product_filters").foregroundStyle(brand.ink)
                        Spacer(minLength: Measure.small)
                    }
                    Text(LocalizedStringKey(state.filter.label))
                        .fixedSize(horizontal: false, vertical: true)
                    Image(systemName: "chevron.up.chevron.down").font(.caption).accessibilityHidden(true)
                }
                .foregroundStyle(brand.primaryInk)
                .frame(maxWidth: .infinity, minHeight: Measure.touch, alignment: .leading)
                .contentShape(Rectangle())
            }
            .accessibilityLabel(Text("product_filters"))
            .accessibilityValue(Text(LocalizedStringKey(state.filter.label)))
            .accessibilityIdentifier("product-filter")
            .disabled(state.cooling)
        }
    }

    @ViewBuilder private func results(_ page: DirectoryPage<ProductDTO>) -> some View {
        if page.totalCount == 0 {
            let empty = state.query.search.trimmed.isEmpty && state.filter == .all
            if state.pending {
                Text("product_empty").foregroundStyle(brand.muted)
            } else {
                ContentUnavailableView(
                    LocalizedStringKey(empty ? "product_no_items_found" : "product_empty"),
                    systemImage: "shippingbox"
                )
            }
        } else {
            Section {
                ForEach(page.items) { product in
                    ProductRow(product: product)
                }
            } header: {
                if state.pending { Text("recovery_matches") }
            }
        }
        if page.pageNumber > 1 || page.hasNext {
            HStack {
                Button("product_prev") { model.browseProducts(page: page.pageNumber - 1) }
                    .disabled(page.pageNumber <= 1)
                Spacer()
                Button("product_next") { model.browseProducts(page: page.pageNumber + 1) }
                    .disabled(!page.hasNext)
            }
            .buttonStyle(.borderless)
            .disabled(state.loading || state.saving || state.cooling)
        }
        if state.pending {
            Section {
                RecoveryActions(matches: !page.items.isEmpty, hasNext: page.hasNext) { found in
                    model.resolveProduct(found: found)
                }
                .listRowInsets(EdgeInsets())
                .listRowBackground(FormSurface.transparent)
            }
            .disabled(state.loading || state.saving || state.cooling || state.errorKey != nil)
        }
    }
}

private struct ProductRow: View {
    @Environment(\.brand) private var brand
    @Environment(\.dynamicTypeSize) private var textSize
    let product: ProductDTO

    private var statusColor: Color {
        guard product.isActive else { return brand.muted }
        switch product.stockStatus {
        case "critical": return brand.dangerFg
        case "runningLow": return brand.warnFg
        default: return brand.successFg
        }
    }

    var body: some View {
        VStack(alignment: .leading, spacing: Measure.compact) {
            ViewThatFits(in: .horizontal) {
                HStack(alignment: .firstTextBaseline) {
                    title.fixedSize()
                    Spacer(minLength: Measure.small)
                    price.fixedSize()
                }
                VStack(alignment: .leading, spacing: Measure.micro) {
                    title
                    price
                }
            }
            if textSize.isAccessibilitySize { stock }
            Text(verbatim: product.barcode)
                .font(.footnote.monospacedDigit())
                .foregroundStyle(brand.ink2)
                .allowsTightening(true)
                .fixedSize(horizontal: false, vertical: true)
            if !textSize.isAccessibilitySize { stock }
            if let code = product.hsnCode?.nonempty {
                LabeledContent("product_hsn", value: code)
                    .font(.footnote)
                    .foregroundStyle(brand.ink2)
            }
            if let details = product.description?.nonempty {
                Text(verbatim: details).font(.footnote).foregroundStyle(brand.ink2)
            }
        }
        .padding(.vertical, Measure.micro)
        .accessibilityElement(children: .combine)
    }

    private var title: some View {
        Text(verbatim: product.name).font(.headline).fixedSize(horizontal: false, vertical: true)
    }

    @ViewBuilder private var price: some View {
        if let price = product.unitPrice {
            Text(price, format: .currency(code: "INR")).font(.headline).monospacedDigit()
        }
    }

    private var stock: some View {
        let quantity = Text(verbatim: product.currentStock.formatted(.number) + " " + product.uom)
            .monospacedDigit()
        let status = Text(LocalizedStringKey(product.stockKey)).foregroundStyle(statusColor)
        return ViewThatFits(in: .horizontal) {
            HStack {
                quantity.fixedSize()
                Spacer(minLength: Measure.small)
                status.fixedSize()
            }
            VStack(alignment: .leading, spacing: Measure.micro) {
                quantity
                status
            }
        }
        .font(.subheadline)
    }
}
