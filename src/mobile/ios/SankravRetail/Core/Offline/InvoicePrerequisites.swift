import Foundation

struct ReservationScope: Equatable {
    let user: UUID
    let shop: UUID
    let session: UUID
}

// Eligibility is not authorization. Until provisioning and signed permit verification ship,
// even a matching reservation remains blocked on this device.
enum IssuanceRestriction: String {
    case role = "offline_role"
    case session = "offline_session"
    case provisioning = "offline_not_ready"

    static func reason(_ account: Account, reservation: ReservationScope?) -> Self {
        guard let shop = account.shop, ["Owner", "Manager"].contains(shop.role) else { return .role }
        if let reservation {
            let expected = ReservationScope(user: account.userID, shop: shop.id, session: account.sessionID)
            guard reservation == expected else { return .session }
        }
        return .provisioning
    }
}

// Contract units only. Reject excess precision and overflow instead of rounding a wire value.
struct InvoiceUnits: Equatable {
    let value: Int64
    let scale: Int

    init?(_ decimal: String, scale: Int) {
        guard (0...3).contains(scale), !decimal.isEmpty else { return nil }
        let negative = decimal.hasPrefix("-")
        let unsigned = decimal.dropFirst(negative ? 1 : 0)
        let parts = unsigned.split(separator: ".", omittingEmptySubsequences: false)
        guard (1...2).contains(parts.count),
            parts.allSatisfy({ !$0.isEmpty && $0.utf8.allSatisfy { (48...57).contains($0) } })
        else { return nil }
        let fraction = parts.count == 2 ? String(parts[1]) : ""
        guard fraction.dropFirst(scale).allSatisfy({ $0 == "0" }) else { return nil }
        let digits =
            String(parts[0]) + fraction.prefix(scale) + String(repeating: "0", count: max(0, scale - fraction.count))
        guard let integer = Int64((negative ? "-" : "") + digits) else { return nil }
        value = integer
        self.scale = scale
    }

    var decimal: String {
        let sign = value < 0 ? "-" : ""
        let digits = String(value.magnitude)
        guard scale > 0 else { return sign + digits }
        let padded = String(repeating: "0", count: max(0, scale + 1 - digits.count)) + digits
        return sign + padded.dropLast(scale) + "." + padded.suffix(scale)
    }
}
