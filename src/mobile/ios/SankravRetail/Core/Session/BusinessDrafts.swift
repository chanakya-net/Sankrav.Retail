import Foundation

enum PartyKind: String, Codable { case customer, supplier }

enum PartyOperation { case customerLookup, supplierLookup, customerSave, supplierSave }

struct PartyEdit: Codable, Equatable {
    let session: UUID
    var customer: CustomerDraft?
    var supplier: SupplierDraft?
    var pending = false
    // A manager can work on a customer while an earlier owner-only draft stays protected.
    var heldSupplier: HeldSupplier?

    struct HeldSupplier: Codable, Equatable {
        let session: UUID
        let draft: SupplierDraft
        let pending: Bool

        var edit: PartyEdit { PartyEdit(session: session, supplier: draft, pending: pending) }
    }

    func canEdit(_ account: Account) -> Bool {
        guard (customer == nil) != (supplier == nil) else { return false }
        return account.shop?.role == "Owner" || (customer != nil && account.shop?.role == "Manager")
    }

    func replacing(_ prior: PartyEdit?, for account: Account) throws -> PartyEdit {
        guard canEdit(account) else { throw MerchantFailure.invalidInput }
        guard let prior else { return self }
        var next = self
        if let supplier = prior.supplier, account.shop?.role == "Manager" {
            next.heldSupplier = HeldSupplier(session: prior.session, draft: supplier, pending: prior.pending)
        } else {
            guard !prior.pending, supplier == nil || prior.heldSupplier == nil else {
                throw MerchantFailure.partyUncertain
            }
            next.heldSupplier = prior.heldSupplier
        }
        return next
    }

    var kind: PartyKind { customer == nil ? .supplier : .customer }

    func restore(for account: Account) -> PartiesState {
        var result = PartiesState()
        guard canEdit(account) else { return result }
        if var customer {
            if session != account.sessionID && customer.lookupId != nil { customer.lookupExpired = true }
            result.customerDraft = customer
            result.addingCustomer = !pending
            if pending { result.customerSearch = customer.phoneNumber.trimmed }
        } else if var supplier {
            if session != account.sessionID && supplier.lookupId != nil { supplier.lookupExpired = true }
            result.supplierDraft = supplier
            result.addingSupplier = !pending
            if pending { result.supplierSearch = supplier.recoverySearch }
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
        case .supplier: return suppliersLoaded && !suppliersLoading && supplierSearch == supplierDraft.recoverySearch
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
            edit.form.discardLookupProof()
        }
        return edit.form
    }

    private func editKey(_ account: Account) throws -> VaultKey {
        try check(account)
        guard let shop = account.activeShopID else { throw MerchantFailure.invalidInput }
        return .party(account.userID, shop)
    }

    func restoreEdits(for account: Account) throws -> PartiesState {
        let key = try editKey(account)
        do {
            let saved = try vault.load(PartyEdit.self, from: key)
            return saved?.restore(for: account) ?? PartiesState()
        } catch MerchantFailure.storage {
            // Opening a workspace is read-only. Keep an unreadable pending save protected on disk.
            return PartiesState(errorKey: "storage_unavailable")
        }
    }

    @discardableResult
    func saveEdit(_ edit: PartyEdit, for account: Account) throws -> PartyEdit {
        let key = try editKey(account)
        try Task.checkCancellation()
        let next = try edit.replacing(vault.load(PartyEdit.self, from: key), for: account)
        try vault.save(next, for: key)
        return next
    }

    func closeEdit(_ kind: PartyKind, for account: Account) throws -> PartiesState {
        let key = try editKey(account)
        try Task.checkCancellation()
        guard let saved = try vault.load(PartyEdit.self, from: key) else { return PartiesState() }
        // The response may already have settled this customer and revealed an earlier supplier.
        guard saved.kind == kind, !saved.pending, saved.canEdit(account) else { return saved.restore(for: account) }
        return try finishEdit(saved, at: key, for: account)
    }

    func resolveEdit(for account: Account, resume: Bool, submitted: PartyEdit? = nil) throws -> PartiesState {
        let key = try editKey(account)
        guard var saved = try vault.load(PartyEdit.self, from: key), saved.pending, saved.canEdit(account) else {
            throw MerchantFailure.storage
        }
        if let submitted, saved != submitted { throw MerchantFailure.superseded }
        if resume {
            saved.pending = false
            try vault.save(saved, for: key)
            return saved.restore(for: account)
        }
        return try finishEdit(saved, at: key, for: account)
    }

    private func finishEdit(_ saved: PartyEdit, at key: VaultKey, for account: Account) throws -> PartiesState {
        if let supplier = saved.heldSupplier?.edit {
            try vault.save(supplier, for: key)
            return supplier.restore(for: account)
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
        guard PartyLogic.validateSupplier(draft) == nil else { throw MerchantFailure.invalidInput }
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
        var submitted: PartyEdit?
        do {
            let response = try await post(
                route,
                payload,
                for: account,
                beforeSend: {
                    submitted = try saveEdit(edit, for: account)
                },
                onUnauthorized: {
                    // A refused write is safe to edit. Storage failure must never prevent session invalidation.
                    _ = try? resolveEdit(for: account, resume: true, submitted: submitted)
                }
            )
            let created = try response.decode(T.self)
            guard !created.id.trimmed.isEmpty else { throw MerchantFailure.invalidResponse }
            _ = try resolveEdit(for: account, resume: false, submitted: submitted)
            return created
        } catch let failure as MerchantFailure {
            guard let submitted else { throw failure }
            switch failure {
            case .expired, .secondFactor, .superseded: throw failure
            case .rejected(let status, _, _, _) where [400, 403, 409, 422, 429].contains(status):
                _ = try resolveEdit(for: account, resume: true, submitted: submitted)
                throw failure
            default: throw MerchantFailure.partyUncertain
            }
        }
    }
}
