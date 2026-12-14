import Foundation

struct SubscriptionSnapshot: Sendable {
    let status: ShopSubscriptionStatusDTO
    let authority: ShopTradingAuthorityDTO?
    let authorityErrorKey: String?
    let billingAccountName: String?
}

extension MerchantSession {
    func loadSubscriptionSnapshot(for account: Account) async throws -> SubscriptionSnapshot {
        guard let shop = account.shop else { throw MerchantFailure.invalidInput }
        let base = "licensing/shops/\(shop.shopId.uuidString.lowercased())"
        let status = try await read("\(base)/status", for: account).decode(ShopSubscriptionStatusDTO.self)
        var authority: ShopTradingAuthorityDTO?
        var authorityError: String?
        do {
            authority = try await read("\(base)/trading-authority", for: account)
                .decode(ShopTradingAuthorityDTO.self)
        } catch let failure as MerchantFailure {
            if case .expired = failure { throw failure }
            if case .superseded = failure { throw failure }
            if case .storage = failure { throw failure }
            authorityError = mapAuthorityError(failure)
        } catch {
            authorityError = "sub_authority_unavailable"
        }
        var billingName: String?
        if shop.role == "Owner", let accountId = status.accountId?.lowercased() {
            billingName = try await loadBillingAccountName(accountId: accountId, for: account)
        }
        return SubscriptionSnapshot(
            status: status,
            authority: authority,
            authorityErrorKey: authorityError,
            billingAccountName: billingName
        )
    }

    private func loadBillingAccountName(accountId: String, for account: Account) async throws -> String? {
        var cursors: Set<String> = []
        var path = "billing/accounts"
        do {
            while true {
                let page = try await read(path, for: account).decode(BillingPage.self)
                if let match = page.accounts.first(where: { $0.accountId.uuidString.lowercased() == accountId }) {
                    return match.name.nonempty
                }
                guard let after = page.nextCursor?.uuidString.lowercased(), cursors.insert(after).inserted else {
                    return nil
                }
                path = "billing/accounts?after=\(after)"
            }
        } catch let failure as MerchantFailure {
            if case .expired = failure { throw failure }
            if case .superseded = failure { throw failure }
            if case .storage = failure { throw failure }
            return nil
        } catch {
            return nil
        }
    }

    private func mapAuthorityError(_ failure: MerchantFailure) -> String {
        guard case .rejected(let status, _, _) = failure else { return "sub_authority_unavailable" }
        switch status {
        case 402: return "sub_authority_expired"
        case 403: return "sub_authority_restricted"
        case 409: return "sub_authority_pending"
        case 429: return "sub_authority_busy"
        default: return "sub_authority_unavailable"
        }
    }

    func loadCustomers(for account: Account) async throws -> [CustomerDTO] {
        try await read("customers", for: account).decode([CustomerDTO].self)
    }

    func loadSuppliers(for account: Account) async throws -> [SupplierDTO] {
        try await read("suppliers", for: account).decode([SupplierDTO].self)
    }

    func lookupPartyGST(
        gstin: String,
        partyType: String,
        for account: Account
    ) async throws -> PartyGstLookupDTO {
        let normalized = gstin.trimmed.uppercased()
        guard GSTRegistration.valid(normalized) else {
            throw MerchantFailure.rejected(status: 400, code: "Shop.GstNumberInvalid", retryAfter: nil)
        }
        let body = PartyGstLookupRequest(gstin: normalized, partyType: partyType)
        let dto = try await post("parties/gst-lookup", body, for: account).decode(PartyGstLookupDTO.self)
        if let seconds = dto.retryAfterSeconds {
            let retry = Date().addingTimeInterval(TimeInterval(max(1, seconds)))
            throw MerchantFailure.rejected(status: 503, code: "Shop.GstLookupUnavailable", retryAfter: retry)
        }
        guard dto.gstin?.trimmed.uppercased() == normalized, dto.lookupId?.nonempty != nil else {
            throw MerchantFailure.invalidResponse
        }
        return dto
    }

    func addCustomer(_ payload: AddCustomerPayload, for account: Account) async throws -> CustomerDTO {
        try await post("customers", payload, for: account).decode(CustomerDTO.self)
    }

    func addSupplier(_ payload: AddSupplierPayload, for account: Account) async throws -> SupplierDTO {
        try await post("suppliers", payload, for: account).decode(SupplierDTO.self)
    }
}
