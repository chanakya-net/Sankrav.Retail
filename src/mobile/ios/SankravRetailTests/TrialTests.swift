import Foundation
import XCTest

@testable import SankravRetail

@MainActor
final class TrialTests: XCTestCase {
    private func setup() -> TestDevice { TestDevice() }

    func testOwnerRefusalDoesNotPollStatusForAnAffiliatedShopWithoutCoverage() async throws {
        for reason in ["AccountCap", "MemberCap", "PolicyUnavailable"] {
            let device = setup()
            let owner = try await device.authenticated()
            let refusal = device.reply(
                #"{"shopId":"\#(device.shop)","eligible":false,"reason":"\#(reason)","prospectiveEnd":"2027-02-24T00:00:00Z"}"#
            )
            await device.api.add(.reply(refusal))
            let state = try await device.session.trial(for: owner)
            XCTAssertEqual(state, .ineligible(reason))
            let routes = await device.api.requests.map(\.route)
            XCTAssertEqual(routes, ["auth/login", device.trialPath])
        }
    }

    func testOwnerWithCoverageStillChecksForPendingEntitlement() async throws {
        for reason in ["CoverageExists", "AlreadyUsed"] {
            let device = setup()
            let owner = try await device.authenticated()
            let preview = device.reply(
                #"{"shopId":"\#(device.shop)","eligible":false,"reason":"\#(reason)","prospectiveEnd":"2027-02-24T00:00:00Z"}"#
            )
            let pending = device.reply(
                """
                {"schemaVersion":1,"shopId":"\(device.shop)","state":"PendingActivation",
                 "evaluatedAt":"2027-02-11T00:00:00Z","entitlementSynchronization":"Pending"}
                """
            )
            await device.api.add(.reply(preview), .reply(pending))
            let state = try await device.session.trial(for: owner)
            XCTAssertEqual(state, .pending(nil))
        }
    }

    func testLostConsentRecoversUsingSameOperationAfterRestartWithoutAnotherPost() async throws {
        let device = setup()
        let account = try await device.authenticated()
        await device.api.add(.dropped)
        let first = try await device.session.acceptTrial(device.preview, for: account)
        XCTAssertEqual(first, .uncertain)
        let saved = try XCTUnwrap(device.vault.load(TrialRecord.self, from: device.trialKey))
        let restarted = device.restarted
        let key = saved.acceptance.operationKey
        let request = device.receipt("Pending", key: key)
        let applied = device.receipt("Applied", key: key)
        await device.api.add(
            .reply(device.login(secret: "next")),
            .reply(request),
            .dropped,
            .reply(applied),
            .reply(device.subscription)
        )
        let restored = try await restarted.restore()
        let owner = try XCTUnwrap(restored)
        let pending = try await restarted.trial(for: owner)
        guard case .pending(let end) = pending else { return XCTFail("Expected pending operation") }
        XCTAssertNotNil(end)
        let interrupted = try await restarted.trial(for: owner)
        XCTAssertEqual(interrupted, pending)
        let confirmed = try await restarted.trial(for: owner)
        guard case .active(let deadline) = confirmed else { return XCTFail("Active entitlement expected") }
        XCTAssertEqual(deadline, end)
        let writes = await device.api.writes(to: device.trialPath)
        XCTAssertEqual(writes, 1)
        XCTAssertNil(try device.vault.read(device.trialKey))
    }

