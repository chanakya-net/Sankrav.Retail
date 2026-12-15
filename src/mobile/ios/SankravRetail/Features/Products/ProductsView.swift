import SwiftUI

struct ProductsView: View {
    @Environment(RetailModel.self) private var model
    @Environment(\.brand) private var brand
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
                        prompt: wideBody ? Text("common_search") : Text("product_name_or_barcode")
                    )
                }
            }
            .navigationTitle(Text("nav_products"))
            .navigationBarTitleDisplayMode(.inline)
            .toolbar {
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
            .controlSize(.large)
            .padding(.horizontal, Measure.regular)
            .padding(.vertical, Measure.small)
            .background(.bar)
        }
    }

    private var scanButton: some View {
        ProductScanButton { model.browseProducts(page: 1, search: $0, filter: .all) }
            .accessibilityIdentifier("catalogue-scan")
            .labelStyle(.iconOnly)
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
                    Label("party_save_unknown", systemImage: "exclamationmark.triangle")
                    if let draft = state.edit?.draft { Text(verbatim: draft.name + " · " + draft.barcode) }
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
            Picker(
                selection: Binding(
                    get: { state.filter },
                    set: { model.browseProducts(page: 1, filter: $0) }
                )
            ) {
                ForEach(ProductFilter.allCases, id: \.self) { option in
                    Text(LocalizedStringKey(option.label)).tag(option)
                }
            } label: {
                HStack {
                    Text("nav_products")
                    if let count = state.page?.totalCount {
                        Text(count, format: .number).foregroundStyle(.secondary)
                    }
                }
            }
            .pickerStyle(.menu)
            .disabled(state.cooling)
        }
    }

    @ViewBuilder private func results(_ page: DirectoryPage<ProductDTO>) -> some View {
        if page.totalCount == 0 {
            let empty = state.query.search.trimmed.isEmpty && state.filter == .all
            ContentUnavailableView(
                LocalizedStringKey(empty ? "product_no_items_found" : "product_empty"),
                systemImage: "shippingbox"
            )
        } else {
            Section {
                ForEach(page.items) { product in
                    ProductRow(product: product, wideBody: wideBody)
                }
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
                if !page.items.isEmpty { Button("party_found") { model.resolveProduct(found: true) } }
                if !page.hasNext { Button("party_review_retry") { model.resolveProduct(found: false) } }
            }
            .disabled(state.loading || state.saving || state.errorKey != nil)
        }
    }
}

private struct ProductRow: View {
    @Environment(\.brand) private var brand
    let product: ProductDTO
    let wideBody: Bool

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
                    title.fixedSize(horizontal: true, vertical: false)
                    Spacer()
                    if wideBody { stock.fixedSize() }
                    price.fixedSize()
                }
                VStack(alignment: .leading) {
                    title
                    if wideBody { stock }
                    price
                }
            }
            if !wideBody { stock }
            if let code = product.hsnCode?.nonempty { LabeledContent("product_hsn", value: code).font(.footnote) }
            if let details = product.description?.nonempty {
                Text(verbatim: details).font(.footnote).foregroundStyle(.secondary)
            }
        }
        .padding(.vertical, Measure.micro)
        .accessibilityElement(children: .combine)
    }

    private var title: some View {
        VStack(alignment: .leading, spacing: Measure.micro) {
            Text(verbatim: product.name).font(.headline)
            Text(verbatim: product.barcode).font(.subheadline).foregroundStyle(.secondary)
        }
    }

    @ViewBuilder private var price: some View {
        if let price = product.unitPrice {
            Text(price, format: .currency(code: "INR")).font(.headline).monospacedDigit()
        }
    }

    private var stock: some View {
        HStack(spacing: Measure.regular) {
            Text(verbatim: product.currentStock.formatted(.number) + " " + product.uom)
            Text(LocalizedStringKey(product.stockKey)).foregroundStyle(statusColor)
        }
        .font(.subheadline)
    }
}
