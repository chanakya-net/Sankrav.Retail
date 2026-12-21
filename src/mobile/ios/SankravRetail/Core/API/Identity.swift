import CryptoKit
import Foundation
import Security

enum OwnerIntent: Codable {
    case signIn
    case firstShop(UUID)
    case select(UUID, UUID)
    case create(UUID, FirstShop)

    func accepts(_ user: UUID) -> Bool {
        switch self {
        case .signIn: true
        case .firstShop(let expected), .select(let expected, _), .create(let expected, _): user == expected
        }
    }

    var isFirstShop: Bool {
        switch self {
        case .firstShop: true
        default: false
        }
    }
}

private struct PendingLogin: Codable {
    let attempt: String
    let installationId: UUID
    let verifier: String
    let expires: Date
    let owner: OwnerIntent?
}

private struct AppStart: Encodable {
    let channel = "ios"
    let installationId: UUID
    let challenge: String
    let requireMfa: Bool
    let forceFresh: Bool
}

private struct AppStarted: Decodable {
    let attempt: String
    let signInUrl: String
    let expiresAt: Date
}

private struct AppComplete: Encodable {
    let attempt: String
    let returnCode: String
    let verifier: String
    let installationId: UUID
}

private struct Completion: Decodable {
    let outcome: String
    let session: SignedInResponse?
}

enum AccountArrival {
    case guideFirstShop(URL)
    case signedIn(Account, OwnerIntent?)
    case guidance(String)
}

enum RetailLinks {
    static var origin: String? {
        guard let endpoint = Bundle.main.object(forInfoDictionaryKey: "MerchantAPIURL") as? String,
            let url = MerchantHTTP.origin(endpoint), url.scheme == "https", url.path == "/api"
        else { return nil }
        return String(url.absoluteString.dropLast(4))
    }

    static func token(_ text: String) -> Bool {
        text.utf8.count == 43
            && text.allSatisfy {
                $0.isASCII && ($0.isLetter || $0.isNumber || $0 == "-" || $0 == "_")
            }
    }

    static func code(_ url: URL) -> String? {
        guard let origin, let code = url.fragment, token(code),
            url.absoluteString == origin + "/app-return/ios#" + code
        else { return nil }
        return code
    }
}

extension MerchantSession {
    func accountPortal() async throws -> URL {
        struct Bootstrap: Decodable {
            let accountPortal: URL
        }
        let portal = try await transport.send(.get("identity/bootstrap")).validated().decode(Bootstrap.self)
            .accountPortal
        guard portal.scheme == "https", portal.host != nil, portal.user == nil, portal.password == nil,
            portal.query == nil, portal.fragment == nil, ["", "/"].contains(portal.path)
        else { throw MerchantFailure.invalidResponse }
        return portal
    }

    func cancelLogin(matching presentation: URL? = nil) async throws {
        if let presentation {
            guard let pending = try vault.load(PendingLogin.self, from: .accountLogin),
                presentation.query == "attempt=" + pending.attempt
            else { return }
        }
        try vault.replace(nil, for: .accountLogin)
        try await releaseSetup()
    }

