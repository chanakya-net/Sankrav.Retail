import Foundation

enum GSTRegistration {
    static func known(_ code: String) -> Bool {
        GstStates.all.contains { $0.code == code }
    }

    static func stateLabel(_ code: String) -> String {
        guard let state = GstStates.all.first(where: { $0.code == code }) else { return code }
        return "\(state.name) (\(state.code))"
    }

    static func valid(_ number: String) -> Bool {
        let value = number.trimmed.uppercased()
        let shape = "^[0-9]{2}[A-Z]{5}[0-9]{4}[A-Z][1-9A-Z]Z[0-9A-Z]$"
        guard value.count == 15, value.range(of: shape, options: .regularExpression) != nil,
            known(String(value.prefix(2)))
        else { return false }
        let alphabet = Array("0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ")
        var sum = 0
        for (index, character) in value.dropLast().enumerated() {
            guard let digit = alphabet.firstIndex(of: character) else { return false }
            let product = digit * (index.isMultiple(of: 2) ? 1 : 2)
            sum += product / alphabet.count + product % alphabet.count
        }
        return value.last == alphabet[(alphabet.count - sum % alphabet.count) % alphabet.count]
    }

    static func validUIN(_ number: String) -> Bool {
        let value = number.trimmed.uppercased()
        let shape = "^[0-9]{2}[0-9A-Z]{13}$"
        return value.count == 15 && value.range(of: shape, options: .regularExpression) != nil
            && known(String(value.prefix(2)))
    }

    static func validPAN(_ number: String) -> Bool {
        let value = number.trimmed.uppercased()
        return value.range(of: "^[A-Z]{5}[0-9]{4}[A-Z]$", options: .regularExpression) != nil
    }

    static func validPhone(_ number: String) -> Bool {
        let digits = number.filter(\.isNumber)
        return (10...15).contains(digits.count)
    }

    static func parseCreditLimitPaise(_ raw: String) -> Int64? {
        let cleaned = raw.trimmed.replacingOccurrences(of: ",", with: "")
        if cleaned.isEmpty { return 0 }
        guard let decimal = Decimal(string: cleaned, locale: Locale(identifier: "en_US_POSIX")),
            decimal >= 0, decimal <= Decimal(100_000_000)
        else { return nil }
        var scaled = decimal * Decimal(100)
        var rounded = Decimal()
        NSDecimalRound(&rounded, &scaled, 0, .plain)
        guard rounded == scaled else { return nil }
        return NSDecimalNumber(decimal: rounded).int64Value
    }
}
