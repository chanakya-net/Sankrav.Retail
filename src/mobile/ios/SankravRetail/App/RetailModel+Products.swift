import Foundation

extension RetailModel {
    private var productAccount: Account? {
        guard let shop = dashboardShop, shop.role == "Owner" || shop.role == "Manager" else { return nil }
        return account
    }

    func refreshProductPage() async {
        guard !products.adding, !products.saving, !products.cooling else { return }
        if !products.loading { browseProducts(page: products.query.page) }
        await productTask?.value
    }

    func showProducts() {
        guard !products.loading, !products.saving, !products.cooling, products.errorKey == nil else { return }
        if products.adding {
            if products.mode == nil { loadProductMode() }
        } else if products.page == nil {
            browseProducts(page: products.query.page)
        }
    }

    func browseProducts(page: Int, search: String? = nil, filter: ProductFilter? = nil, debounce: Bool = false) {
        guard page > 0, !products.adding, !products.saving, !products.cooling, productAccount != nil else { return }
        if products.pending && (search != nil || filter != nil) { return }
        let query = DirectoryQuery(page: page, search: search ?? products.query.search)
        let selected = filter ?? products.filter
        let unchanged =
            query.page == products.query.page && query.search == products.query.search && selected == products.filter
        if unchanged && products.loading { return }
        if products.page != nil { products.saved = nil }
        if !unchanged { products.page = nil }
        products.filter = selected
        products.query = query
        performProductWork { session, account, state in
            if debounce { try await Task.sleep(for: .milliseconds(280)) }
            var next = state
            next.page = try await session.loadProducts(for: account, query: query, filter: selected)
            return next
        }
    }

    func addProduct() {
        guard products.edit == nil, !products.cooling, productAccount != nil else { return }
        products = ProductsState(edit: ProductEdit(draft: ProductDraft()))
        loadProductMode()
    }

    func loadProductMode() {
        guard products.adding, !products.cooling else { return }
        performProductWork { session, account, state in
            var next = state
            next.mode = try await session.productMode(for: account)
            return next
        }
    }

    var productDraft: ProductDraft {
        get { products.edit?.draft ?? ProductDraft() }
        set { updateProduct(newValue) }
    }

    func updateProduct(_ draft: ProductDraft) {
        guard let account = productAccount, products.adding, !products.loading, !products.saving,
            products.replacementBarcode == nil
        else { return }
        let edit = ProductEdit(draft: draft)
        products.edit = edit
        if !products.cooling && products.mode != nil { products.errorKey = nil }
        productDraftTask?.cancel()
        productDraftTask = Task { [weak self, session = sessionService] in
            do {
                try await session.storeProduct(edit, for: account)
            } catch {
                guard let self, !Task.isCancelled, matchesActiveScope(account) else { return }
                products.errorKey = "storage_unavailable"
            }
        }
    }

    func scanProductBarcode(_ code: String) {
        guard products.adding, !products.saving, !products.loading, products.replacementBarcode == nil else { return }
        products.offerBarcode(code)
        if let draft = products.edit?.draft, products.replacementBarcode == nil { updateProduct(draft) }
    }

    func resolveBarcode(replace: Bool) {
        guard let code = products.replacementBarcode, var draft = products.edit?.draft else { return }
        products.replacementBarcode = nil
        if replace {
            draft.barcode = code
            updateProduct(draft)
        }
    }

    func generateProductBarcode() {
        guard products.adding, products.mode != nil, !products.loading, !products.cooling,
            !products.saving, products.replacementBarcode == nil
        else { return }
        performProductWork(writing: true) { session, account, state in
            try await session.storeProduct(state.edit, for: account)
            let barcode = try await session.generateBarcode(for: account)
            var next = state
            next.offerBarcode(barcode)
            if next.replacementBarcode == nil {
                try await session.storeProduct(next.edit, for: account)
            }
            return next
        }
    }

    func saveProduct() {
        guard products.adding, products.replacementBarcode == nil, let draft = products.edit?.draft,
            let mode = products.mode,
            !products.loading, !products.cooling, !products.saving
        else { return }
        if let key = draft.validation(mode) {
            products.errorKey = key
            return
        }
        performProductWork(writing: true) { session, account, _ in
            do {
                let created = try await session.createProduct(draft, mode: mode, for: account)
                return ProductsState(saved: created.name)
            } catch {
                if var restored = try? await session.restoreProducts(for: account), restored.pending {
                    if let until = (error as? MerchantFailure)?.retryAt, until > .now {
                        restored.retryAt = until
                    }
                    return restored
                }
                throw error
            }
        }
    }

    func closeProduct() {
        guard products.adding else { return }
        performProductWork(writing: true) { session, account, _ in
            try await session.storeProduct(nil, for: account)
            return ProductsState()
        }
    }

    func resolveProduct(found: Bool) {
        guard let edit = products.edit, let transaction = edit.transaction, let page = products.page,
            products.errorKey == nil, !products.cooling, !products.loading, found ? !page.items.isEmpty : !page.hasNext
        else { return }
        performProductWork(writing: true) { session, account, _ in
            let next = found ? nil : ProductEdit(draft: edit.draft)
            try await session.storeProduct(next, for: account, replacing: transaction)
            return ProductsState(edit: next)
        }
    }

    private func performProductWork(
        writing: Bool = false,
        _ operation: @escaping @MainActor (MerchantSession, Account, ProductsState) async throws -> ProductsState
    ) {
        guard let account = productAccount, !products.saving else { return }
        productTask?.cancel()
        productDraftTask?.cancel()
        products.errorKey = nil
        products.saving = writing
        products.loading = !writing
        productTask = Task { [weak self, session = sessionService, products] in
            do {
                try Task.checkCancellation()
                var result = try await operation(session, account, products)
                guard let self, !Task.isCancelled, matchesActiveScope(account) else { return }
                result.loading = false
                result.saving = false
                // Retain a live cooldown across local cancellation and respect a recovered save's deadline.
                let deadline = result.retryAt ?? self.products.retryAt
                self.products = result
                if let deadline {
                    self.products.errorKey = "throttled"
                    startProductCooldown(until: deadline)
                }
                if writing { showProducts() }
            } catch {
                guard let self, !Task.isCancelled, matchesActiveScope(account) else { return }
                handleProductError(error as? MerchantFailure ?? .invalidResponse)
            }
        }
    }

    private func handleProductError(_ failure: MerchantFailure) {
        if failure == .expired || failure == .superseded || failure == .secondFactor {
            expireSessionFromWorkspace(failure)
            return
        }
        products.loading = false
        products.saving = false
        products.errorKey = failure.message
        guard let until = failure.retryAt, until > .now else { return }
        startProductCooldown(until: until)
    }

    private func startProductCooldown(until: Date) {
        products.retryAt = until
        productCooldown?.cancel()
        productCooldown = Task { [weak self] in
            try? await Task.sleep(for: .seconds(max(0, until.timeIntervalSinceNow)))
            if !Task.isCancelled { self?.products.retryAt = nil }
        }
    }
}