    func beginLogin(_ owner: OwnerIntent?) async throws -> URL {
        let expected = generation
        let continuing = owner?.isFirstShop == true
        if !continuing {
            try await cancelLogin()
            await flushSignOuts()
        }
        guard let origin = RetailLinks.origin else { throw MerchantFailure.unconfigured }
        let id = try vault.load(UUID.self, from: .accountDevice) ?? UUID()
        try vault.save(id, for: .accountDevice)
        var bytes = [UInt8](repeating: 0, count: 32)
        guard SecRandomCopyBytes(kSecRandomDefault, bytes.count, &bytes) == errSecSuccess else {
            throw MerchantFailure.storage
        }
        let verifier = encode(Data(bytes))
        let fresh = try vault.read(.signedOut) != nil || vault.read(.revocations) != nil
        let start = AppStart(
            installationId: id,
            challenge: encode(Data(SHA256.hash(data: Data(verifier.utf8)))),
            requireMfa: try owner != nil || vault.read(.accountMFA) != nil,
            forceFresh: !continuing && (fresh || owner != nil)
        )
        let request = try Request.post("identity/app/start", start)
        let deadline = Date().addingTimeInterval(300)
        let result = try await transport.send(request).validated().decode(AppStarted.self)
        guard generation == expected, RetailLinks.token(result.attempt),
            result.signInUrl == origin + "/app-sign-in?attempt=" + result.attempt,
            let url = URL(string: result.signInUrl), result.expiresAt > .now
        else { throw MerchantFailure.invalidResponse }
        let pending = PendingLogin(
            attempt: result.attempt,
            installationId: id,
            verifier: verifier,
            expires: min(deadline, result.expiresAt),
            owner: owner
        )
        try vault.save(pending, for: .accountLogin)
        return url
    }

    func finishLogin(_ url: URL) async throws -> AccountArrival? {
        guard let code = RetailLinks.code(url),
            let pending = try vault.load(PendingLogin.self, from: .accountLogin)
        else { return nil }
        let digest = Data(SHA256.hash(data: Data(code.utf8)))
        guard try vault.read(.accountReturn) != digest else { return nil }
        try vault.replace(digest, for: .accountReturn)
        try vault.replace(nil, for: .accountLogin)
        do {
            let arrival = try await complete(pending, code: code)
            if pending.owner?.isFirstShop == true { try await releaseSetup() }
            return arrival
        } catch {
            try await releaseSetup()
            throw error
        }
    }

    private func complete(_ pending: PendingLogin, code: String) async throws -> AccountArrival {
        guard pending.expires > .now, try vault.load(UUID.self, from: .accountDevice) == pending.installationId else {
            return .guidance("account_restart")
        }
        let expected = generation
        let body = AppComplete(
            attempt: pending.attempt,
            returnCode: code,
            verifier: pending.verifier,
            installationId: pending.installationId
        )
        let request = try Request.post("identity/app/complete", body)
        let result = try await transport.send(request).validated().decode(Completion.self)
        guard expected == generation, pending.expires > .now else {
            if let session = result.session { try await discard(session) }
            return .guidance("account_restart")
        }
        switch result.outcome {
        case "signed-in":
            guard let session = result.session else { throw MerchantFailure.invalidResponse }
            return try await accept(session, owner: pending.owner)
        case "restart": return .guidance("account_restart")
        case "email-needed": return .guidance("account_email")
        case "second-factor-needed": return .guidance("account_mfa")
        case "unavailable": return .guidance("account_unavailable")
        case "access-denied": return .guidance("access_denied")
        default: throw MerchantFailure.invalidResponse
        }
    }

    private func accept(_ result: SignedInResponse, owner: OwnerIntent?) async throws -> AccountArrival {
        guard owner?.accepts(result.user.id) != false else {
            try await discard(result)
            return .guidance("access_denied")
        }
        if owner?.isFirstShop == true {
            guard result.ownerVerified == true else {
                try await discard(result)
                return .guidance("access_denied")
            }
            let account = try await admit(result)
            try await releaseSetup(replacement: account.sessionID)
            return .signedIn(account, nil)
        }
        if result.shops.isEmpty && result.activeShopId == nil && result.ownerVerified != true {
            guard owner == nil else {
                try await discard(result)
                return .guidance("access_denied")
            }
            try holdForSetup(result)
            return try await .guideFirstShop(beginLogin(.firstShop(result.user.id)))
        }
        return try await .signedIn(admit(result), owner)
    }

    private func encode(_ data: Data) -> String {
        data.base64EncodedString().replacingOccurrences(of: "+", with: "-")
            .replacingOccurrences(of: "/", with: "_").replacingOccurrences(of: "=", with: "")
    }
}
