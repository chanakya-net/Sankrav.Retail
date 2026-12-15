import Foundation
import XCTest

@testable import SankravRetail

@MainActor
final class AffiliationTests: XCTestCase {
    private func setup() -> TestDevice { TestDevice() }

    func testAppliedLinkSurvivesRestartAndStalePreviewUntilRevocationOrActiveCoverage() async throws {
        for revoked in [true, false] {
            let device = setup()
            let owner = try await device.authenticated()
            let scope = try TrialScope(owner)
            let link = try device.reply(request(device)).decode(LinkRequest.self)
            try device.vault.save(BillingRecord.requested(link), for: scope.affiliationKey)
            let lagging = device.reply(
                """
                {"shopId":"\(device.shop)","eligible":false,"reason":"AffiliationRequired","prospectiveEnd":"2027-02-24T00:00:00Z"}
                """
            )
            let applied = consent(device, status: "Applied")
            await device.api.add(
                .reply(applied),
                .reply(device.login(secret: "next")),
                .reply(lagging),
                .reply(applied)
            )
            let initial = try await device.session.loadAffiliation(scope)
            XCTAssertEqual(initial, .applied)
            let restart = device.restarted
            let session = try await restart.restore()
            let current = try XCTUnwrap(session)
            let refreshed = try await restart.trial(for: current)
            XCTAssertEqual(refreshed, .affiliation(.applied))
            if revoked {
                await device.api.add(.reply(lagging), .reply(consent(device, status: "Revoked")))
                let result = try await restart.trial(for: current)
                XCTAssertEqual(result, .affiliation(.review))
            } else {
                let covered = device.reply(
                    """
                    {"shopId":"\(device.shop)","eligible":false,"reason":"CoverageExists","prospectiveEnd":"2027-02-24T00:00:00Z"}
                    """
                )
                await device.api.add(.reply(covered), .reply(device.subscription))
                let result = try await restart.trial(for: current)
                guard case .active = result else { return XCTFail("Expected verified access") }
            }
            XCTAssertNil(try device.vault.read(scope.affiliationKey))
            let routes = await device.api.requests.map(\.route)
            XCTAssertFalse(routes.contains("billing/accounts"))
        }
    }

    func testUnreadableAffiliationCleanupCannotBlockVerifiedWorkspaceAccess() async throws {
        let device = setup()
        let owner = try await device.authenticated()
        let scope = try TrialScope(owner)
        let unreadable = Data("{broken".utf8)
        try device.vault.replace(unreadable, for: scope.affiliationKey)
        let covered = device.reply(
            """
            {"shopId":"\(device.shop)","eligible":false,"reason":"CoverageExists","prospectiveEnd":"2027-02-24T00:00:00Z"}
            """
        )
        await device.api.add(.reply(covered), .reply(device.subscription))
        let result = try await device.session.trial(for: owner)
        guard case .active = result else { return XCTFail("Verified access should open the workspace") }
        XCTAssertEqual(try device.vault.read(scope.affiliationKey), unreadable)
        do {
            _ = try await device.session.loadAffiliation(scope)
            XCTFail("The unreadable request must still block a duplicate affiliation")
        } catch MerchantFailure.storage {}
    }

