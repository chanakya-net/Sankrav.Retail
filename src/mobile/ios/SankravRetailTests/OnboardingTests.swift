import Foundation
import XCTest

@testable import SankravRetail

@MainActor
final class OnboardingTests: XCTestCase {
    private func setup() -> TestDevice { TestDevice() }

    func testGSTChecksumExpiryAndManualEntry() async throws {
        let device = setup()
        let account = try await device.authenticated(ownsShop: false)
        var shop = ShopDraft()
        shop.chooseRegistration(true)
        shop.gstin = "27AAPFU0939F1ZV"
        let result = RegistrationLookup(
            lookupId: UUID(),
            gstin: shop.gstin,
            legalName: "Authorized name",
            tradeName: nil,
            taxpayerType: "Regular",
            address: nil,
            status: "Active"
        )
        shop.acceptLookup(result)
        XCTAssertEqual(shop.step, .details)
        XCTAssertEqual(shop.stateCode, "27")
        XCTAssertEqual(shop.regime, .regular)
        XCTAssertNil(shop.attestation)
        shop.attestation = .exempt
        shop.city = "Mumbai"
        shop.address = "Example road"
        shop.state = "Maharashtra"
        shop.pincode = "400001"
        let request = try shop.payload()
        XCTAssertEqual(request.gstLookupId, result.lookupId)
        let expired = device.reply(#"{"code":"Shop.GstLookupExpired"}"#, status: 409)
        await device.api.add(.reply(expired), .reply(device.reply("[]")))
        let resultAfterExpiry = try await device.session.createFirstShop(request, for: account)
        XCTAssertEqual(resultAfterExpiry, .expired(request))
        try shop.enterManually()
        XCTAssertNil(try shop.payload().gstLookupId)
        XCTAssertEqual(shop.name, "Authorized name")
        shop.updateNumber("27AAPFU0939F1ZW")
        XCTAssertFalse(GSTRegistration.valid(shop.normalizedGST))
        XCTAssertNil(shop.attestation)
        XCTAssertThrowsError(try shop.payload())
    }

    func testFirstShopTimeoutRecoversSavedMembershipAndNeverCreatesTwice() async throws {
        let device = setup()
        let account = try await device.authenticated(ownsShop: false)
        await device.api.add(.dropped, .reply(device.reply(device.memberships)), .reply(device.switched))
        let outcome = try await device.session.createFirstShop(device.draft.payload(), for: account)
        guard case .current(let saved) = outcome else { return XCTFail("Missing scoped account") }
        XCTAssertEqual(saved.activeShopID, device.shop)
        XCTAssertNil(try device.vault.read(.shop(account.userID)))
        let writes = await device.api.writes(to: "shops")
        XCTAssertEqual(writes, 1)
        let requests = await device.api.requests
        XCTAssertEqual(requests.map(\.route), ["auth/login", "shops", "shops/me", "shops/switch"])
    }

    func testUncertainShopDoesNotRepostAfterRestartOrExposeToAnotherUser() async throws {
        let device = setup()
        let owner = try await device.authenticated(ownsShop: false)
        let draft = try device.draft.payload()
        await device.api.add(.dropped, .dropped)
        let pending = try await device.session.createFirstShop(draft, for: owner)
        XCTAssertEqual(pending, .uncertain)
        XCTAssertEqual(try device.vault.load(ShopAttempt.self, from: .shop(owner.userID))?.draft, draft)
        let other = setup()
        let restart = device.restarted
        await device.api.add(.reply(other.login(ownsShop: false)))
        let stranger = try await restart.passwordLogin(identifier: "other@example.test", password: "fixture")
        let next = try await restart.openShops(for: stranger)
        XCTAssertEqual(next, .create)
        XCTAssertNil(try device.vault.read(.shop(other.user)))
        await device.api.add(.reply(device.login(ownsShop: false)), .reply(device.reply("[]")))
        let returned = try await restart.passwordLogin(identifier: "owner@example.test", password: "fixture")
        let recovered = try await restart.openShops(for: returned)
        XCTAssertEqual(recovered, .uncertain)
        let duplicate = try await restart.createFirstShop(draft, for: returned)
        XCTAssertEqual(duplicate, .uncertain)
        let count = await device.api.writes(to: "shops")
        XCTAssertEqual(count, 1)
    }

    func testNoShopCreationIfCredentialStoreCannotRecordIntent() async throws {
        let device = setup()
        let owner = try await device.authenticated(ownsShop: false)
        device.vault.failWrites(to: .shop(owner.userID))
        do {
            _ = try await device.session.createFirstShop(device.draft.payload(), for: owner)
            XCTFail("Mutated without durable intent")
        } catch MerchantFailure.storage {}
        let count = await device.api.writes(to: "shops")
        XCTAssertEqual(count, 0)
    }

    func testConcurrentSavesOnlySendOneShopRequest() async throws {
        let device = setup()
        let owner = try await device.authenticated(ownsShop: false)
        await device.api.add(.delayed(device.switched))
        let initial = Task { try await device.session.createFirstShop(device.draft.payload(), for: owner) }
        await device.api.awaitPending()
        let next = try await device.session.createFirstShop(device.draft.payload(), for: owner)
        XCTAssertEqual(next, .uncertain)
        await device.api.complete()
        _ = try await initial.value
        let count = await device.api.writes(to: "shops")
        XCTAssertEqual(count, 1)
    }

    func testOfflineReservationMustMatchRoleShopUserAndCurrentSessionAndStillRequiresProvisioning() async throws {
        let device = setup()
        let owner = try await device.authenticated()
        let range = ReservationScope(user: device.user, shop: device.shop, session: device.sessionID)
        XCTAssertEqual(IssuanceRestriction.reason(owner, reservation: range), .provisioning)
        XCTAssertEqual(IssuanceRestriction.reason(owner, reservation: nil), .provisioning)
        for role in ["Owner", "Manager", "Staff", "Unexpected"] {
            let store = Membership(shopId: device.shop, shopName: "Store", role: role, city: nil)
            let changed = Account(
                userID: owner.userID,
                sessionID: UUID(),
                activeShopID: device.shop,
                memberships: [store]
            )
            let expected: IssuanceRestriction = ["Owner", "Manager"].contains(role) ? .session : .role
            XCTAssertEqual(IssuanceRestriction.reason(changed, reservation: range), expected)
        }
        for invalid in [
            ReservationScope(user: UUID(), shop: device.shop, session: device.sessionID),
            ReservationScope(user: device.user, shop: UUID(), session: device.sessionID),
        ] {
            XCTAssertEqual(IssuanceRestriction.reason(owner, reservation: invalid), .session)
        }
    }
}
