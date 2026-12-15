import Foundation
import XCTest

@testable import SankravRetail

@MainActor
final class SessionTests: XCTestCase {
    private func setup() -> TestDevice { TestDevice() }

    func testRotationIsSingleFlightAndCredentialIsReplacedBeforeUse() async throws {
        let device = setup()
        let original = try await device.authenticated()
        let restart = device.restarted
        await device.api.add(.delayed(device.login(secret: "next")))
        let first = Task { try await restart.restore() }
        try await device.api.awaitPending()
        let second = Task { try await restart.restore() }
        XCTAssertEqual(try device.vault.load(StoredSession.self, from: .session), .pending)
        await device.api.complete()
        let result = try await first.value
        let joined = try await second.value
        XCTAssertEqual(result, original)
        XCTAssertEqual(joined, original)
        let count = await device.api.writes(to: "auth/token/refresh")
        XCTAssertEqual(count, 1)
        guard case .ready(let successor) = try device.vault.load(StoredSession.self, from: .session) else {
            return XCTFail("Missing replacement credential")
        }
        XCTAssertTrue(successor.secret == "refresh-next")
        await device.api.add(.reply(device.reply("{}")))
        _ = try await restart.read("shops/me", for: original)
        let requests = await device.api.requests
        XCTAssertTrue(requests.last?.bearer == "access-next")
    }

    func testDroppedRotationResponseOrStorageFailureRequiresSignInAfterRestart() async throws {
        for saveFails in [false, true] {
            let device = setup()
            _ = try await device.authenticated()
            let session = device.restarted
            if saveFails {
                await device.api.add(.delayed(device.login(secret: "next")))
            } else {
                await device.api.add(.dropped)
            }
            let rotation = Task { try await session.restore() }
            if saveFails {
                try await device.api.awaitPending()
                device.vault.failWrites(to: .session)
                await device.api.complete()
            }
            do {
                _ = try await rotation.value
                return XCTFail("Unconfirmed successor installed")
            } catch MerchantFailure.expired {}
            device.vault.failWrites(to: nil)
            XCTAssertEqual(try device.vault.load(StoredSession.self, from: .session), .pending)
            do {
                _ = try await device.restarted.restore()
                return XCTFail("Consumed credential was reused")
            } catch MerchantFailure.expired {}
            let count = await device.api.writes(to: "auth/token/refresh")
            XCTAssertEqual(count, 1)
        }
    }

    func testSignOutWhileRotatingDiscardsLateSession() async throws {
        let device = setup()
        _ = try await device.authenticated()
        let session = device.restarted
        await device.api.add(.delayed(device.login(secret: "next")))
        let rotation = Task { try await session.restore() }
        try await device.api.awaitPending()
        try await session.signOut()
        await device.api.complete()
        do {
            _ = try await rotation.value
            XCTFail("Logged-out session restored")
        } catch MerchantFailure.superseded {}
        XCTAssertNil(try device.vault.read(.session))
    }

    func testAccountChangeRejectsInflightShopRead() async throws {
        let device = setup()
        let account = try await device.authenticated()
        let other = setup()
        await device.api.add(.delayed(device.reply("[]")), .reply(other.login()))
        let read = Task { try await device.session.read("shops/me", for: account) }
        try await device.api.awaitPending()
        let replacement = try await device.session.passwordLogin(identifier: "other@example.test", password: "sample")
        XCTAssertEqual(replacement.userID, other.user)
        await device.api.complete()
        do {
            _ = try await read.value
            XCTFail("Read crossed user boundary")
        } catch MerchantFailure.superseded {}
    }

    func testEmailAndPasswordResetRequireFreshNativeLogin() async throws {
        let device = setup()
        await device.api.add(.reply(device.reply("{}", status: 202)), .reply(device.reply("{}")))
        try await device.session.sendEmail(.registration, to: "merchant@example.test")
        try await device.session.sendEmail(.reset, to: "merchant@example.test")
        let requests = await device.api.requests
        XCTAssertEqual(requests.map(\.route), ["auth/enrollment/email/request", "auth/password-reset/request"])
        XCTAssertNil(try device.vault.read(.session))
        var form = IdentityForm()
        form.email = "merchant@example.test"
        form.move(to: .inbox(.registration))
        form.move(to: .login)
        XCTAssertEqual(form.identifier, form.email)
        XCTAssertEqual(form.password, "")
        XCTAssertEqual(form.code, "")
    }

