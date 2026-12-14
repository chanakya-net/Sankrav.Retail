import Foundation

struct Membership: Codable, Equatable, Identifiable {
    let shopId: UUID
    let shopName: String
    let role: String
    let city: String?
    var businessTimeZoneId: String?
    var businessZone: TimeZone { TimeZone(identifier: businessTimeZoneId ?? "Asia/Kolkata") ?? .gmt }
    var id: UUID { shopId }
}

extension Array where Element == Membership {
    var validMemberships: Bool {
        Set(map(\.shopId)).count == count
            && allSatisfy {
                $0.shopId != .zeroValue && !$0.shopName.trimmed.isEmpty
                    && ["Owner", "Manager", "Staff"].contains($0.role)
                    && TimeZone(identifier: $0.businessTimeZoneId ?? "Asia/Kolkata") != nil
            }
    }
}

extension String {
    var headerSafe: Bool {
        !isEmpty && utf8.allSatisfy { (33...126).contains($0) }
    }
}

struct Account: Equatable, Sendable {
    let userID: UUID
    let sessionID: UUID
    var activeShopID: UUID?
    var memberships: [Membership]

    var shop: Membership? {
        memberships.first { $0.shopId == activeShopID }
    }
}

struct SignedInResponse: Decodable {
    struct User: Decodable {
        let id: UUID
    }

    let user: User
    let accessToken: String
    let accessTokenExpiresAt: Date
    let refreshToken: String
    let refreshTokenExpiresAt: Date
    let sessionId: UUID
    let activeShopId: UUID?
    let shops: [Membership]

    func validated(at now: Date) throws -> Account {
        guard refreshToken.headerSafe, accessToken.headerSafe, shops.validMemberships,
            refreshTokenExpiresAt > now, accessTokenExpiresAt > now,
            sessionId != .zeroValue, user.id != .zeroValue
        else { throw MerchantFailure.invalidResponse }
        let account = Account(
            userID: user.id,
            sessionID: sessionId,
            activeShopID: activeShopId,
            memberships: shops
        )
        guard activeShopId == nil || account.shop != nil else { throw MerchantFailure.invalidResponse }
        return account
    }
}

struct ScopeResponse: Decodable {
    let accessToken: String
    let accessTokenExpiresAt: Date
    let activeShopId: UUID
    let shops: [Membership]
}

extension UUID {
    static let zeroValue = UUID(uuid: (0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0))
}

struct PhoneChallenge: Decodable, Equatable {
    let challengeId: UUID
    let maskedDestination: String
    let resendAllowedAt: Date
    let expiresAt: Date
}

enum PhonePurpose: String, Sendable {
    case login
    case enrollment
}

enum EmailPurpose: Sendable {
    case registration
    case reset
}

struct PhoneConfirmation: Sendable {
    let challenge: PhoneChallenge
    let code: String
    let purpose: PhonePurpose
    let firstName: String
    let lastName: String
}
