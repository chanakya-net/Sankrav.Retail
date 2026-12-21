import CryptoKit
import Foundation

struct RefreshCredential: Codable, Equatable {
    let userID: UUID
    let sessionID: UUID
    let secret: String
    let expires: Date
    var shopID: UUID?
}

enum StoredSession: Codable, Equatable {
    case pending
    case ready(RefreshCredential)
}

struct CurrentSession: Sendable {
    var account: Account
    var credential: RefreshCredential
    var token: String
    var expires: Date
}

private struct Revocation: Codable, Equatable {
    let digest: String
    let expires: Date
    var replacedBySessionId: UUID?

    static func hash(_ secret: String) -> String {
        Data(SHA256.hash(data: Data(secret.utf8))).base64EncodedString()
            .replacingOccurrences(of: "+", with: "-").replacingOccurrences(of: "/", with: "_")
            .replacingOccurrences(of: "=", with: "")
    }
}

actor MerchantSession {
    let transport: any MerchantTransport
    let vault: any SecureVault
    private var active: CurrentSession?
    private(set) var generation = UUID()
    private var flushing = false
    private var rotation: Task<Account, Error>?

    init(transport: any MerchantTransport, vault: any SecureVault) {
        self.transport = transport
        self.vault = vault
    }

    func restore() async throws -> Account? {
        if let rotation { return try await rotation.value }
        if let current = active { return current.account }
        if try vault.read(.accountMFA) != nil { throw MerchantFailure.secondFactor }
        guard try vault.read(.signedOut) == nil else { return nil }
        guard let stored = try vault.load(StoredSession.self, from: .session) else { return nil }
        guard case .ready(let credential) = stored, credential.expires > .now else {
            try clear()
            throw MerchantFailure.expired
        }
        return try await rotate(credential)
    }

    func signOut() async throws {
        let credential = active?.credential
        var cleanupFailed = false
        do {
            if let credential {
                try queue(Revocation(digest: Revocation.hash(credential.secret), expires: credential.expires))
            }
            try vault.save(true, for: .signedOut)
            try vault.replace(nil, for: .accountLogin)
            try vault.replace(nil, for: .accountMFA)
            try clear()
        } catch {
            cleanupFailed = true
            generation = UUID()
            rotation = nil
            active = nil
            try? vault.save(StoredSession.pending, for: .session)
            try? vault.save(true, for: .signedOut)
        }
        if cleanupFailed {
            if let credential { _ = await revoke(Revocation.hash(credential.secret)) }
            throw MerchantFailure.storage
        }
        await flushSignOuts()
    }

    // Never install a weak first-shop session. Keep only its revocation digest and expiry.
    // Terminating it before the guided browser return would also end the central session.
    func holdForSetup(_ response: SignedInResponse) throws {
        _ = try response.validated(at: .now)
        let item = Revocation(digest: Revocation.hash(response.refreshToken), expires: response.refreshTokenExpiresAt)
        try vault.save(item, for: .firstShopProof)
    }

    func releaseSetup(replacement: UUID? = nil) async throws {
        guard var item = try vault.load(Revocation.self, from: .firstShopProof) else { return }
        item.replacedBySessionId = replacement
        try queue(item)
        try vault.replace(nil, for: .firstShopProof)
        await flushSignOuts()
    }

    func discard(_ response: SignedInResponse) async throws {
        let digest = Revocation.hash(response.refreshToken)
        do {
            try queue(Revocation(digest: digest, expires: response.refreshTokenExpiresAt))
        } catch {
            if !(await revoke(digest)) { throw error }
            return
        }
        await flushSignOuts()
    }

    private func queue(_ item: Revocation) throws {
        var queue = try vault.load([Revocation].self, from: .revocations) ?? []
        queue.append(item)
        try vault.save(queue, for: .revocations)
    }

    func flushSignOuts() async {
        guard !flushing, let pending = try? vault.load([Revocation].self, from: .revocations) else { return }
        flushing = true
        defer { flushing = false }
        for item in pending {
            if item.expires > .now {
                guard await revoke(item.digest, replacement: item.replacedBySessionId) else { continue }
            }
            guard var queue = try? vault.load([Revocation].self, from: .revocations) else { return }
            queue.removeAll { $0 == item }
            if queue.isEmpty {
                try? vault.replace(nil, for: .revocations)
            } else {
                try? vault.save(queue, for: .revocations)
            }
        }
    }

    private func revoke(_ digest: String, replacement: UUID? = nil) async -> Bool {
        var body = ["refreshTokenHash": digest]
        body["replacedBySessionId"] = replacement?.uuidString
        guard let request = try? Request.post("auth/token/revoke", body),
            let response = try? await transport.send(request)
        else { return false }
        return (200...299).contains(response.status) || [400, 401, 404].contains(response.status)
    }

    func read(
        _ route: String,
        for account: Account,
        after: UUID? = nil,
        query: [URLQueryItem] = []
    ) async throws -> Response {
        let current = try await authorized(account)
        let epoch = generation
        let response = try await transport.send(.get(route, bearer: current.token, after: after, query: query))
        try await verifyResponse(for: account, epoch: epoch)
        if response.status != 401 { return try response.validated() }
        if active?.token == current.token {
            _ = try await rotate(current.credential)
        }
        let renewed = try await authorized(account)
        let retried = try await transport.send(.get(route, bearer: renewed.token, after: after, query: query))
        try await verifyResponse(for: account, epoch: epoch)
        return try validate(retried)
    }

    func dashboard(from: String, to: String, for account: Account) async throws -> DashboardOverviewDTO {
        let items = [URLQueryItem(name: "from", value: from), URLQueryItem(name: "to", value: to)]
        let result = try await read("dashboard", for: account, query: items).decode(DashboardOverviewDTO.self)
        guard result.startDate == from, result.endDate == to else { throw MerchantFailure.invalidResponse }
        return result
    }

    // A write may already be committed when the response fails. Recovery belongs to the operation.
    func post(
        _ route: String,
        _ payload: some Encodable & Sendable,
        for account: Account,
        beforeSend: () throws -> Void = {},
        onUnauthorized: () -> Void = {}
    ) async throws -> Response {
        let current = try await authorized(account)
        let request = try Request.post(route, payload, bearer: current.token)
        let epoch = generation
        try beforeSend()
        let response = try await transport.send(request)
        try await verifyResponse(for: account, epoch: epoch)
        if response.status == 401 { onUnauthorized() }
        return try validate(response)
    }

    func applyScope(_ scope: ScopeResponse, to account: Account) throws -> Account {
        try check(account)
        guard var current = active, scope.accessToken.headerSafe, scope.accessTokenExpiresAt > .now,
            scope.shops.validMemberships,
            scope.shops.contains(where: { $0.shopId == scope.activeShopId })
        else { throw MerchantFailure.invalidResponse }
        current.account.activeShopID = scope.activeShopId
        current.account.memberships = scope.shops
        current.credential.shopID = scope.activeShopId
        current.token = scope.accessToken
        current.expires = scope.accessTokenExpiresAt
        try vault.save(StoredSession.ready(current.credential), for: .session)
        active = current
        generation = UUID()
        return current.account
    }

    func check(_ account: Account) throws {
        guard let current = active, current.account.userID == account.userID,
            current.account.sessionID == account.sessionID, current.account.activeShopID == account.activeShopID,
            current.account.shop?.role == account.shop?.role
        else { throw MerchantFailure.superseded }
    }

    private func verifyResponse(for account: Account, epoch: UUID) async throws {
        if let rotation { _ = try await rotation.value }
        guard generation == epoch else { throw MerchantFailure.superseded }
        try check(account)
    }

    private func validate(_ response: Response) throws -> Response {
        if response.status == 401 {
            try clear()
            throw MerchantFailure.expired
        }
        return try response.validated()
    }

    private func authorized(_ account: Account) async throws -> CurrentSession {
        if let rotation { _ = try await rotation.value }
        try check(account)
        guard let current = active else { throw MerchantFailure.expired }
        if current.expires > Date().addingTimeInterval(30) { return current }
        _ = try await rotate(current.credential)
        try check(account)
        guard let renewed = active else { throw MerchantFailure.expired }
        return renewed
    }

    private func rotate(_ credential: RefreshCredential) async throws -> Account {
        if let rotation { return try await rotation.value }
        guard credential.expires > .now else {
            try clear()
            throw MerchantFailure.expired
        }
        let expected = generation
        try vault.save(StoredSession.pending, for: .session)
        let prior = active
        active = nil
        let task = Task { try await exchange(credential, expected: expected, prior: prior) }
        rotation = task
        defer {
            if generation == expected { rotation = nil }
        }
        return try await task.value
    }

    private func exchange(_ credential: RefreshCredential, expected: UUID, prior: CurrentSession?) async throws
        -> Account
    {
        struct Renewal: Encodable {
            let refreshToken: String
            let activeShopId: UUID?
        }
        let renewal = Renewal(refreshToken: credential.secret, activeShopId: credential.shopID)
        do {
            let request = try Request.post("auth/token/refresh", renewal)
            let response = try await transport.send(request).validated().decode(SignedInResponse.self)
            guard expected == generation else {
                // A logout can arrive while the predecessor is already consumed. Never install
                // or replay it. Revoke the validated late successor of the departing session.
                if response.sessionId == credential.sessionID, response.user.id == credential.userID,
                    response.refreshToken != credential.secret, response.refreshToken.headerSafe
                {
                    _ = await revoke(Revocation.hash(response.refreshToken))
                }
                throw MerchantFailure.superseded
            }
            return try install(response, replacing: credential)
        } catch MerchantFailure.rejected(403, "Account.SecondFactorNeeded", _, _) {
            guard generation == expected else { throw MerchantFailure.superseded }
            try queue(Revocation(digest: Revocation.hash(credential.secret), expires: credential.expires))
            try vault.save(true, for: .accountMFA)
            try vault.save(true, for: .signedOut)
            try clear()
            await flushSignOuts()
            throw MerchantFailure.secondFactor
        } catch MerchantFailure.rejected(503, "Account.AccessUnavailable", let retry, _) {
            guard generation == expected else { throw MerchantFailure.superseded }
            try vault.save(StoredSession.ready(credential), for: .session)
            active = prior
            throw MerchantFailure.rejected(status: 503, code: "Account.AccessUnavailable", retryAfter: retry)
        } catch {
            // Pending is retained. An absent successor can never be recovered by replaying the old secret.
            guard generation == expected else { throw MerchantFailure.superseded }
            throw MerchantFailure.expired
        }
    }

    func admit(_ response: SignedInResponse) async throws -> Account {
        let account = try response.validated(at: .now)
        let displaced = active?.credential
        if let old = displaced, old.sessionID != account.sessionID, old.secret != response.refreshToken {
            try queue(
                Revocation(
                    digest: Revocation.hash(old.secret),
                    expires: old.expires,
                    replacedBySessionId: account.sessionID
                )
            )
        }
        generation = UUID()
        rotation = nil
        let expected = generation
        let installed = try install(response, replacing: nil)
        if displaced != nil { await flushSignOuts() }
        guard generation == expected else { throw MerchantFailure.superseded }
        return installed
    }

    private func install(_ response: SignedInResponse, replacing prior: RefreshCredential?) throws -> Account {
        let account = try response.validated(at: .now)
        if let prior {
            guard prior.userID == account.userID, prior.sessionID == account.sessionID,
                prior.secret != response.refreshToken
            else { throw MerchantFailure.expired }
        }
        let credential = RefreshCredential(
            userID: account.userID,
            sessionID: account.sessionID,
            secret: response.refreshToken,
            expires: response.refreshTokenExpiresAt,
            shopID: account.activeShopID
        )
        try vault.save(StoredSession.ready(credential), for: .session)
        if prior == nil {
            try vault.replace(nil, for: .accountMFA)
            try vault.replace(nil, for: .signedOut)
        }
        active = CurrentSession(
            account: account,
            credential: credential,
            token: response.accessToken,
            expires: response.accessTokenExpiresAt
        )
        return account
    }

    private func clear() throws {
        generation = UUID()
        // Let the bounded exchange finish so it can revoke a late successor.
        rotation = nil
        active = nil
        try vault.replace(nil, for: .session)
    }
}
