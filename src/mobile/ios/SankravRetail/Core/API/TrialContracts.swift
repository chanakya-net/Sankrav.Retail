import Foundation

struct TrialPolicy: Codable, Equatable {
    let policyId: UUID
    let policyRevision: Int
    let termsVersion: String
    let memberCap: Int
    let accountTrialCap: Int
    let developmentFixture: Bool

    var isValid: Bool {
        policyId != .zeroValue && policyRevision > 0 && !termsVersion.trimmed.isEmpty
            && termsVersion.count <= 80 && termsVersion.rangeOfCharacter(from: .controlCharacters) == nil
            && memberCap > 0 && accountTrialCap > 0
    }
}

struct TrialPreview: Decodable, Equatable {
    let shopId: UUID
    let eligible: Bool
    let reason: String?
    let policy: TrialPolicy?
    let prospectiveEnd: Date
    let activeMembers: Int?

    var validOffer: Bool {
        guard eligible, reason == nil, let policy, policy.isValid, let activeMembers else { return false }
        return (1...policy.memberCap).contains(activeMembers)
    }
}

struct Acceptance: Codable, Equatable {
    let operationKey: UUID
    let policyId: UUID
    let policyRevision: Int
    let termsVersion: String
    let termsAccepted: Bool

    init(policy: TrialPolicy, key: UUID = UUID()) {
        operationKey = key
        policyId = policy.policyId
        policyRevision = policy.policyRevision
        termsVersion = policy.termsVersion
        termsAccepted = true
    }
}

struct TrialReceipt: Decodable {
    let operationKey: UUID
    let status: String
    let reason: String?
    let acceptedAt: Date
    let endsAt: Date
}

struct Subscription: Decodable {
    struct Synchronization: Decodable {
        let state: String
        let delivery: String
        let attention: String?
        let savedAccountRevision: Int64
        let savedShopRevision: Int64
        let appliedAccountRevision: Int64?
        let appliedShopRevision: Int64?
        let lastSynchronizedAt: Date?

        var acknowledged: Bool {
            guard let appliedAccountRevision, let appliedShopRevision else { return false }
            return state == "Applied" && delivery == "Acknowledged" && attention == nil
                && lastSynchronizedAt != nil && savedAccountRevision > 0 && savedShopRevision > 0
                && appliedAccountRevision >= savedAccountRevision && appliedShopRevision >= savedShopRevision
        }
    }

    struct Term: Decodable {
        let state: String
        let basis: String?
        let evidenceState: String
        let startsAt: Date
        let accessEndsAt: Date?
        let paidThrough: Date
    }

    let schemaVersion: Int
    let shopId: UUID
    let evaluatedAt: Date
    let state: String
    let term: Term?
    let entitlementSynchronization: String
    let synchronization: Synchronization?

    var needsReview: Bool {
        state == "NeedsReview" || term?.evidenceState == "NeedsReview" || entitlementSynchronization == "NeedsReview"
    }

    func trialDeadline(shop: UUID) throws -> Date? {
        guard schemaVersion == 1, shopId == shop else { throw MerchantFailure.invalidResponse }
        guard state == "Active", let term, term.basis == "Trial", term.state == "Active",
            term.evidenceState == "Complete", term.startsAt <= evaluatedAt,
            (term.accessEndsAt ?? term.paidThrough) > evaluatedAt,
            entitlementSynchronization == "Applied", synchronization?.acknowledged == true
        else { return nil }
        return term.accessEndsAt ?? term.paidThrough
    }
}

enum TrialState: Equatable {
    case loading
    case eligible(TrialPreview, TrialPolicy)
    case affiliation(LinkState)
    case ineligible(String?)
    case denied
    case pending(Date?)
    case uncertain
    case review(String?)
    case active(Date)
}

struct TrialScope: Equatable {
    let account: Account
    let shop: Membership

    init(_ account: Account) throws {
        guard let shop = account.shop else { throw MerchantFailure.invalidInput }
        self.account = account
        self.shop = shop
    }

    var owner: Bool { shop.role == "Owner" }
    var vaultKey: VaultKey { .trial(account.userID, shop.shopId) }
    var base: String { "licensing/shops/\(shop.shopId.uuidString.lowercased())" }
    var route: String { base + "/trial" }
}
