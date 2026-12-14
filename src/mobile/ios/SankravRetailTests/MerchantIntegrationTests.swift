import Foundation
import UIKit
import XCTest

@testable import SankravRetail

// Run only through live-check.sh against a disposable local merchant account.
@MainActor
final class MerchantIntegrationTests: XCTestCase {
    private struct Input: Decodable {
        let identifier: String
        let password: String
        let origin: String
        let recoverLostResponses: Bool?
        let gstin: String?
    }

    func testMerchantOnboarding() async throws {
        guard let path = ProcessInfo.processInfo.environment["MERCHANT_FIXTURE"] else {
            throw XCTSkip("Local merchant test fixture not provided")
        }
        let input = try JSONDecoder().decode(Input.self, from: Data(contentsOf: URL(fileURLWithPath: path)))
        let session = try setup(input)
        let original = try await session.passwordLogin(identifier: input.identifier, password: input.password)
        let active = try await onboard(session, original, input)
        let confirmed = try await activateTrial(session, active)
        XCTAssertGreaterThan(confirmed, Date())
        let restarted = try setup(input)
        let restored = try await restarted.restore()
        XCTAssertEqual(restored?.activeShopID, active.activeShopID)
        XCTAssertEqual(restored?.userID, original.userID)
        XCTAssertEqual(restored?.sessionID, active.sessionID)
        let current = try XCTUnwrap(restored)
        let state = try await restarted.trial(for: current)
        guard case .active(let end) = state else { return XCTFail("Expected confirmed trial after restart") }
        XCTAssertEqual(end, confirmed)
        try await verifyDirectory(restarted, current, interrupted: input.recoverLostResponses == true)
        try await restarted.signOut()
        let signedOut = try await restarted.restore()
        XCTAssertNil(signedOut)
        if ProcessInfo.processInfo.environment["MERCHANT_FORM"] == "1" {
            try await nativeForm(input, expected: active)
        }
    }

    // Use an offscreen hosting controller. Neither the identifier nor secure text is sent to the UI test logger.
    private func nativeForm(_ input: Input, expected: Account) async throws {
        let session = try setup(input)
        let model = RetailModel(session: session)
        let screen = HostedScreen(model)
        defer { screen.close() }
        model.start()
        try await screen.awaitReady()
        try await screen.resize(CGSize(width: 390, height: 844))
        let name = try screen.input("identifier")
        name.text = input.identifier
        name.sendActions(for: .editingChanged)
        try await screen.resize(CGSize(width: 1024, height: 768))
        let security = try screen.input("password")
        XCTAssertTrue(security.isSecureTextEntry)
        security.text = input.password
        security.sendActions(for: .editingChanged)
        try await screen.resize(CGSize(width: 390, height: 844))
        let current = try screen.input("password")
        XCTAssertTrue(current.delegate?.textFieldShouldReturn?(current) == true)
        try await screen.awaitReady()
        guard model.destination == .trial, case .active = model.trial else {
            return XCTFail("The native login screen did not resolve the trial")
        }
        XCTAssertTrue(model.account?.userID == expected.userID)
        XCTAssertTrue(model.account?.activeShopID == expected.activeShopID)
        XCTAssertTrue(model.identity.password.isEmpty)
        model.logout()
        try await screen.awaitReady()
        XCTAssertNil(model.account)
    }

    private func setup(_ input: Input) throws -> MerchantSession {
        let endpoint = try XCTUnwrap(MerchantHTTP.origin(input.origin))
        guard ["localhost", "127.0.0.1"].contains(endpoint.host ?? "") else {
            throw MerchantFailure.unconfigured
        }
        return MerchantSession(
            transport: MerchantHTTP(origin: input.origin),
            vault: KeychainVault(bundleID: "com.sankrav.retail.integration")
        )
    }

    private func onboard(_ session: MerchantSession, _ original: Account, _ input: Input) async throws -> Account {
        do {
            return try await openShop(session, original, input.gstin)
        } catch let failure as MerchantFailure {
            guard input.recoverLostResponses == true, original.activeShopID == nil else { throw failure }
            switch failure {
            case .expired, .superseded, .shopUncertain: break
            default: throw failure
            }
            let recovered = try await session.passwordLogin(identifier: input.identifier, password: input.password)
            guard recovered.userID == original.userID, recovered.memberships.count == 1,
                let saved = recovered.memberships.first, saved.role == "Owner"
            else { throw MerchantFailure.shopUncertain }
            if recovered.activeShopID == saved.shopId { return recovered }
            return try await session.switchShop(saved.shopId, for: recovered)
        }
    }