    func testChangedPolicyRequiresFreshConsentWithoutRepostingPriorDecision() async throws {
        let device = setup()
        let account = try await device.authenticated()
        await device.api.add(.dropped)
        _ = try await device.session.acceptTrial(device.preview, for: account)
        let preview = previewReply(device, revision: 3)
        let absent = device.reply(#"{"code":"Trial.OperationNotFound"}"#, status: 404)
        await device.api.add(.reply(absent), .reply(preview))
        let outcome = try await device.session.retryTrial(for: account)
        XCTAssertEqual(outcome, .review("PolicyChanged"))
        XCTAssertNil(try device.vault.read(device.trialKey))
        let writes = await device.api.writes(to: device.trialPath)
        XCTAssertEqual(writes, 1)
    }

    func testExplicitRetryRequiresAuthoritativeAbsenceAndIdenticalPolicy() async throws {
        let device = setup()
        let account = try await device.authenticated()
        await device.api.add(.dropped, .dropped)
        _ = try await device.session.acceptTrial(device.preview, for: account)
        _ = try await device.session.retryTrial(for: account)
        let before = await device.api.writes(to: device.trialPath)
        XCTAssertEqual(before, 1)
        let draft = try XCTUnwrap(device.vault.load(TrialRecord.self, from: device.trialKey))
        let absent = device.reply(#"{"code":"Trial.OperationNotFound"}"#, status: 404)
        let response = device.receipt("Pending", key: draft.acceptance.operationKey)
        await device.api.add(.reply(absent), .reply(previewReply(device, revision: 2)), .reply(response))
        let state = try await device.session.retryTrial(for: account)
        guard case .pending = state else { return XCTFail("Expected same pending operation") }
        let requests = await device.api.requests.filter { $0.route == device.trialPath }.compactMap(\.body)
        XCTAssertEqual(requests.count, 2)
        for request in requests {
            XCTAssertEqual(try JSONDecoder().decode(Acceptance.self, from: request), draft.acceptance)
        }
    }

    func testUnknownAuthorizationOrDifferentShopCannotConfirmAccess() throws {
        let device = setup()
        let data = String(decoding: device.subscription.data, as: UTF8.self)
        for (field, replacement) in [
            ("Active", "Unknown"), ("Complete", "Incomplete"), ("Trial", "Unknown"),
            ("Applied", "Pending"), ("Applied", "NotAvailable"), ("Acknowledged", "Retrying"),
            ("synchronization", "futureField"), ("appliedShopRevision", "omittedRevision"),
        ] {
            let response = device.reply(data.replacingOccurrences(of: field, with: replacement))
            let status = try response.decode(Subscription.self)
            XCTAssertNil(try status.trialDeadline(shop: device.shop))
        }
        let current = try device.subscription.decode(Subscription.self)
        XCTAssertThrowsError(try current.trialDeadline(shop: UUID()))
    }

    func testUnconfirmedTrialSurvivesLogoutAndDoesNotLeakAcrossAccounts() async throws {
        let device = setup()
        let account = try await device.authenticated()
        await device.api.add(.dropped, .reply(device.reply("{}", status: 204)))
        _ = try await device.session.acceptTrial(device.preview, for: account)
        let draft = try device.vault.read(device.trialKey)
        try await device.session.signOut()
        let replacement = setup()
        await device.api.add(.reply(replacement.login()), .reply(previewReply(replacement, revision: 2)))
        let other = try await device.session.passwordLogin(identifier: "other@example.test", password: "sample")
        let result = try await device.session.trial(for: other)
        guard case .eligible = result else { return XCTFail("Unexpected recovered operation") }
        XCTAssertEqual(try device.vault.read(device.trialKey), draft)
        let last = await device.api.requests.last?.route
        XCTAssertEqual(last, replacement.trialPath)
    }

    func testStaleTrialActivationCannotSettleAfterShopSwitch() async throws {
        let device = setup()
        let account = try await device.authenticated()
        await device.api.add(.dropped)
        _ = try await device.session.acceptTrial(device.preview, for: account)
        let pending = try XCTUnwrap(device.vault.load(TrialRecord.self, from: device.trialKey))
        let new = setup()
        let applied = device.receipt("Applied", key: pending.acceptance.operationKey)
        await device.api.add(.delayed(applied), .reply(new.switched))
        let previous = Task { try await device.session.trial(for: account) }
        try await device.api.awaitPending()
        _ = try await device.session.switchShop(new.shop, for: account)
        await device.api.complete()
        do {
            _ = try await previous.value
            XCTFail("Old operation settled in another shop")
        } catch MerchantFailure.superseded {}
        XCTAssertEqual(try device.vault.load(TrialRecord.self, from: device.trialKey), pending)
    }

    private func previewReply(_ device: TestDevice, revision: Int) -> Response {
        device.reply(
            """
            {"shopId":"\(device.shop)","eligible":true,"reason":null,"policy":{"policyId":"\(device.policyID)",
            "policyRevision":\(revision),"termsVersion":"test-v1","memberCap":4,"accountTrialCap":1,
            "developmentFixture":true},"activeMembers":1,"prospectiveEnd":"2027-02-24T00:00:00Z"}
            """
        )
    }
}
