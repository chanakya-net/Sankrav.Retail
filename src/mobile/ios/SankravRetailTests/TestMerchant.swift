import Foundation
import Synchronization
import XCTest

@testable import SankravRetail

final class TestVault: SecureVault {
    private let values = Mutex([VaultKey: Data]())
    private let failure = Mutex<VaultKey?>(nil)

    func failWrites(to key: VaultKey?) {
        failure.withLock { $0 = key }
    }

    func read(_ key: VaultKey) throws -> Data? {
        values.withLock { $0[key] }
    }

    func replace(_ data: Data?, for key: VaultKey) throws {
        if failure.withLock({ $0 }) == key { throw MerchantFailure.storage }
        values.withLock { $0[key] = data }
    }
}

enum TestTimeout: Error {
    case modelReady
    case pendingRequest
    case windowAppearance
}

actor TestMerchant: MerchantTransport {
    enum Delivery {
        case reply(Response)
        case dropped
        case delayed(Response)
    }

    private var queue: [Delivery] = []
    private var reads: [String: [Response]] = [:]

    func stubRead(_ path: String, _ responses: [Response]) {
        reads[path] = responses
    }
    private(set) var requests: [Request] = []
    private var pending: CheckedContinuation<Void, Never>?

    func add(_ replies: Delivery...) {
        queue += replies
    }

    func send(_ request: Request) async throws -> Response {
        requests.append(request)
        if request.body == nil, var entries = reads[request.route], !entries.isEmpty {
            let response = entries.removeFirst()
            reads[request.route] = entries
            return response
        }
        guard !queue.isEmpty else { throw MerchantFailure.invalidResponse }
        switch queue.removeFirst() {
        case .reply(let response): return response
        case .dropped: throw MerchantFailure.offline
        case .delayed(let response):
            await withCheckedContinuation { continuation in
                pending = continuation
            }
            return response
        }
    }

    func awaitPending() async throws {
        let deadline = ContinuousClock.now.advanced(by: .seconds(45))
        while pending == nil {
            guard ContinuousClock.now < deadline else { throw TestTimeout.pendingRequest }
            try await Task.sleep(for: .milliseconds(15))
        }
    }

    func complete() {
        pending?.resume()
        pending = nil
    }

    func writes(to route: String) -> Int {
        requests.filter { $0.route == route && $0.body != nil }.count
    }
}

struct TestDevice: Sendable {
    let api: TestMerchant
    let vault: TestVault
    let session: MerchantSession
    let user = UUID()
    let shop = UUID()
    let sessionID = UUID()
    let policyID = UUID()
    let accountID = UUID()
    let requestID = UUID()

    init() {
        let api = TestMerchant()
        let vault = TestVault()
        self.api = api
        self.vault = vault
        session = MerchantSession(transport: api, vault: vault)
    }

    var restarted: MerchantSession { MerchantSession(transport: api, vault: vault) }

    var memberships: String {
        #"[{"shopId":"\#(shop)","shopName":"Sample Store","role":"Owner"}]"#
    }

    var trialPath: String { "licensing/shops/\(shop)/trial".lowercased() }
    var trialKey: VaultKey { .trial(user, shop) }

    func reply(_ json: String, status: Int = 200) -> Response {
        Response(status: status, data: Data(json.utf8))
    }

    func dashboardFixture() throws -> String {
        let resource = Bundle(for: ContractTests.self)
            .url(forResource: "dashboard-v1", withExtension: "json", subdirectory: "fixtures")
        return try String(contentsOf: XCTUnwrap(resource), encoding: .utf8)
    }