    private func openShop(_ session: MerchantSession, _ existing: Account, _ gstin: String?) async throws -> Account {
        var destination = try await session.openShops(for: existing)
        if case .create = destination {
            var draft = ShopDraft()
            draft.chooseRegistration(gstin != nil)
            if let gstin {
                draft.updateNumber(gstin)
                draft.regime = .regular
                draft.attestation = .below
            }
            try draft.enterManually()
            draft.name = "Native QA Store"
            draft.address = "Sample Road"
            draft.city = "Bengaluru"
            draft.pincode = "560001"
            if gstin == nil { draft.stateCode = "29" }
            draft.state = try XCTUnwrap(GstStates.all.first { $0.code == draft.stateCode }?.name)
            destination = try await session.createFirstShop(draft.payload(), for: existing)
        }
        if case .uncertain = destination { throw MerchantFailure.shopUncertain }
        guard case .current(let owner) = destination, owner.shop?.role == "Owner" else {
            XCTFail("Missing first-shop owner scope")
            throw MerchantFailure.invalidResponse
        }
        return owner
    }

    private func activateTrial(_ session: MerchantSession, _ owner: Account) async throws -> Date {
        var accepted = false
        for _ in 0..<70 {
            let trial = try await session.trial(for: owner)
            switch trial {
            case .active(let date): return date
            case .affiliation(let link):
                try await affiliate(session, owner, link)
            case .eligible(let preview, _):
                guard !accepted else { throw MerchantFailure.trialUncertain }
                _ = try await session.acceptTrial(preview, for: owner)
                accepted = true
            case .pending: break
            case .uncertain: throw MerchantFailure.trialUncertain
            case .ineligible(let reason), .review(let reason):
                XCTFail(TrialReason.key(reason))
                throw MerchantFailure.invalidResponse
            default: throw MerchantFailure.invalidResponse
            }
            try await Task.sleep(for: .seconds(2))
        }
        throw MerchantFailure.trialUncertain
    }

    private func affiliate(_ session: MerchantSession, _ owner: Account, _ stage: LinkState) async throws {
        var stage = stage
        if case .accounts(let accounts) = stage {
            if let first = accounts.first {
                stage = .confirm(first)
            } else {
                stage = try await session.link(.create("Native QA Billing"), for: owner)
            }
        }
        switch stage {
        case .confirm(let account):
            _ = try await session.link(.request(account), for: owner)
        case .consent(let view) where view.status == "AwaitingConsent":
            _ = try await session.link(.decide(view.request, .grant), for: owner)
        case .consent(let view) where view.status == "Granted":
            _ = try await session.link(.decide(view.request, .accept), for: owner)
        case .interrupted(let intent):
            _ = try await session.link(intent.action, for: owner)
        case .consent, .applied, .awaitingConsentRead: break
        default: throw MerchantFailure.invalidResponse
        }
    }

    private func verifyDirectory(_ session: MerchantSession, _ owner: Account, interrupted: Bool) async throws {
        let customer = CustomerDraft(name: "Sample Customer", phoneNumber: "1234567", creditTermsDays: "0")
        do {
            _ = try await session.addCustomer(customer, for: owner)
            XCTAssertFalse(interrupted)
        } catch MerchantFailure.partyUncertain where interrupted {
            let saved = try await session.restoreEdits(for: owner)
            XCTAssertEqual(saved.pending, .customer)
        }
        let customers = try await session.loadCustomers(for: owner, query: DirectoryQuery(search: customer.phoneNumber))
        XCTAssertEqual(customers.totalCount, 1)
        XCTAssertEqual(customers.items.first?.creditTermsDays, 0)
        if interrupted { _ = try await session.resolveEdit(for: owner, resume: false) }

        let supplier = SupplierDraft(
            name: "Sample Supplier",
            address: "Road",
            city: "Bengaluru",
            stateCode: "29",
            pin: "560001"
        )
        do {
            _ = try await session.addSupplier(supplier, for: owner)
            XCTAssertFalse(interrupted)
        } catch MerchantFailure.partyUncertain where interrupted {
            let saved = try await session.restoreEdits(for: owner)
            XCTAssertEqual(saved.pending, .supplier)
        }
        let suppliers = try await session.loadSuppliers(for: owner, query: DirectoryQuery(search: supplier.name))
        XCTAssertEqual(suppliers.totalCount, 1)
        XCTAssertEqual(suppliers.items.first?.name, supplier.name)
        if interrupted { _ = try await session.resolveEdit(for: owner, resume: false) }
        let state = try await session.restoreEdits(for: owner)
        XCTAssertNil(state.pending)
    }
}
