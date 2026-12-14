import Foundation

enum PartyKind: String, Codable { case customer, supplier }

enum PartyOperation { case customerLookup, supplierLookup, customerSave, supplierSave }

struct PartyEdit: Codable, Equatable {
    let session: UUID
    var customer: CustomerDraft?
    var supplier: SupplierDraft?
    var pending = false

    var kind: PartyKind { customer == nil ? .supplier : .customer }

    func restore(for account: Account) -> PartiesState {
        var result = PartiesState()
        if var customer, ["Owner", "Manager"].contains(account.shop?.role ?? "") {
            if session != account.sessionID && customer.lookupId != nil { customer.lookupExpired = true }
            result.customerDraft = customer
            result.addingCustomer = !pending
            if pending { result.customerSearch = customer.phoneNumber.trimmed }
        } else if var supplier, account.shop?.role == "Owner" {
            if session != account.sessionID && supplier.lookupId != nil { supplier.lookupExpired = true }
            result.supplierDraft = supplier
            result.addingSupplier = !pending
            if pending { result.supplierSearch = supplier.name.trimmed }
        } else {
            return result
        }
        if pending { result.pending = kind }
        return result
    }
}

extension PartiesState {
    func edit(session: UUID) -> PartyEdit? {
        if addingCustomer { return PartyEdit(session: session, customer: customerDraft) }
        if addingSupplier { return PartyEdit(session: session, supplier: supplierDraft) }
        return nil
    }

    func canResolve(_ kind: PartyKind) -> Bool {
        guard pending == kind, !writing, errorKey == nil else { return false }
        switch kind {
        case .customer:
            return customersLoaded && !customersLoading && customerSearch == customerDraft.phoneNumber.trimmed
        case .supplier: return suppliersLoaded && !suppliersLoading && supplierSearch == supplierDraft.name.trimmed
        }
    }
}

private struct ShopEdit: Codable {
    let session: UUID
    var form: ShopDraft
}

extension MerchantSession {
    func saveShopEdit(_ form: ShopDraft, for account: Account) throws {
        try check(account)
        guard account.activeShopID == nil, !Task.isCancelled else { return }
        try vault.save(ShopEdit(session: account.sessionID, form: form), for: .draft(account.userID))
    }

    func restoreShopEdit(for account: Account) throws -> ShopDraft {
        try check(account)
        guard var edit = try vault.load(ShopEdit.self, from: .draft(account.userID)) else { return ShopDraft() }
        if edit.session != account.sessionID, edit.form.lookup != nil {
            edit.form.step = .registration
            edit.form.lookup = nil
        }
        return edit.form
    }

    private func editKey(_ account: Account) throws -> VaultKey {
        try check(account)
        guard let shop = account.activeShopID else { throw MerchantFailure.invalidInput }
        return .party(account.userID, shop)
    }

    func restoreEdits(for account: Account) throws -> PartiesState {
        let saved = try vault.load(PartyEdit.self, from: editKey(account))
        return saved?.restore(for: account) ?? PartiesState()
    }

    func saveEdit(_ edit: PartyEdit?, for account: Account) throws {
        let key = try editKey(account)
        guard !Task.isCancelled else { throw CancellationError() }
        guard try vault.load(PartyEdit.self, from: key)?.pending != true else { throw MerchantFailure.partyUncertain }
        if let edit {
            try vault.save(edit, for: key)
        } else {
            try vault.replace(nil, for: key)
        }
    }

    func resolveEdit(for account: Account, resume: Bool) throws -> PartiesState {
        let key = try editKey(account)
        guard var saved = try vault.load(PartyEdit.self, from: key), saved.pending else {
            throw MerchantFailure.storage
        }
        if resume {
            saved.pending = false
            try vault.save(saved, for: key)
            return saved.restore(for: account)
        }
        try vault.replace(nil, for: key)
        return PartiesState()
    }

    func addCustomer(_ draft: CustomerDraft, for account: Account) async throws -> CustomerDTO {
        let owner = account.shop?.role == "Owner"
        let payload = PartyLogic.buildCustomerPayload(
            draft,
            isOwner: owner,
            canManageCredit: owner || account.shop?.role == "Manager"
        )
        let edit = PartyEdit(session: account.sessionID, customer: draft, pending: true)
        return try await createParty(edit, payload: payload, route: "customers", for: account)
    }

    func addSupplier(_ draft: SupplierDraft, for account: Account) async throws -> SupplierDTO {
        let edit = PartyEdit(session: account.sessionID, supplier: draft, pending: true)
        return try await createParty(
            edit,
            payload: PartyLogic.buildSupplierPayload(draft),
            route: "suppliers",
            for: account
        )
    }

    private func createParty<T: Decodable & Identifiable>(
        _ edit: PartyEdit,
        payload: some Encodable & Sendable,
        route: String,
        for account: Account
    ) async throws -> T where T.ID == String {
        try saveEdit(edit, for: account)
        do {
            let created = try await post(route, payload, for: account).decode(T.self)
            guard !created.id.trimmed.isEmpty else { throw MerchantFailure.invalidResponse }
            _ = try resolveEdit(for: account, resume: false)
            return created
        } catch let failure as MerchantFailure {
            switch failure {
            case .expired, .superseded: throw failure
            case .rejected(let status, _, _, _) where [400, 403, 409, 422, 429].contains(status):
                _ = try resolveEdit(for: account, resume: true)
                throw failure
            default: throw MerchantFailure.partyUncertain
            }
        }
    }
}
