import Foundation

struct TrialRecord: Codable, Equatable {
    let acceptance: Acceptance
    var pendingEnd: Date?

    var interrupted: TrialState {
        if let pendingEnd { return .pending(pendingEnd) }
        return .uncertain
    }
}

extension MerchantSession {
    func trial(for account: Account) async throws -> TrialState {
        try check(account)
        let scope = try TrialScope(account)
        if !scope.owner {
            if let state = try await entitlement(scope) { return state }
            return .denied
        }
        if let saved = try vault.load(TrialRecord.self, from: scope.vaultKey) {
            return try await resolveTrial(scope, saved: saved, mode: .read)
        }
        let preview = try await previewTrial(scope)
        if !preview.eligible {
            if preview.reason == "AffiliationRequired" {
                return try await .affiliation(loadAffiliation(scope))
            }
            if preview.reason == "CoverageExists" || preview.reason == "AlreadyUsed",
                let state = try await entitlement(scope)
            {
                if case .active = state { try clearAppliedAffiliation(scope) }
                return state
            }
            return .ineligible(preview.reason)
        }
        guard preview.validOffer, let policy = preview.policy else { throw MerchantFailure.invalidResponse }
        try clearAppliedAffiliation(scope)
        return .eligible(preview, policy)
    }

    func acceptTrial(_ preview: TrialPreview, for account: Account) async throws -> TrialState {
        try check(account)
        let scope = try TrialScope(account)
        guard scope.owner, preview.shopId == scope.shop.shopId, preview.validOffer,
            let policy = preview.policy
        else { return .denied }
        guard try vault.read(scope.vaultKey) == nil else { return .pending(nil) }
        let record = TrialRecord(acceptance: Acceptance(policy: policy))
        try vault.save(record, for: scope.vaultKey)
        return try await resolveTrial(scope, saved: record, mode: .submit)
    }

    func retryTrial(for account: Account) async throws -> TrialState {
        try check(account)
        let scope = try TrialScope(account)
        guard scope.owner, let saved = try vault.load(TrialRecord.self, from: scope.vaultKey) else { return .denied }
        return try await resolveTrial(scope, saved: saved, mode: .retry)
    }

    private enum TrialAction {
        case submit
        case read
        case retry
    }

    private func previewTrial(_ scope: TrialScope) async throws -> TrialPreview {
        let preview = try await read(scope.route, for: scope.account).decode(TrialPreview.self)
        guard preview.shopId == scope.shop.shopId else { throw MerchantFailure.invalidResponse }
        return preview
    }

    private func entitlement(_ scope: TrialScope) async throws -> TrialState? {
        let response = try await read(scope.base + "/status", for: scope.account)
        let status = try response.decode(Subscription.self)
        let deadline = try status.activeAccessDeadline(shop: scope.shop.id)
        if let end = deadline { return .active(end) }
        if status.needsReview || status.state == "Suspended" { return .review(nil) }
        if status.state == "PendingActivation" || status.entitlementSynchronization == "Pending" {
            return .pending(nil)
        }
        if status.state == "Expired" { return .ineligible("AlreadyUsed") }
        return nil
    }

    private func resolveTrial(_ scope: TrialScope, saved: TrialRecord, mode: TrialAction) async throws -> TrialState {
        let accepted = saved.acceptance
        do {
            let response: Response
            if mode == .submit {
                response = try await post(scope.route, accepted, for: scope.account)
            } else {
                let route = scope.route + "/operations/" + accepted.operationKey.uuidString.lowercased()
                response = try await read(route, for: scope.account)
            }
            let receipt = try response.decode(TrialReceipt.self)
            guard receipt.operationKey == accepted.operationKey, receipt.acceptedAt < receipt.endsAt else {
                throw MerchantFailure.invalidResponse
            }
            return try await settleTrial(scope, saved: saved, receipt: receipt)
        } catch let failure as MerchantFailure {
            switch failure {
            case .expired, .secondFactor, .storage, .superseded, .rejected(429, _, _, _): throw failure
            case .rejected(403, _, _, _): return .denied
            case .rejected(409, "Trial.OperationPending", _, _) where mode == .submit:
                try check(scope.account)
                if try vault.load(TrialRecord.self, from: scope.vaultKey) == saved {
                    try vault.replace(nil, for: scope.vaultKey)
                }
                return .pending(nil)
            case .rejected(404, "Trial.OperationNotFound", _, _) where mode == .retry && saved.pendingEnd == nil:
                return try await retryAbsent(scope, saved)
            default:
                return try vault.load(TrialRecord.self, from: scope.vaultKey)?.interrupted ?? .uncertain
            }
        }
    }

    private func retryAbsent(_ scope: TrialScope, _ saved: TrialRecord) async throws -> TrialState {
        let current = try await previewTrial(scope)
        try check(scope.account)
        guard try vault.load(TrialRecord.self, from: scope.vaultKey) == saved else { throw MerchantFailure.superseded }
        guard !current.eligible || current.validOffer else { throw MerchantFailure.invalidResponse }
        guard current.eligible, let policy = current.policy else {
            try vault.replace(nil, for: scope.vaultKey)
            return .ineligible(current.reason)
        }
        guard Acceptance(policy: policy, key: saved.acceptance.operationKey) == saved.acceptance else {
            try vault.replace(nil, for: scope.vaultKey)
            return .review("PolicyChanged")
        }
        return try await resolveTrial(scope, saved: saved, mode: .submit)
    }

    private func settleTrial(_ scope: TrialScope, saved: TrialRecord, receipt: TrialReceipt) async throws -> TrialState
    {
        let result: TrialState
        var expected = saved
        try check(scope.account)
        guard try vault.load(TrialRecord.self, from: scope.vaultKey) == saved else { throw MerchantFailure.superseded }
        switch receipt.status {
        case "Pending", "Applied":
            expected.pendingEnd = receipt.endsAt
            try vault.save(expected, for: scope.vaultKey)
            guard receipt.status == "Applied", let state = try await entitlement(scope) else {
                return .pending(receipt.endsAt)
            }
            if case .pending = state { return .pending(receipt.endsAt) }
            result = state
        case "NeedsReview":
            result = .review(receipt.reason)
        default:
            return .uncertain
        }
        try check(scope.account)
        guard try vault.load(TrialRecord.self, from: scope.vaultKey) == expected else {
            throw MerchantFailure.superseded
        }
        try vault.replace(nil, for: scope.vaultKey)
        return result
    }
}
