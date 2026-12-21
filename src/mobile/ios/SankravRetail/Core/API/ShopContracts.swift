import Foundation

struct RegistrationLookup: Codable, Equatable {
    struct Address: Codable, Equatable {
        let full: String?
        let city: String?
        let district: String?
        let state: String?
        let stateCode: String?
        let pincode: String?
    }

    let lookupId: UUID
    let gstin: String
    let legalName: String?
    let tradeName: String?
    let taxpayerType: String?
    let address: Address?
    var status: String? = nil
}

enum TaxRegime: String, Codable {
    case regular = "Regular"
    case composition = "Composition"
    case unregistered = "Unregistered"
}

enum ElectronicInvoice: String, Codable {
    case below = "BelowThreshold"
    case exempt = "Exempt"
    case required = "Required"
}

struct TaxRegistration: Codable, Equatable {
    let legalName: String?
    let stateCode: String
    let taxRegime: TaxRegime
    let invoiceSeriesCode: String?
    let eInvoiceStatus: ElectronicInvoice?
    let creditNoteSeriesCode: String?
}

struct FirstShop: Codable, Equatable {
    let name: String
    let address: String
    let city: String
    let state: String
    let pincode: String
    let contactPerson: String?
    let mobileNumber: String?
    let gstNumber: String?
    let gstLookupId: UUID?
    let taxProfile: TaxRegistration
}

struct ShopAttempt: Codable, Equatable {
    enum Outcome: Codable {
        case uncertain
        case busy
        case expired
        case selectionRequired
    }
    let draft: FirstShop
    let outcome: Outcome
}

enum ShopDestination: Equatable {
    case select([Membership])
    case expired(FirstShop)
    case busy(FirstShop)
    case create
    case current(Account)
    case recovery
    case uncertain
}

extension MerchantSession {
    func openShops(for account: Account) async throws -> ShopDestination {
        try check(account)
        if account.shop != nil {
            try vault.replace(nil, for: .draft(account.userID))
            try vault.replace(nil, for: .shop(account.userID))
            return .current(account)
        }
        let pending = try vault.read(.shop(account.userID)) != nil
        if pending { return try await recoverFirstShop(for: account) }
        return account.memberships.isEmpty ? .create : .select(account.memberships)
    }

    func lookupGST(_ gstin: String, for account: Account) async throws -> RegistrationLookup {
        let reply = try await post("shops/gst-lookup", ["gstin": gstin], for: account)
        if reply.status == 202 {
            struct Pending: Decodable {
                let retryAfterSeconds: Int
            }
            let delay = try reply.decode(Pending.self)
            let retry = reply.retryAfter ?? Date().addingTimeInterval(TimeInterval(max(0, delay.retryAfterSeconds)))
            throw MerchantFailure.rejected(status: 202, code: "Shop.GstLookupPending", retryAfter: retry)
        }
        let result = try reply.decode(RegistrationLookup.self)
        guard result.gstin == gstin, result.lookupId != .zeroValue else { throw MerchantFailure.invalidResponse }
        return result
    }

    func switchShop(_ shop: UUID, for account: Account) async throws -> Account {
        let response = try await post("shops/switch", ["shopId": shop], for: account)
        let updated = try response.decode(ScopeResponse.self)
        guard updated.activeShopId == shop else { throw MerchantFailure.invalidResponse }
        let newAccount = try applyScope(updated, to: account)
        try vault.replace(nil, for: .draft(account.userID))
        try vault.replace(nil, for: .shop(account.userID))
        return newAccount
    }

    func createFirstShop(_ payload: FirstShop, for account: Account) async throws -> ShopDestination {
        try check(account)
        guard account.activeShopID == nil, account.memberships.isEmpty else { throw MerchantFailure.invalidInput }
        let key = VaultKey.shop(account.userID)
        guard try vault.read(key) == nil else { return .uncertain }
        try vault.save(ShopAttempt(draft: payload, outcome: .uncertain), for: key)
        do {
            let response = try await post("shops", payload, for: account)
            let newAccount = try applyScope(response.decode(ScopeResponse.self), to: account)
            try vault.replace(nil, for: .draft(account.userID))
            try vault.replace(nil, for: key)
            return .current(newAccount)
        } catch let failure as MerchantFailure {
            switch failure {
            case .expired, .secondFactor, .superseded, .storage:
                throw failure
            case .rejected(409, "Licence.Busy", _, _):
                try vault.save(ShopAttempt(draft: payload, outcome: .busy), for: key)
                return try await recoverFirstShop(for: account)
            case .rejected(_, "Shop.SelectExistingShop", _, _):
                try vault.save(ShopAttempt(draft: payload, outcome: .selectionRequired), for: key)
                return try await recoverFirstShop(for: account)
            case .rejected(_, "Shop.GstLookupExpired", _, _):
                try vault.save(ShopAttempt(draft: payload, outcome: .expired), for: key)
                return try await recoverFirstShop(for: account)
            case .rejected(503, "Account.AccessUnavailable", _, _):
                try vault.replace(nil, for: key)
                throw failure
            case .rejected(let status, _, _, _) where [400, 403, 422, 429].contains(status):
                try vault.replace(nil, for: key)
                throw failure
            default:
                return try await recoverFirstShop(for: account)
            }
        }
    }

    func recoverFirstShop(for account: Account) async throws -> ShopDestination {
        try check(account)
        let key = VaultKey.shop(account.userID)
        let attempt = try vault.load(ShopAttempt.self, from: key)
        let shops: [Membership]
        do {
            shops = try await read("shops/me", for: account).decode()
        } catch MerchantFailure.offline {
            return .uncertain
        }
        guard shops.validMemberships else { throw MerchantFailure.invalidResponse }
        if shops.count == 1, let first = shops.first {
            return try await .current(switchShop(first.shopId, for: account))
        }
        if !shops.isEmpty { return .select(shops) }
        guard let attempt else { return .recovery }
        switch attempt.outcome {
        case .busy:
            try vault.replace(nil, for: key)
            return .busy(attempt.draft)
        case .selectionRequired: return .recovery
        case .expired:
            try vault.replace(nil, for: key)
            return .expired(attempt.draft)
        case .uncertain: return .uncertain
        }
    }
}