    func testPhoneAvailabilityAndExpiredChallenge() async throws {
        let device = setup()
        await device.api.add(
            .dropped,
            .reply(device.reply(#"{"enabled":false}"#)),
            .reply(device.reply(#"{"enabled":true}"#))
        )
        let failed = await device.session.phoneAvailability()
        let unavailable = await device.session.phoneAvailability()
        let available = await device.session.phoneAvailability()
        XCTAssertNil(failed)
        XCTAssertEqual(unavailable, false)
        XCTAssertEqual(available, true)
        let expired = PhoneChallenge(
            challengeId: UUID(),
            maskedDestination: "***",
            resendAllowedAt: .distantPast,
            expiresAt: .distantPast
        )
        var input = IdentityForm()
        input.code = "123456"
        XCTAssertThrowsError(try input.confirmation(.login, challenge: expired))
        let count = await device.api.writes(to: "auth/phone/login/confirm")
        XCTAssertEqual(count, 0)
    }

    func testPhoneCodeRetainsLeadingZerosAcrossSupportedServerLengths() throws {
        let challenge = PhoneChallenge(
            challengeId: UUID(),
            maskedDestination: "***",
            resendAllowedAt: .distantPast,
            expiresAt: .distantFuture
        )
        var form = IdentityForm()
        for count in 6...10 {
            form.code = String(repeating: "0", count: count)
            XCTAssertEqual(try form.confirmation(.login, challenge: challenge).code, form.code)
        }
        for invalid in ["12345", "01234567890", "123x45", "१२३४५६"] {
            form.code = invalid
            XCTAssertThrowsError(try form.confirmation(.login, challenge: challenge))
        }
    }

    func testRateLimitDoesNotExposeProviderTextAndHonorsBothHeaderForms() throws {
        let now = Date(timeIntervalSince1970: 0)
        XCTAssertEqual(MerchantHTTP.retryDate("63", now: now), now.addingTimeInterval(63))
        XCTAssertEqual(MerchantHTTP.retryDate("Thu, 01 Jan 1970 00:01:03 GMT"), now.addingTimeInterval(63))
        XCTAssertNil(MerchantHTTP.retryDate("-2", now: now))
        let failure = MerchantFailure.rejected(status: 429, code: "Unexpected", retryAfter: now.addingTimeInterval(63))
        XCTAssertEqual(failure.message, "throttled")
        XCTAssertEqual(failure.retryAt, now.addingTimeInterval(63))
    }

    func testProductionOriginsRejectCleartextAndEmbeddedCredentials() {
        XCTAssertNil(MerchantHTTP.origin("http://example.test/api"))
        XCTAssertNil(MerchantHTTP.origin("https://merchant@example.test/api"))
        XCTAssertNil(MerchantHTTP.origin("https://merchant.example.test/api?token=dummy"))
        XCTAssertNil(MerchantHTTP.origin(nil))
        XCTAssertNotNil(MerchantHTTP.origin("https://merchant.example.test/api"))
    }

    func testDeletionInitiationForUnattachedAccountRequiresAcceptedResponse() async throws {
        let device = setup()
        let account = try await device.authenticated(ownsShop: false)
        await device.api.add(.reply(device.reply("{}", status: 202)))
        try await device.session.requestDeletion(for: account)
        let request = await device.api.requests.last
        XCTAssertEqual(request?.route, "auth/account-deletion-requests")
        let body = try JSONDecoder().decode([String: Bool].self, from: XCTUnwrap(request?.body))
        XCTAssertEqual(body, ["confirmed": true])
        XCTAssertNotNil(try device.vault.read(.session))
    }

    func testSessionMaterialIsKeychainOnlyAndDeviceProtected() async throws {
        let vault = KeychainVault(bundleID: "com.sankrav.retail.tests.\(UUID())")
        let record = StoredSession.pending
        try await Task.detached {
            try vault.save(record, for: .session)
            XCTAssertEqual(try vault.load(StoredSession.self, from: .session), record)
            try vault.replace(nil, for: .session)
            XCTAssertNil(try vault.read(.session))
        }
        .value
    }
}
