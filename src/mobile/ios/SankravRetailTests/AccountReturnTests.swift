import CryptoKit
import Foundation
import XCTest

@testable import SankravRetail

@MainActor
final class AccountReturnTests: XCTestCase {
    private var attempt: String { String(repeating: "A", count: 43) }
    private var code: String { String(repeating: "B", count: 43) }

    private func started(_ handle: String, url: String) -> String {
        """
        {"attempt":"\(handle)","expiresAt":"2099-02-10T00:00:00Z","signInUrl":"\(url)"}
        """
    }

    private func setup(_ owner: OwnerIntent? = .signIn) async throws -> (TestDevice, URL) {
        let device = TestDevice()
        let origin = try XCTUnwrap(RetailLinks.origin)
        let start = origin + "/app-sign-in?attempt=" + attempt
        let reply = device.reply(started(attempt, url: start))
        await device.api.add(.reply(reply))
        let url = try await device.session.beginLogin(owner)
        XCTAssertEqual(url.absoluteString, start)
        return (device, try XCTUnwrap(URL(string: origin + "/app-return/ios#" + code)))
    }

    private func stagedFirstSignIn() async throws -> (TestDevice, URL, String) {
        let (device, first) = try await setup(nil)
        let origin = try XCTUnwrap(RetailLinks.origin)
        let handle = String(repeating: "D", count: 43)
        let start = origin + "/app-sign-in?attempt=" + handle
        let weak = String(decoding: device.login(ownsShop: false).data, as: UTF8.self)
            .replacingOccurrences(of: "{\"user\"", with: "{\"ownerVerified\":false,\"user\"")
        await device.api.add(
            .reply(device.reply(#"{"outcome":"signed-in","session":\#(weak)}"#)),
            .reply(device.reply(started(handle, url: start)))
        )
        return (device, first, start)
    }

    private func finishWeakFirstSignIn() async throws -> (TestDevice, URL) {
        let origin = try XCTUnwrap(RetailLinks.origin)
        let (device, first, start) = try await stagedFirstSignIn()
        guard case .guideFirstShop(let url) = try await device.session.finishLogin(first) else {
            throw MerchantFailure.invalidResponse
        }
        XCTAssertEqual(url.absoluteString, start)
        let duplicate = try await device.session.finishLogin(first)
        XCTAssertNil(duplicate)
        XCTAssertNil(try device.vault.read(.session))
        let calls = await device.api.requests
        XCTAssertEqual(calls.map(\.route), ["identity/app/start", "identity/app/complete", "identity/app/start"])
        let guided = try XCTUnwrap(JSONSerialization.jsonObject(with: XCTUnwrap(calls.last?.body)) as? [String: Any])
        XCTAssertEqual(guided["forceFresh"] as? Bool, false)
        XCTAssertEqual(guided["requireMfa"] as? Bool, true)
        let code = String(repeating: "C", count: 43)
        return (device, try XCTUnwrap(URL(string: origin + "/app-return/ios#" + code)))
    }

    func testStrongSameUserCanOpenFirstShopAfterRestartWithoutAutomaticSubmission() async throws {
        let (device, url) = try await finishWeakFirstSignIn()
        let cold = device.restarted
        let restored = try await cold.restore()
        XCTAssertNil(restored)
        let sessionID = UUID()
        let strong = String(decoding: device.login(ownsShop: false, secret: "strong").data, as: UTF8.self)
            .replacingOccurrences(of: "{\"user\"", with: "{\"ownerVerified\":true,\"user\"")
            .replacingOccurrences(of: device.sessionID.uuidString, with: sessionID.uuidString)
        await device.api.add(
            .reply(device.reply(#"{"outcome":"signed-in","session":\#(strong)}"#)),
            .reply(device.reply("", status: 204))
        )
        let model = RetailModel(session: cold)
        model.returned(url)
        model.start()
        try await model.awaitReady()
        XCTAssertEqual(model.destination, .shop)
        XCTAssertEqual(model.account?.userID, device.user)
        let calls = await device.api.requests
        XCTAssertEqual(calls.suffix(2).map(\.route), ["identity/app/complete", "auth/token/revoke"])
        let revoke = try JSONDecoder().decode([String: String].self, from: XCTUnwrap(calls.last?.body))
        XCTAssertEqual(revoke["replacedBySessionId"], sessionID.uuidString)
    }

    func testWeakOrMismatchedFirstShopReturnNeverLoopsOrPublishesASession() async throws {
        for wrongUser in [true, false] {
            let (device, url) = try await finishWeakFirstSignIn()
            let account = wrongUser ? TestDevice() : device
            let result = String(decoding: account.login(ownsShop: false, secret: "second").data, as: UTF8.self)
                .replacingOccurrences(of: "{\"user\"", with: "{\"ownerVerified\":\(wrongUser),\"user\"")
            await device.api.add(
                .reply(device.reply(#"{"outcome":"signed-in","session":\#(result)}"#)),
                .reply(device.reply("", status: 204)),
                .reply(device.reply("", status: 204))
            )
            guard case .guidance("access_denied") = try await device.session.finishLogin(url) else {
                return XCTFail("The first-shop attempt did not stop")
            }
            XCTAssertNil(try device.vault.read(.session))
            let count = await device.api.writes(to: "identity/app/start")
            XCTAssertEqual(count, 2)
        }
    }

    func testReturnRequiresTheRegisteredHTTPSOriginWithoutAPort() throws {
        let origin = try XCTUnwrap(RetailLinks.origin)
        let host = try XCTUnwrap(URL(string: origin)?.host)
        XCTAssertEqual(origin, "https://" + host)
        let registered = try XCTUnwrap(URL(string: origin + "/app-return/ios#" + code))
        let otherPort = try XCTUnwrap(URL(string: origin + ":8443/app-return/ios#" + code))
        XCTAssertEqual(RetailLinks.code(registered), code)
        XCTAssertNil(RetailLinks.code(otherPort))
    }

    func testReturnAfterRestartUsesBoundProofAndCannotBeDeliveredTwice() async throws {
        let (device, url) = try await setup()
        let login = String(decoding: device.login().data, as: UTF8.self)
        await device.api.add(.reply(device.reply(#"{"outcome":"signed-in","session":\#(login)}"#)))
        let cold = device.restarted
        let wrongHost = try XCTUnwrap(URL(string: "https://elsewhere.test/app-return/ios#" + code))
        let unsolicited = try await cold.finishLogin(wrongHost)
        XCTAssertNil(unsolicited)
        guard case .signedIn(let account, _) = try await cold.finishLogin(url) else {
            return XCTFail("Missing session")
        }
        XCTAssertEqual(account.userID, device.user)
        let duplicate = try await cold.finishLogin(url)
        XCTAssertNil(duplicate)
        let calls = await device.api.requests
        XCTAssertEqual(calls.map(\.route), ["identity/app/start", "identity/app/complete"])
        let start = try XCTUnwrap(JSONSerialization.jsonObject(with: XCTUnwrap(calls.first?.body)) as? [String: Any])
        let body = try JSONDecoder().decode([String: String].self, from: XCTUnwrap(calls.last?.body))
        let verifier = try XCTUnwrap(body["verifier"])
        let digest = Data(SHA256.hash(data: Data(verifier.utf8))).base64EncodedString()
            .replacingOccurrences(of: "+", with: "-").replacingOccurrences(of: "/", with: "_")
            .replacingOccurrences(of: "=", with: "")
        XCTAssertTrue(start["challenge"] as? String == digest)
        XCTAssertEqual(start["requireMfa"] as? Bool, true)
        XCTAssertTrue(start["installationId"] as? String == body["installationId"])
        XCTAssertTrue(body["returnCode"] == code)
        XCTAssertNil(try device.vault.read(.accountLogin))
    }

    func testWrongOwnerIsNeverInstalledAndRevocationSurvivesRestart() async throws {
        let (device, url) = try await setup(.select(UUID(), UUID()))
        let login = String(decoding: device.login().data, as: UTF8.self)
        await device.api.add(.reply(device.reply(#"{"outcome":"signed-in","session":\#(login)}"#)), .dropped)
        guard case .guidance(let message) = try await device.session.finishLogin(url) else {
            return XCTFail("Missing denial")
        }
        XCTAssertEqual(message, "access_denied")
        XCTAssertNil(try device.vault.read(.session))
        XCTAssertNotNil(try device.vault.read(.revocations))
        await device.api.add(.reply(device.reply("", status: 204)))
        await device.restarted.flushSignOuts()
        XCTAssertNil(try device.vault.read(.revocations))
        let calls = await device.api.requests.filter { $0.route == "auth/token/revoke" }
        XCTAssertEqual(calls.count, 2)
        let expected = Data(SHA256.hash(data: Data("refresh-initial".utf8))).base64EncodedString()
            .replacingOccurrences(of: "+", with: "-").replacingOccurrences(of: "/", with: "_")
            .replacingOccurrences(of: "=", with: "")
        for call in calls {
            let body = try JSONDecoder().decode([String: String].self, from: XCTUnwrap(call.body))
            XCTAssertTrue(body == ["refreshTokenHash": expected])
        }
    }

    func testCancellationAndGuidanceNeverCreateSession() async throws {
        let outcomes = [
            "email-needed": "account_email", "second-factor-needed": "account_mfa", "restart": "account_restart",
            "access-denied": "access_denied", "unavailable": "account_unavailable",
        ]
        for (outcome, guidance) in outcomes {
            let (device, url) = try await setup()
            await device.api.add(.reply(device.reply(#"{"outcome":"\#(outcome)"}"#)))
            guard case .guidance(let message) = try await device.session.finishLogin(url) else {
                return XCTFail("Missing guidance")
            }
            XCTAssertEqual(message, guidance)
            XCTAssertNil(try device.vault.read(.session))
        }
        let (device, url) = try await setup()
        try await device.session.cancelLogin()
        let canceled = try await device.session.finishLogin(url)
        XCTAssertNil(canceled)
        let count = await device.api.writes(to: "identity/app/complete")
        XCTAssertEqual(count, 0)
    }
    func testStrongerSessionReplacesTheOldOneAndRevocationRetriesWithTheNewSessionID() async throws {
        let device = TestDevice()
        _ = try await device.authenticated()
        let next = TestDevice()
        let replacement = try next.login(secret: "strong").decode(SignedInResponse.self)
        await device.api.add(.dropped)
        let active = try await device.session.admit(replacement)
        XCTAssertEqual(active.sessionID, replacement.sessionId)
        XCTAssertNotNil(try device.vault.read(.revocations))
        await device.api.add(.reply(device.reply("", status: 204)))
        await device.restarted.flushSignOuts()
        XCTAssertNil(try device.vault.read(.revocations))
        let calls = await device.api.requests.filter { $0.route == "auth/token/revoke" }
        XCTAssertEqual(calls.count, 2)
        for call in calls {
            let body = try JSONDecoder().decode([String: String].self, from: XCTUnwrap(call.body))
            XCTAssertEqual(body["replacedBySessionId"], replacement.sessionId.uuidString)
            XCTAssertEqual(Set(body.keys), ["replacedBySessionId", "refreshTokenHash"])
        }
    }

    func testUnavailableRegistrationLeavesNoAttemptAndRetryCanRequestEmailVerification() async throws {
        let device = TestDevice()
        let browser = StubAccountBrowser([.started])
        let model = RetailModel(session: device.session, browser: browser)
        model.start()
        try await model.awaitReady()
        model.changeActivity(active: true)
        await device.api.add(.reply(device.reply(#"{"code":"Account.AccessUnavailable"}"#, status: 503)))
        model.login()
        try await model.awaitReady()
        XCTAssertEqual(model.notice, "account_unavailable")
        XCTAssertTrue(browser.presentations.isEmpty)
        XCTAssertNil(try device.vault.read(.accountLogin))
        let origin = try XCTUnwrap(RetailLinks.origin)
        let start = origin + "/app-sign-in?attempt=" + attempt
        let reply = device.reply(started(attempt, url: start))
        await device.api.add(.reply(reply), .reply(device.reply(#"{"outcome":"email-needed"}"#)))
        model.login()
        try await model.awaitReady()
        XCTAssertEqual(browser.presentations, [start])
        let callback = try XCTUnwrap(browser.callbacks.first)
        callback(URL(string: origin + "/app-return/ios#" + code))
        try await model.awaitReady()
        XCTAssertEqual(model.notice, "account_email")
        XCTAssertNil(try device.vault.read(.session))
        let routes = await device.api.requests.map(\.route)
        XCTAssertEqual(routes, ["identity/app/start", "identity/app/start", "identity/app/complete"])
    }

    func testStartupOutageRetriesRefreshInsteadOfOpeningTheBrowser() async throws {
        let device = TestDevice()
        _ = try await device.authenticated(ownsShop: false)
        let model = RetailModel(session: device.restarted)
        await device.api.add(.reply(device.reply(#"{"code":"Account.AccessUnavailable"}"#, status: 503)))
        model.start()
        try await model.awaitReady()
        XCTAssertEqual(model.notice, "account_unavailable")
        await device.api.add(.reply(device.login(ownsShop: false, secret: "next")))
        model.login()
        try await model.awaitReady()
        XCTAssertEqual(model.destination, .shop)
        let calls = await device.api.requests.map(\.route)
        XCTAssertEqual(calls.suffix(2), ["auth/token/refresh", "auth/token/refresh"])
    }

    func testPromotionOnRefreshRevokesWeakSessionAndRequiresGuidedSignIn() async throws {
        let device = TestDevice()
        _ = try await device.authenticated()
        let model = RetailModel(session: device.restarted)
        await device.api.add(
            .reply(device.reply(#"{"code":"Account.SecondFactorNeeded"}"#, status: 403)),
            .reply(device.reply("", status: 204))
        )
        model.start()
        try await model.awaitReady()
        XCTAssertEqual(model.destination, .identity)
        XCTAssertEqual(model.notice, "account_mfa")
        XCTAssertNil(try device.vault.read(.session))
        let origin = try XCTUnwrap(RetailLinks.origin)
        let start = origin + "/app-sign-in?attempt=" + attempt
        await device.api.add(.reply(device.reply(started(attempt, url: start))))
        _ = try await device.restarted.beginLogin(nil)
        let calls = await device.api.requests
        XCTAssertEqual(calls.suffix(2).map(\.route), ["auth/token/revoke", "identity/app/start"])
        let body = try XCTUnwrap(JSONSerialization.jsonObject(with: XCTUnwrap(calls.last?.body)) as? [String: Any])
        XCTAssertEqual(body["requireMfa"] as? Bool, true)
    }

    func testColdReturnDefersUntilForegroundAndWindowThenStartsExactlyOnce() async throws {
        let (device, first, start) = try await stagedFirstSignIn()
        let browser = StubAccountBrowser([.deferred, .started])
        let model = RetailModel(session: device.restarted, browser: browser)
        model.returned(first)
        model.start()
        try await model.awaitReady()
        XCTAssertTrue(browser.presentations.isEmpty)
        model.changeActivity(active: true)
        try await model.awaitReady()
        XCTAssertNil(model.notice)
        XCTAssertNotNil(try device.vault.read(.accountLogin))
        model.resumeBrowser()
        try await model.awaitReady()
        model.changeActivity(active: false)
        model.changeActivity(active: true)
        try await model.awaitReady()
        XCTAssertEqual(browser.presentations, [start, start])
        XCTAssertNotNil(try device.vault.read(.firstShopProof))
        XCTAssertNil(try device.vault.read(.session))
    }

    func testFailedPresentationCancelsHeldProofAndDoesNotReopen() async throws {
        let (device, first, _) = try await stagedFirstSignIn()
        await device.api.add(.reply(device.reply("", status: 204)))
        let browser = StubAccountBrowser([.refused, .refused])
        let model = RetailModel(session: device.session, browser: browser)
        model.changeActivity(active: true)
        model.returned(first)
        model.start()
        try await model.awaitReady()
        model.resumeBrowser()
        try await model.awaitReady()
        XCTAssertEqual(model.notice, "account_unavailable")
        XCTAssertEqual(browser.presentations.count, 2)
        XCTAssertNil(try device.vault.read(.accountLogin))
        XCTAssertNil(try device.vault.read(.firstShopProof))
        let count = await device.api.writes(to: "auth/token/revoke")
        XCTAssertEqual(count, 1)
    }

    func testDismissalRetryIgnoresOldCallbackAndNewLoginInvalidatesDeferredURL() async throws {
        let (device, first, start) = try await stagedFirstSignIn()
        let browser = StubAccountBrowser([.refused, .started, .started])
        let model = RetailModel(session: device.session, browser: browser)
        model.changeActivity(active: true)
        model.returned(first)
        model.start()
        try await model.awaitReady()
        XCTAssertEqual(browser.presentations, [start, start])
        XCTAssertNotNil(try device.vault.read(.accountLogin))
        let replacement = String(repeating: "F", count: 43)
        let url = try XCTUnwrap(RetailLinks.origin) + "/app-sign-in?attempt=" + replacement
        await device.api.add(
            .reply(device.reply("", status: 204)),
            .reply(device.reply(started(replacement, url: url)))
        )
        model.login()
        try await model.awaitReady()
        browser.callbacks.first?(nil)
        model.changeActivity(active: true)
        try await model.awaitReady()
        XCTAssertEqual(browser.presentations, [start, start, url])
        XCTAssertNotNil(try device.vault.read(.accountLogin))
        XCTAssertNil(try device.vault.read(.firstShopProof))
    }

    func testResetClearsDeferredPresentation() async throws {
        let (device, first, _) = try await stagedFirstSignIn()
        let browser = StubAccountBrowser([.started])
        let model = RetailModel(session: device.session, browser: browser)
        model.returned(first)
        model.start()
        try await model.awaitReady()
        // Reset after activation schedules a task, before the task can present the old URL.
        model.changeActivity(active: true)
        model.expireSessionFromWorkspace()
        try await model.awaitReady()
        model.resumeBrowser()
        try await model.awaitReady()
        XCTAssertTrue(browser.presentations.isEmpty)
    }
}

@MainActor
private final class StubAccountBrowser: AccountPresenting {
    private var outcomes: [BrowserPresentation]
    var presentations: [String] = []
    var callbacks: [@MainActor (URL?) -> Void] = []

    init(_ outcomes: [BrowserPresentation]) {
        self.outcomes = outcomes
    }

    func present(_ url: URL, completion: @escaping @MainActor (URL?) -> Void) -> BrowserPresentation {
        presentations.append(url.absoluteString)
        callbacks.append(completion)
        return outcomes.isEmpty ? .refused : outcomes.removeFirst()
    }

    func cancel() {}
}