    func testAccountPaginationUsesServerCursorAndRejectsRepeatedPage() async throws {
        let device = setup()
        let owner = try await device.authenticated()
        let scope = try TrialScope(owner)
        let first = billing(device)
        let next = setup()
        let second = billing(next)
        let page = device.reply(#"{"accounts":[\#(first)],"nextCursor":"\#(device.accountID)"}"#)
        let last = device.reply(#"{"accounts":[\#(second)],"nextCursor":null}"#)
        await device.api.add(.reply(page), .reply(last))
        let state = try await device.session.loadAffiliation(scope)
        guard case .accounts(let accounts) = state else { return XCTFail("No account choices") }
        XCTAssertEqual(accounts.map(\.id), [device.accountID, next.accountID])
        let cursor = await device.api.requests.last?.after
        XCTAssertEqual(cursor, device.accountID)
        await device.api.add(.reply(page), .reply(page))
        do {
            _ = try await device.session.loadAffiliation(scope)
            XCTFail("Repeated page accepted")
        } catch MerchantFailure.invalidResponse {}
    }

    func testAccountCreationInterruptionReusesIntentAfterRestartAndNeverLeaksAcrossUsers() async throws {
        let device = setup()
        let owner = try await device.authenticated()
        let scope = try TrialScope(owner)
        await device.api.add(.dropped)
        let intent = try await device.session.link(.create("Billing only"), for: owner)
        guard case .interrupted(let frozen) = intent else { return XCTFail("Expected frozen intent") }
        XCTAssertEqual(try device.vault.load(BillingRecord.self, from: scope.affiliationKey), .sending(frozen))
        let other = setup()
        let restart = device.restarted
        await device.api.add(.reply(other.login()), .reply(device.reply(#"{"accounts":[]}"#)))
        let stranger = try await restart.passwordLogin(identifier: "other@example.test", password: "fixture")
        let unrelated = try await restart.loadAffiliation(TrialScope(stranger))
        XCTAssertEqual(unrelated, .accounts([]))
        await device.api.add(.reply(device.login()), .reply(device.reply(billing(device), status: 201)))
        let returned = try await restart.passwordLogin(identifier: "owner@example.test", password: "fixture")
        let current = try await restart.loadAffiliation(TrialScope(returned))
        XCTAssertEqual(current, intent)
        let replayed = try await restart.link(frozen.action, for: returned)
        guard case .confirm(let account) = replayed else { return XCTFail("Expected billing confirmation") }
        XCTAssertEqual(account.id, device.accountID)
        let calls = await device.api.requests.filter { $0.route == "billing/accounts" }.compactMap(\.body)
        XCTAssertEqual(calls.count, 2)
        let keys = try calls.map { try JSONDecoder().decode([String: String].self, from: $0)["operationKey"] }
        XCTAssertEqual(keys, [frozen.operationKey.uuidString, frozen.operationKey.uuidString])
    }

    func testCommitThenLostOrRejectedConsentReadOnlyRetriesRead() async throws {
        for delivery in [TestMerchant.Delivery.dropped, .reply(Response(status: 409, data: Data()))] {
            let device = setup()
            let owner = try await device.authenticated()
            let billing = try device.reply(billing(device)).decode(BillingAccount.self)
            let reply = device.reply(request(device))
            await device.api.add(.reply(reply), delivery)
            let result = try await device.session.link(.request(billing), for: owner)
            XCTAssertEqual(result, .awaitingConsentRead)
            let scope = try TrialScope(owner)
            let accepted = try reply.decode(LinkRequest.self)
            XCTAssertEqual(try device.vault.load(BillingRecord.self, from: scope.affiliationKey), .requested(accepted))
            let view = consent(device, status: "AwaitingConsent")
            await device.api.add(.reply(view))
            let read = try await device.session.loadAffiliation(scope)
            XCTAssertEqual(read, .consent(try view.decode(LinkConsent.self)))
            let mutations = await device.api.requests.filter { $0.route.contains("affiliations") && $0.body != nil }
            XCTAssertEqual(mutations.count, 1)
        }
    }

    func testConsentAndDecisionGuardOwnerAndRejectCoverageOrAnotherShop() async throws {
        let device = setup()
        let owner = try await device.authenticated()
        let billing = try device.reply(billing(device)).decode(BillingAccount.self)
        let other = setup()
        let different = request(device).replacingOccurrences(of: device.shop.uuidString, with: other.shop.uuidString)
        await device.api.add(.reply(device.reply(different)))
        let result = try await device.session.link(.request(billing), for: owner)
        guard case .interrupted = result else { return XCTFail("Foreign shop link accepted") }
        let covered = request(device).replacingOccurrences(of: "null", with: #"{"termId":"\#(UUID())"}"#)
        let mismatch = try device.reply(covered).decode(LinkRequest.self)
        XCTAssertThrowsError(try mismatch.validate(shop: owner.shop?.id ?? .zeroValue, billing: billing.id))
        XCTAssertFalse(LinkDecision.accept.allowed(for: "AwaitingConsent"))
        XCTAssertFalse(LinkDecision.grant.allowed(for: "Granted"))
        XCTAssertTrue(LinkDecision.accept.allowed(for: "Granted"))
        XCTAssertFalse(LinkDecision.accept.allowed(for: "Unrecognized"))
    }

    func testOnlyConfirmedAcceptanceShowsTheApplyingStatus() throws {
        let device = setup()
        let account = try device.reply(billing(device)).decode(BillingAccount.self)
        let interrupted = LinkState.interrupted(BillingIntent(action: .request(account)))
        XCTAssertEqual(LinkState.accounts([]).heading, "billing_create_title")
        XCTAssertEqual(LinkState.accounts([account]).heading, "billing_choose")
        XCTAssertNotEqual(interrupted.heading, "affiliation_pending")
        XCTAssertNotEqual(LinkState.awaitingConsentRead.heading, "affiliation_pending")
        let granted = try consent(device, status: "Granted").decode(LinkConsent.self)
        let accepted = try consent(device, status: "Accepted").decode(LinkConsent.self)
        XCTAssertEqual(LinkState.consent(granted).heading, "affiliation_granted")
        XCTAssertEqual(LinkState.consent(accepted).heading, "affiliation_pending")
    }

    private func billing(_ device: TestDevice) -> String {
        #"{"accountId":"\#(device.accountID)","name":"Billing only","role":"Owner"}"#
    }

    private func request(_ device: TestDevice) -> String {
        """
        {"requestId":"\(device.requestID)","shopId":"\(device.shop)","accountId":"\(device.accountID)",
        "accountName":"Billing only","term":null}
        """
    }

    private func consent(_ device: TestDevice, status: String) -> Response {
        device.reply(
            """
            {"request":\(request(device)),"shopName":"Sample Store","ownerName":"Example Owner","status":"\(status)"}
            """
        )
    }
}
