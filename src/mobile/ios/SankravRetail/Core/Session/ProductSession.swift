import Foundation

private struct ProductShop: Decodable {
    let shopId: UUID
    let salesGstMode: ProductTaxMode
}

private struct BarcodeResponse: Decodable {
    let barcode: String
}

extension MerchantSession {
    func loadProducts(for account: Account, query: DirectoryQuery, filter: ProductFilter) async throws -> DirectoryPage<
        ProductDTO
    > {
        let items = query.items + [URLQueryItem(name: "status", value: filter.rawValue.lowercased())]
        let result = try await read("items", for: account, query: items).decode(DirectoryPage<ProductDTO>.self)
        return try result.validated(for: query)
    }

    func productMode(for account: Account) async throws -> ProductTaxMode {
        guard let id = account.activeShopID else { throw MerchantFailure.invalidInput }
        let shop = try await read("shops/\(id.uuidString.lowercased())", for: account).decode(ProductShop.self)
        guard shop.shopId == id else { throw MerchantFailure.invalidResponse }
        return shop.salesGstMode
    }

    func generateBarcode(for account: Account) async throws -> String {
        let result = try await post("items/barcodes/generate", [String: String](), for: account)
            .decode(BarcodeResponse.self)
        guard let code = result.barcode.nonempty, code.utf16.count <= 128 else { throw MerchantFailure.invalidResponse }
        return code
    }

    private func productKey(_ account: Account) throws -> VaultKey {
        try check(account)
        guard let shop = account.shop, shop.role == "Owner" || shop.role == "Manager" else {
            throw MerchantFailure.invalidInput
        }
        return .product(account.userID, shop.shopId)
    }

    func restoreProducts(for account: Account) throws -> ProductsState {
        guard account.shop?.role == "Owner" || account.shop?.role == "Manager" else { return ProductsState() }
        let key = try productKey(account)
        do {
            let edit = try vault.load(ProductEdit.self, from: key)
            var state = ProductsState(edit: edit)
            if let edit, state.pending { state.query.search = edit.draft.barcode.trimmed }
            return state
        } catch MerchantFailure.storage {
            return ProductsState(errorKey: "storage_unavailable")
        }
    }

    func storeProduct(_ edit: ProductEdit?, for account: Account, replacing transaction: UUID? = nil) throws {
        try Task.checkCancellation()
        let key = try productKey(account)
        guard try vault.load(ProductEdit.self, from: key)?.transaction == transaction else {
            throw MerchantFailure.storage
        }
        if let edit {
            try vault.save(edit, for: key)
        } else {
            try vault.replace(nil, for: key)
        }
    }

    func createProduct(_ draft: ProductDraft, mode: ProductTaxMode, for account: Account) async throws -> ProductDTO {
        let body = try draft.request(mode)
        let transaction = UUID()
        let edit = ProductEdit(draft: draft, transaction: transaction)
        var submitted = false
        do {
            let response = try await post(
                "items",
                body,
                for: account,
                beforeSend: {
                    try storeProduct(edit, for: account)
                    submitted = true
                },
                onUnauthorized: {
                    try? storeProduct(ProductEdit(draft: draft), for: account, replacing: transaction)
                }
            )
            let product = try response.decode(ProductDTO.self)
            guard product.id.nonempty != nil, product.barcode == body.barcode else {
                throw MerchantFailure.invalidResponse
            }
            try storeProduct(nil, for: account, replacing: transaction)
            return product
        } catch let failure as MerchantFailure {
            if submitted, case .rejected(let status, _, _, _) = failure, [400, 403, 409, 422, 429].contains(status) {
                try storeProduct(ProductEdit(draft: draft), for: account, replacing: transaction)
            }
            throw failure
        }
    }
}
