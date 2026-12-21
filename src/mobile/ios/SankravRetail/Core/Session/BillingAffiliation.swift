import Foundation

extension TrialScope {
    var affiliationKey: VaultKey { .affiliation(account.userID, shop.shopId) }
}

extension MerchantSession {
    func loadAffiliation(_ scope: TrialScope) async throws -> LinkState {
        try check(scope.account)
        guard scope.owner else { throw MerchantFailure.invalidInput }
        switch try vault.load(BillingRecord.self, from: scope.affiliationKey) {
        case .sending(let intent):
            return .interrupted(intent)
        case .requested(let request), .applied(let request):
            return try await readConsent(scope, request)
        case nil:
            return try await .accounts(billingAccounts(for: scope.account))
        }
    }

    func clearAppliedAffiliation(_ scope: TrialScope) throws {
        try check(scope.account)
        do {
            if case .applied = try vault.load(BillingRecord.self, from: scope.affiliationKey) {
                try vault.replace(nil, for: scope.affiliationKey)
            }
        } catch MerchantFailure.storage {
            // A verified trial decision stands. Leave unreadable evidence for a later cleanup attempt.
            return
        }
    }

    func link(_ action: BillingAction, for account: Account) async throws -> LinkState {
        let scope = try TrialScope(account)
        try check(account)
        guard scope.owner else { throw MerchantFailure.invalidInput }
        let record = try vault.load(BillingRecord.self, from: scope.affiliationKey)
        let intent: BillingIntent
        if case .sending(let saved) = record {
            guard saved.action == action else { return .interrupted(saved) }
            intent = saved
        } else {
            if case .decide(let request, _) = action {
                guard record == .requested(request) else { throw MerchantFailure.invalidInput }
            } else if record != nil {
                throw MerchantFailure.invalidInput
            }
            intent = BillingIntent(action: action)
            try vault.save(BillingRecord.sending(intent), for: scope.affiliationKey)
        }
        do {
            switch action {
            case .create(let name): return try await createBilling(scope, intent.operationKey, name)
            case .request(let billing): return try await linkShop(scope, intent.operationKey, billing)
            case .decide(let request, let decision):
                return try await decide(scope, intent.operationKey, request, decision)
            }
        } catch let failure as MerchantFailure {
            switch failure {
            case .expired, .secondFactor, .superseded, .storage: throw failure
            case .invalidInput, .rejected(400, _, _, _), .rejected(403, _, _, _), .rejected(409, _, _, _):
                // A failed consent read after a successful request must keep that request.
                guard try vault.load(BillingRecord.self, from: scope.affiliationKey) == .sending(intent) else {
                    throw failure
                }
                if case .decide(let request, _) = action {
                    try vault.save(BillingRecord.requested(request), for: scope.affiliationKey)
                } else {
                    try vault.replace(nil, for: scope.affiliationKey)
                }
                throw failure
            case .rejected(429, _, _, _): throw failure
            default: return .interrupted(intent)
            }
        }
    }

    private func billingAccounts(for account: Account) async throws -> [BillingAccount] {
        var cursor: UUID?
        var records: [BillingAccount] = []
        var seen = Set<UUID>()
        repeat {
            let reply = try await read("billing/accounts", for: account, after: cursor)
            let page = try reply.decode(BillingPage.self)
            for billing in page.accounts {
                guard billing.canRequest, seen.insert(billing.id).inserted else {
                    throw MerchantFailure.invalidResponse
                }
                records.append(billing)
            }
            cursor = page.nextCursor
            guard cursor == nil || cursor == page.accounts.last?.id else { throw MerchantFailure.invalidResponse }
        } while cursor != nil
        return records
    }

    private func createBilling(_ scope: TrialScope, _ key: UUID, _ name: String) async throws -> LinkState {
        let normalized = name.trimmed.precomposedStringWithCanonicalMapping
        guard !normalized.isEmpty, normalized.count <= 120,
            normalized.rangeOfCharacter(from: .controlCharacters) == nil
        else { throw MerchantFailure.invalidInput }
        let body = ["operationKey": key.uuidString, "name": normalized]
        let reply = try await post("billing/accounts", body, for: scope.account)
        let account = try reply.decode(BillingAccount.self)
        guard account.canRequest, account.name == normalized else { throw MerchantFailure.invalidResponse }
        try vault.replace(nil, for: scope.affiliationKey)
        return .confirm(account)
    }

    private func linkShop(_ scope: TrialScope, _ key: UUID, _ billing: BillingAccount) async throws -> LinkState {
        struct RequestLink: Encodable {
            let operationKey: UUID
            let shopId: UUID
            let withoutCoverage = true
        }
        guard billing.canRequest else { throw MerchantFailure.invalidInput }
        let route = "billing/accounts/\(billing.id)/affiliations".lowercased()
        let body = RequestLink(operationKey: key, shopId: scope.shop.shopId)
        let request = try await post(route, body, for: scope.account).decode(LinkRequest.self)
        try request.validate(shop: scope.shop.id, billing: billing.id)
        try vault.save(BillingRecord.requested(request), for: scope.affiliationKey)
        // Read failure must never replay or discard a successfully committed affiliation request.
        do {
            return try await readConsent(scope, request)
        } catch let failure as MerchantFailure {
            switch failure {
            case .expired, .secondFactor, .superseded, .storage, .rejected(429, _, _, _), .rejected(403, _, _, _):
                throw failure
            default: return .awaitingConsentRead
            }
        }
    }

    private func decide(_ scope: TrialScope, _ key: UUID, _ request: LinkRequest, _ decision: LinkDecision) async throws
        -> LinkState
    {
        try request.validate(shop: scope.shop.id, billing: request.accountId)
        let route = request.consentRoute + "/" + decision.rawValue
        let reply = try await post(route, ["operationKey": key], for: scope.account)
        let view = try reply.decode(LinkConsent.self)
        return try applyConsent(scope, request, view)
    }

    private func readConsent(_ scope: TrialScope, _ request: LinkRequest) async throws -> LinkState {
        let view = try await read(request.consentRoute, for: scope.account).decode(LinkConsent.self)
        return try applyConsent(scope, request, view)
    }

    private func applyConsent(_ scope: TrialScope, _ request: LinkRequest, _ view: LinkConsent) throws -> LinkState {
        try view.request.validate(shop: scope.shop.id, billing: request.accountId)
        guard view.request.requestId == request.requestId else { throw MerchantFailure.invalidResponse }
        switch view.status {
        case "AwaitingConsent", "Granted", "Accepted":
            try vault.save(BillingRecord.requested(view.request), for: scope.affiliationKey)
            return .consent(view)
        case "Applied":
            try vault.save(BillingRecord.applied(view.request), for: scope.affiliationKey)
            return .applied
        case "Revoked", "Expired", "Stale", "NeedsReview", "Transferred":
            try vault.replace(nil, for: scope.affiliationKey)
            return .review
        default:
            return .review
        }
    }
}
