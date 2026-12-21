import CryptoKit
import Foundation
import XCTest

@testable import SankravRetail

@MainActor
final class AccountReturnTests: XCTestCase {
    private var attempt: String { String(repeating: "A", count: 43) }
    private var code: String { String(repeating: "B", count: 43) }

    private func setup(_ owner: OwnerIntent = .signIn) async throws -> (TestDevice, URL) {
        let device = TestDevice()
        let origin = try XCTUnwrap(RetailLinks.origin)
        let start = origin + "/app-sign-in?attempt=" + attempt
        let reply = device.reply(
            """
            {"attempt":"\(attempt)","expiresAt":"2099-02-10T00:00:00Z","signInUrl":"\(start)"}
            """
        )
        await device.api.add(.reply(reply))
        let url = try await device.session.beginLogin(owner)
        XCTAssertEqual(url.absoluteString, start)
        return (device, try XCTUnwrap(URL(string: origin + "/app-return/ios#" + code)))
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
}
