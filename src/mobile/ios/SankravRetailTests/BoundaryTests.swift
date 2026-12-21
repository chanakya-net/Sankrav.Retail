import Foundation
import XCTest

@testable import SankravRetail

@MainActor
final class BoundaryTests: XCTestCase {
    private func setup() -> TestDevice { TestDevice() }

    func testDuplicateUnknownAndEmptyMembershipsAndUnsafeTokensAreRejected() throws {
        let device = setup()
        let login = String(decoding: device.login().data, as: UTF8.self)
        let duplicate = String(device.memberships.dropFirst().dropLast())
        let malformed = [
            login.replacingOccurrences(of: device.memberships, with: "[\(duplicate),\(duplicate)]"),
            login.replacingOccurrences(of: device.memberships, with: "null"),
            login.replacingOccurrences(of: device.shop.uuidString, with: UUID.zeroValue.uuidString),
            login.replacingOccurrences(of: "Owner", with: "FutureRole"),
            login.replacingOccurrences(of: "Sample Store", with: " "),
            login.replacingOccurrences(of: "access-initial", with: "bad\\nheader"),
            login.replacingOccurrences(of: "refresh-initial", with: " "),
        ]
        for value in malformed {
            XCTAssertThrowsError(try device.reply(value).decode(SignedInResponse.self).validated(at: .now))
        }
    }

    func testExpiredLookupAndRecoveryRequiredSurviveMembershipReadInterruption() async throws {
        for code in ["Shop.SelectExistingShop", "Shop.GstLookupExpired"] {
            let device = setup()
            let account = try await device.authenticated(ownsShop: false)
            let refusal = device.reply(#"{"code":"\#(code)"}"#, status: 409)
            await device.api.add(.reply(refusal), .dropped)
            let draft = try device.draft.payload()
            let lost = try await device.session.createFirstShop(draft, for: account)
            XCTAssertEqual(lost, .uncertain)
            let restored = device.restarted
            await device.api.add(.reply(device.login(ownsShop: false, secret: "renewed")), .reply(device.reply("[]")))
            let recovered = try await restored.restore()
            let next = try await restored.openShops(for: XCTUnwrap(recovered))
            XCTAssertEqual(next, code == "Shop.GstLookupExpired" ? .expired(draft) : .recovery)
            let count = await device.api.writes(to: "shops")
            XCTAssertEqual(count, 1)
        }
    }

    func testFailedSignOutStillRequestsServerRevocationAndReportsStorageFailure() async throws {
        let device = setup()
        _ = try await device.authenticated()
        device.vault.failWrites(to: .session)
        await device.api.add(.reply(device.reply("", status: 204)))
        do {
            try await device.session.signOut()
            XCTFail("Incomplete sign-out was hidden")
        } catch MerchantFailure.storage {}
        let count = await device.api.writes(to: "auth/token/revoke")
        XCTAssertEqual(count, 1)
    }

    func testUnauthorizedReadRacingAnotherRefreshUsesNewTokenAndNoSecondRotation() async throws {
        let device = setup()
        let account = try await device.authenticated()
        let unauthenticated = device.reply("{}", status: 401)
        let ok = device.reply("[]")
        await device.api.add(
            .delayed(unauthenticated),
            .reply(unauthenticated),
            .reply(device.login(secret: "next")),
            .reply(ok),
            .reply(ok)
        )
        let delayed = Task { try await device.session.read("shops/me", for: account) }
        try await device.api.awaitPending()
        let concurrent = try await device.session.read("shops/me", for: account)
        await device.api.complete()
        let late = try await delayed.value
        XCTAssertEqual(late.status, concurrent.status)
        let count = await device.api.writes(to: "auth/token/refresh")
        XCTAssertEqual(count, 1)
    }

    func testMissingMalformedAndContradictoryTrialOffersCannotCreateConsent() async throws {
        let device = setup()
        let owner = try await device.authenticated()
        for members in [nil, 0, 50, 1] {
            let preview = TrialPreview(
                shopId: device.shop,
                eligible: true,
                reason: members == 1 ? "AlreadyUsed" : nil,
                policy: device.preview.policy,
                prospectiveEnd: .distantFuture,
                activeMembers: members
            )
            let state = try await device.session.acceptTrial(preview, for: owner)
            XCTAssertEqual(state, .denied)
        }
        let other = setup()
        let crossShop = try await device.session.acceptTrial(other.preview, for: owner)
        XCTAssertEqual(crossShop, .denied)
        XCTAssertNil(try device.vault.read(device.trialKey))
        let count = await device.api.writes(to: device.trialPath)
        XCTAssertEqual(count, 0)
    }

    func testMembershipLossDuringRefreshPreventsUseOfPriorScope() async throws {
        let device = setup()
        let owner = try await device.authenticated()
        let next = String(decoding: device.login(secret: "new").data, as: UTF8.self)
        let demoted = device.reply(next.replacingOccurrences(of: "Owner", with: "Staff"))
        await device.api.add(.reply(device.reply("{}", status: 401)), .reply(demoted))
        do {
            _ = try await device.session.read("shops/me", for: owner)
            XCTFail("Demoted account retained previous authorization")
        } catch MerchantFailure.superseded {}
        let requests = await device.api.requests
        XCTAssertEqual(requests.map(\.route), ["identity/app/complete", "shops/me", "auth/token/refresh"])
    }
}
