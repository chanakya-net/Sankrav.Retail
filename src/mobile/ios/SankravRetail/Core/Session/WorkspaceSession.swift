import Foundation

struct SubscriptionSnapshot: Sendable {
    let status: ShopSubscriptionStatusDTO
    let authority: ShopTradingAuthorityDTO?
    let authorityErrorKey: String?
    let billingAccountName: String?
    let denialEnforced: Bool?
}

extension MerchantSession {
    func loadSubscriptionSnapshot(for account: Account) async throws -> SubscriptionSnapshot {
        guard let shop = account.shop else { throw MerchantFailure.invalidInput }
        let base = "licensing/shops/\(shop.shopId.uuidString.lowercased())"
        let status = try await read("\(base)/status", for: account).decode(ShopSubscriptionStatusDTO.self)
        guard status.schemaVersion == 1, status.shopId?.lowercased() == shop.shopId.uuidString.lowercased(),
            SubscriptionFormat.parseISO(status.evaluatedAt) != nil, !status.state.isEmpty,
            status.entitlementSynchronization?.nonempty != nil
        else { throw MerchantFailure.invalidResponse }
        var denialEnforced: Bool?
        var authority: ShopTradingAuthorityDTO?
        var authorityError: String?
        do {
            let result = try await read("\(base)/trading-authority", for: account)
                .decode(ShopTradingAuthorityDTO.self)
            guard result.schemaVersion == 1, result.shopId?.lowercased() == shop.shopId.uuidString.lowercased(),
                let start = SubscriptionFormat.parseISO(result.authorityVerifiedAt),
                let end = SubscriptionFormat.parseISO(result.validUntil), start < end
            else { throw MerchantFailure.invalidResponse }
            authority = result
        } catch let failure as MerchantFailure {
            if failure == .expired || failure == .secondFactor { throw failure }
            if case .superseded = failure { throw failure }
            if case .storage = failure { throw failure }
            if case .rejected(_, _, _, let enforced) = failure { denialEnforced = enforced }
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
            billingAccountName: billingName,
            denialEnforced: denialEnforced
        )
    }

    private func loadBillingAccountName(accountId: String, for account: Account) async throws -> String? {
        var cursor: UUID?
        var seen: Set<UUID> = []
        do {
            while true {
                let page = try await read("billing/accounts", for: account, after: cursor).decode(BillingPage.self)
                if let match = page.accounts.first(where: { $0.accountId.uuidString.lowercased() == accountId }) {
                    return match.name.nonempty
                }
                guard let next = page.nextCursor, seen.insert(next).inserted else {
                    return nil
                }
                cursor = next
            }
        } catch let failure as MerchantFailure {
            if failure == .expired || failure == .secondFactor { throw failure }
            if case .superseded = failure { throw failure }
            if case .storage = failure { throw failure }
            return nil
        } catch {
            return nil
        }
    }

    func mapAuthorityError(_ failure: MerchantFailure) -> String {
        let code: String?
        switch failure {
        case .rejected(_, let value, _, _): code = value
        default: code = nil
        }
        switch code {
        case "Licence.Expired": return "sub_authority_expired"
        case "Licence.PendingActivation": return "sub_authority_pending"
        case "Licence.Busy": return "sub_authority_busy"
        case "Licence.TradingRestricted", "Licence.SecuritySuspended": return "sub_authority_restricted"
        default:
            if case .rejected(429, _, _, _) = failure { return "sub_authority_busy" }
            if case .rejected(403, _, _, _) = failure { return "sub_authority_restricted" }
            return "sub_authority_unavailable"
        }
    }

    func loadCustomers(for account: Account, query: DirectoryQuery = DirectoryQuery()) async throws -> DirectoryPage<
        CustomerDTO
    > {
        let page = try await read("customers/directory", for: account, query: query.items)
            .decode(DirectoryPage<CustomerDTO>.self)
        return try page.validated(for: query)
    }

    func loadSuppliers(for account: Account, query: DirectoryQuery = DirectoryQuery()) async throws -> DirectoryPage<
        SupplierDTO
    > {
        let page = try await read("suppliers/directory", for: account, query: query.items)
            .decode(DirectoryPage<SupplierDTO>.self)
        return try page.validated(for: query)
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
}
