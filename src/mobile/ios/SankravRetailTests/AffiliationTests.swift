import Foundation
import XCTest

@testable import SankravRetail

@MainActor
final class AffiliationTests: XCTestCase {
    private func setup() -> TestDevice { TestDevice() }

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
