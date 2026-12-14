import Foundation

enum IdentityStep: Equatable {
    case login
    case mail(EmailPurpose)
    case inbox(EmailPurpose)
    case phone(PhonePurpose)
    case code(PhonePurpose, PhoneChallenge)

    var title: String {
        switch self {
        case .login: "login_title"
        case .mail(.registration): "register_account"
        case .mail(.reset): "reset_password"
        case .inbox: "check_inbox"
        case .phone(.login): "phone_login"
        case .phone(.enrollment): "phone_signup"
        case .code: "verify_code"
        }
    }
}

struct IdentityForm: Equatable {
    var step = IdentityStep.login
    var identifier = ""
    var password = ""
    var email = ""
    var phone = ""
    var code = ""
    var firstName = ""
    var lastName = ""

    mutating func move(to destination: IdentityStep) {
        password = ""
        code = ""
        if step == .login, case .mail = destination, identifier.contains("@") { email = identifier }
        if case .inbox = step, destination == .login { identifier = email.trimmed }
        if step == .login, case .phone = destination, !identifier.contains("@") { phone = identifier }
        step = destination
    }

    var maskedEmail: String {
        let parts = email.trimmed.split(separator: "@")
        guard parts.count == 2 else { return "" }
        return String(parts[0].prefix(1)) + "•••@" + String(parts[1])
    }

    var validEmail: Bool {
        let parts = email.trimmed.split(separator: "@", omittingEmptySubsequences: false)
        return parts.count == 2 && !parts[0].isEmpty && !parts[1].isEmpty
            && !email.trimmed.contains(where: \.isWhitespace)
    }

    func confirmation(_ purpose: PhonePurpose, challenge: PhoneChallenge) throws -> PhoneConfirmation {
        guard (6...10).contains(code.trimmed.count), code.trimmed.allSatisfy({ $0.isASCII && $0.isNumber }),
            challenge.expiresAt > .now
        else { throw MerchantFailure.rejected(status: 400, code: "Auth.InvalidChallenge", retryAfter: nil) }
        if purpose == .enrollment && (firstName.nonempty == nil || lastName.nonempty == nil) {
            throw MerchantFailure.invalidInput
        }
        return PhoneConfirmation(
            challenge: challenge,
            code: code.trimmed,
            purpose: purpose,
            firstName: firstName.trimmed,
            lastName: lastName.trimmed
        )
    }
}
