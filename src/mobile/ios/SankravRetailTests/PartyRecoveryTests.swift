import Foundation
import XCTest

@testable import SankravRetail

@MainActor
final class PartyRecoveryTests: XCTestCase {
    private func setup() -> TestDevice { TestDevice() }
    private let customer = CustomerDraft(step: .form, name: "Check", phoneNumber: "9876543210")
    private let supplier = SupplierDraft(
        name: "Owner draft",
        address: "Road",
        city: "Mumbai",
        stateCode: "27",
        pin: "400001"
    )

    func testUnauthorizedPartyCreateRestoresEditableDraftAfterSignIn() async throws {
        let device = setup()
        let owner = try await device.authenticated()
        await device.api.add(.reply(device.reply("{}", status: 401)))
        do {
            _ = try await device.session.addCustomer(customer, for: owner)
            XCTFail("Expected session expiration")
        } catch MerchantFailure.expired {}
        XCTAssertNil(try device.vault.read(.session))
        let returned = try await device.authenticated()
        let restored = try await device.session.restoreEdits(for: returned)
        XCTAssertNil(restored.pending)
        XCTAssertTrue(restored.addingCustomer)
        XCTAssertEqual(restored.customerDraft, customer)
        let posts = await device.api.writes(to: "customers")
        XCTAssertEqual(posts, 1)
    }

    func testFailedPreflightRefreshNeverMarksAnUnsentCreatePending() async throws {
        let device = setup()
        let expiry = Date().addingTimeInterval(20).ISO8601Format()
        let login = String(decoding: device.login().data, as: UTF8.self)
            .replacingOccurrences(of: "2099-02-09T14:21:00.789013+00:00", with: expiry)
        await device.api.add(.reply(device.reply(login)), .reply(device.reply("{}", status: 401)))
        let owner = try await device.session.passwordLogin(identifier: "owner@example.test", password: "fixture")
        let draft = PartyEdit(session: owner.sessionID, supplier: supplier)
        try await device.session.saveEdit(draft, for: owner)
        do {
            _ = try await device.session.addSupplier(supplier, for: owner)
            XCTFail("Expected token refresh to fail")
        } catch MerchantFailure.expired {}
        let returned = try await device.authenticated()
        let restored = try await device.session.restoreEdits(for: returned)
        XCTAssertEqual(restored.supplierDraft, supplier)
        XCTAssertTrue(restored.addingSupplier)
        XCTAssertNil(restored.pending)
        let requests = await device.api.requests.map(\.route)
        XCTAssertEqual(requests, ["auth/login", "auth/token/refresh", "auth/login"])
    }

    private func signInAsManager(_ device: TestDevice) async throws -> Account {
        let login = String(decoding: device.login().data, as: UTF8.self)
            .replacingOccurrences(of: "Owner", with: "Manager")
        await device.api.add(.reply(device.reply(login)))
        return try await device.session.passwordLogin(identifier: "manager@example.test", password: "fixture")
    }

    func testOwnerRegainingAccessCanResolveBothLostSavesInOrder() async throws {
        for resume in [false, true] {
            let device = setup()
            let owner = try await device.authenticated()
            let pending = PartyEdit(session: owner.sessionID, supplier: supplier, pending: true)
            try await device.session.saveEdit(pending, for: owner)
            let manager = try await signInAsManager(device)
            do {
                _ = try await device.session.resolveEdit(for: manager, resume: false)
                XCTFail("A manager must not settle an owner's supplier save")
            } catch MerchantFailure.storage {}
            await device.api.add(.dropped)
            do {
                _ = try await device.session.addCustomer(customer, for: manager)
                XCTFail("Expected an unconfirmed customer")
            } catch MerchantFailure.partyUncertain {}
            let returned = try await device.authenticated()
            let first = try await device.session.restoreEdits(for: returned)
            XCTAssertEqual(first.pending, .customer)
            var second = try await device.session.resolveEdit(for: returned, resume: resume)
            if resume {
                XCTAssertTrue(second.addingCustomer)
                second = try await device.session.closeEdit(.customer, for: returned)
            }
            XCTAssertEqual(second.pending, .supplier)
            XCTAssertEqual(second.supplierDraft, supplier)
            let clean = try await device.session.resolveEdit(for: returned, resume: false)
            XCTAssertNil(clean.pending)
            XCTAssertNil(try device.vault.read(.party(device.user, device.shop)))
        }
    }

    func testLateSupplierRefusalCannotSettleANewerManagerCustomerSave() async throws {
        let device = setup()
        let owner = try await device.authenticated()
        await device.api.add(.delayed(device.reply("{}", status: 401)))
        let earlier = Task { try await device.session.addSupplier(supplier, for: owner) }
        try await device.api.awaitPending()
        let manager = try await signInAsManager(device)
        let current = PartyEdit(session: manager.sessionID, customer: customer, pending: true)
        try await device.session.saveEdit(current, for: manager)
        await device.api.complete()
        do {
            _ = try await earlier.value
            XCTFail("A stale response was accepted")
        } catch MerchantFailure.superseded {}
        let restored = try await device.session.restoreEdits(for: manager)
        XCTAssertEqual(restored.pending, .customer)
        XCTAssertEqual(restored.customerDraft, customer)
    }

    func testManagerCanSaveCustomerWithoutSeeingOrErasingOwnerSupplierSave() async throws {
        let device = setup()
        let owner = try await device.authenticated()
        let draft = PartyEdit(session: owner.sessionID, supplier: supplier, pending: true)
        try await device.session.saveEdit(draft, for: owner)
        let manager = try await signInAsManager(device)
        let privateState = try await device.session.restoreEdits(for: manager)
        XCTAssertNil(privateState.pending)
        XCTAssertEqual(privateState.supplierDraft.name, "")
        let editable = PartyEdit(session: manager.sessionID, customer: customer)
        try await device.session.saveEdit(editable, for: manager)
        let resumed = try await device.session.restoreEdits(for: manager)
        XCTAssertEqual(resumed.customerDraft, customer)
        let saved = device.reply(
            #"{"customerId":"new","name":"Check","phoneNumber":"9876543210","isActive":true,"creditLimit":0}"#
        )
        await device.api.add(.reply(saved))
        _ = try await device.session.addCustomer(customer, for: manager)
        let clean = try await device.session.restoreEdits(for: manager)
        XCTAssertNil(clean.pending)
        let returned = try await device.authenticated()
        let restored = try await device.session.restoreEdits(for: returned)
        XCTAssertEqual(restored.pending, .supplier)
        XCTAssertEqual(restored.supplierDraft, supplier)
        let posts = await device.api.writes(to: "customers")
        XCTAssertEqual(posts, 1)
    }

    func testSupplierNameLimitCountsUtf16AndLegacyOversizedDraftRemainsResolvable() async throws {
        let device = setup()
        let owner = try await device.authenticated()
        var draft = supplier
        draft.name = String(repeating: "a", count: 178) + "🚚"
        XCTAssertNil(PartyLogic.validateSupplier(draft))
        draft.name += "b"
        XCTAssertEqual(PartyLogic.validateSupplier(draft), "validation_failed")
        draft.name = "a" + String(repeating: "🚚", count: 105)
        try await device.session.saveEdit(
            PartyEdit(session: owner.sessionID, supplier: draft, pending: true),
            for: owner
        )
        var restored = try await device.session.restoreEdits(for: owner)
        XCTAssertEqual(restored.supplierDraft, draft)
        XCTAssertTrue((1...200).contains(restored.supplierSearch.utf16.count))
        restored.suppliersLoaded = true
        XCTAssertTrue(restored.canResolve(.supplier))
    }
}