    func stubWorkspace(paid: Bool = false) async throws {
        let base = "licensing/shops/\(shop.uuidString.lowercased())"
        let status =
            paid
            ? reply(String(decoding: subscription.data, as: UTF8.self).replacingOccurrences(of: "Trial", with: "Paid"))
            : subscription
        let trading = reply(
            """
            {"schemaVersion":1,"shopId":"\(shop)","enforced":true,
             "authorityVerifiedAt":"2026-01-01T00:00:00Z","validUntil":"2099-02-10T00:00:00Z"}
            """
        )
        let today = DashboardFormat.businessDay(.now, zone: try XCTUnwrap(TimeZone(identifier: "Asia/Kolkata")))
        let range = try XCTUnwrap(
            DashboardFormat.resolveRange(period: .last7, today: today, customFrom: nil, customTo: nil)
        )
        let fixture = try dashboardFixture()
            .replacingOccurrences(of: "2026-12-08", with: range.from)
            .replacingOccurrences(of: "2026-12-14", with: range.to)
        await api.stubRead(base + "/status", [status, status])
        await api.stubRead(base + "/trading-authority", [trading])
        await api.stubRead("dashboard", [reply(fixture)])
    }

    func login(ownsShop: Bool = true, secret: String = "initial") -> Response {
        let active = ownsShop ? "\"\(shop)\"" : "null"
        let shops = ownsShop ? memberships : "[]"
        return reply(
            """
            {"user":{"id":"\(user)"},"sessionId":"\(sessionID)","activeShopId":\(active),
            "shops":\(shops),"accessToken":"access-\(secret)","refreshToken":"refresh-\(secret)",
            "accessTokenExpiresAt":"2099-02-09T14:21:00.789013+00:00","refreshTokenExpiresAt":"2099-02-28T00:00:00Z"}
            """
        )
    }

    func authenticated(ownsShop: Bool = true) async throws -> Account {
        await api.add(.reply(login(ownsShop: ownsShop)))
        return try await session.fixtureAccount()
    }

    var switched: Response {
        reply(
            """
            {"accessToken":"scoped","accessTokenExpiresAt":"2099-02-09T14:21:00Z","activeShopId":"\(shop)","shops":\(memberships)}
            """
        )
    }

    var preview: TrialPreview {
        let policy = TrialPolicy(
            policyId: policyID,
            policyRevision: 2,
            termsVersion: "test-v1",
            memberCap: 4,
            accountTrialCap: 1,
            developmentFixture: true
        )
        return TrialPreview(
            shopId: shop,
            eligible: true,
            reason: nil,
            policy: policy,
            prospectiveEnd: Date(timeIntervalSince1970: 2_000_000_000),
            activeMembers: 1
        )
    }

    func receipt(_ status: String, key: UUID, reason: String? = nil) -> Response {
        let reasonField = reason.map { "\"\($0)\"" } ?? "null"
        return reply(
            """
            {"operationKey":"\(key)","status":"\(status)","reason":\(reasonField),
            "acceptedAt":"2027-02-10T00:00:00Z","endsAt":"2027-02-24T00:00:00Z"}
            """
        )
    }

    var subscription: Response {
        reply(
            """
            {"schemaVersion":1,"shopId":"\(shop)","state":"Active","evaluatedAt":"2027-02-11T00:00:00Z",
            "entitlementSynchronization":"Applied","synchronization":{"state":"Applied","delivery":"Acknowledged",
            "savedAccountRevision":1,"savedShopRevision":2,"appliedAccountRevision":1,"appliedShopRevision":2,
            "lastSynchronizedAt":"2027-02-10T00:00:15Z"},"term":{"basis":"Trial","state":"Active","evidenceState":"Complete",
            "startsAt":"2027-02-10T00:00:00Z","paidThrough":"2027-02-24T00:00:00Z","accessEndsAt":"2027-02-24T00:00:00Z"}}
            """
        )
    }

    var draft: ShopDraft {
        var shop = ShopDraft()
        shop.chooseRegistration(false)
        shop.name = "Sample Store"
        shop.city = "Bengaluru"
        shop.state = "Karnataka"
        shop.address = "Market road"
        shop.pincode = "560001"
        shop.stateCode = "29"
        return shop
    }
}

extension MerchantSession {
    func fixtureAccount() async throws -> Account {
        let request = try Request.post("identity/app/complete", [String: String]())
        return try await admit(transport.send(request).validated().decode(SignedInResponse.self))
    }
}
