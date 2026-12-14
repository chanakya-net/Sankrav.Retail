import Foundation

struct BillingAccount: Codable, Equatable, Identifiable {
    let accountId: UUID
    let name: String
    let role: String
    var id: UUID { accountId }
    var canRequest: Bool {
        accountId != .zeroValue && !name.trimmed.isEmpty && ["Owner", "Manager"].contains(role)
    }
}

struct BillingPage: Decodable {
    let accounts: [BillingAccount]
    let nextCursor: UUID?
}

struct LinkRequest: Codable, Equatable {
    struct Coverage: Codable, Equatable {
        let termId: UUID
    }

    let requestId: UUID
    let shopId: UUID
    let accountId: UUID
    let accountName: String
    let term: Coverage?

    var consentRoute: String {
        "billing/accounts/\(accountId)/affiliations/\(shopId)/\(requestId)/consent".lowercased()
    }

    func validate(shop: UUID, billing: UUID) throws {
        guard requestId != .zeroValue, shopId == shop, accountId == billing, term == nil else {
            throw MerchantFailure.invalidResponse
        }
    }
}

struct LinkConsent: Decodable, Equatable {
    let request: LinkRequest
    let shopName: String
    let ownerName: String
    let status: String
}

enum LinkDecision: String, Codable {
    case grant
    case accept
    case revoke

    func allowed(for status: String) -> Bool {
        switch self {
        case .grant: status == "AwaitingConsent"
        case .accept, .revoke: status == "Granted"
        }
    }
}

enum BillingAction: Codable, Equatable {
    case create(String)
    case request(BillingAccount)
    case decide(LinkRequest, LinkDecision)
}

struct BillingIntent: Codable, Equatable {
    let operationKey: UUID
    let action: BillingAction

    init(action: BillingAction) {
        self.operationKey = UUID()
        self.action = action
    }
}

enum BillingRecord: Codable, Equatable {
    case sending(BillingIntent)
    case requested(LinkRequest)
    case applied(LinkRequest)
}

enum LinkState: Equatable {
    case accounts([BillingAccount])
    case confirm(BillingAccount)
    case consent(LinkConsent)
    case awaitingConsentRead
    case interrupted(BillingIntent)
    case review
    case applied
}
