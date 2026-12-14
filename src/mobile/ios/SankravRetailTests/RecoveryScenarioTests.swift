import Foundation
import XCTest

@testable import SankravRetail

@MainActor
final class RecoveryScenarioTests: XCTestCase {
    private func setup() -> TestDevice { TestDevice() }

    func testBusyFirstShopReturnsDraftForExplicitReviewAfterEmptyMemberships() async throws {
        let device = setup()
        let account = try await device.authenticated(ownsShop: false)
        let refusal = device.reply(#"{"code":"Licence.Busy","enforced":false}"#, status: 409)
        await device.api.add(.reply(refusal), .reply(device.reply("[]")))
        let draft = try device.draft.payload()
        let result = try await device.session.createFirstShop(draft, for: account)
        XCTAssertEqual(result, .busy(draft))
        XCTAssertNil(try device.vault.read(.shop(account.userID)))
        let calls = await device.api.requests
        XCTAssertEqual(calls.map(\.route), ["auth/login", "shops", "shops/me"])
    }

    func testEnforcementMetadataDoesNotHideTheStatusOrRetryDeadline() {
        let deadline = Date.now.addingTimeInterval(20)
        var reply = setup().reply(#"{"code":"Licence.Busy","enforced":true}"#, status: 429)
        reply.retryAfter = deadline
        XCTAssertThrowsError(try reply.validated()) { error in
            let refusal = error as? MerchantFailure
            XCTAssertEqual(refusal?.message, "throttled")
            XCTAssertEqual(refusal?.retryAt, deadline)
        }
    }

    func testLostFirstShopRequiresExplicitLoginAfterScopeChanges() async throws {
        let device = setup()
        _ = try await device.authenticated(ownsShop: false)
        let model = RetailModel(session: device.session)
        model.start()
        while model.busy { await Task.yield() }
        XCTAssertEqual(model.destination, .shop)
        model.shop = device.draft
        model.shop.step = .review
        await device.api.stubRead("auth/phone/availability", [device.reply(#"{"enabled":false}"#)])
        await device.api.add(
            .dropped,
            .reply(device.reply("{}", status: 401)),
            .reply(device.login(secret: "rotated"))
        )
        model.saveShop()
        while model.busy { await Task.yield() }
        XCTAssertEqual(model.destination, .identity)
        XCTAssertEqual(model.notice, "session_expired")
        XCTAssertTrue(model.identity.password.isEmpty)
        let automatic = await device.api.writes(to: "auth/login")
        XCTAssertEqual(automatic, 1)
        XCTAssertNotNil(try device.vault.read(.shop(device.user)))

        let preview = device.reply(
            #"{"shopId":"\#(device.shop)","eligible":false,"reason":"CoverageExists","prospectiveEnd":"2027-02-24T00:00:00Z"}"#
        )
        await device.api.add(.reply(device.login(secret: "new-session")), .reply(preview))
        try await device.stubWorkspace()
        model.identity.identifier = "sample@example.test"
        model.identity.password = "fixture"
        model.login()
        while model.busy { await Task.yield() }
        await model.dashboardTask?.value
        await model.workspaceTasks.subscription?.value
        XCTAssertEqual(model.dashboardShop?.shopId, device.shop)
        XCTAssertNil(try device.vault.read(.shop(device.user)))
        let signIns = await device.api.writes(to: "auth/login")
        let creates = await device.api.writes(to: "shops")
        XCTAssertEqual(signIns, 2)
        XCTAssertEqual(creates, 1)
    }

    func testShopDraftAndPendingPartySaveStayScopedAcrossRestart() async throws {
        let device = setup()
        let account = try await device.authenticated(ownsShop: false)
        try await device.session.saveShopEdit(device.draft, for: account)
        let restart = device.restarted
        await device.api.add(.reply(device.login(ownsShop: false, secret: "rotated")))
        let resumed = try await restart.restore()
        let draft = try await restart.restoreShopEdit(for: XCTUnwrap(resumed))
        XCTAssertEqual(draft, device.draft)

        let owner = try await device.authenticated()
        let customer = CustomerDraft(step: .form, name: "Sample", phoneNumber: "1234567")
        await device.api.add(.dropped)
        for _ in 0..<2 {
            do {
                _ = try await device.session.addCustomer(customer, for: owner)
                XCTFail("Unknown save must require reconciliation")
            } catch MerchantFailure.partyUncertain {}
        }
        let posts = await device.api.writes(to: "customers")
        XCTAssertEqual(posts, 1)
        let restored = device.restarted
        await device.api.add(.reply(device.login(secret: "after-loss")))
        let current = try await restored.restore()
        let user = try XCTUnwrap(current)
        let state = try await restored.restoreEdits(for: user)
        XCTAssertEqual(state.pending, .customer)
        XCTAssertEqual(state.customerSearch, "1234567")
        XCTAssertFalse(state.canResolve(.customer))
        let review = try await restored.resolveEdit(for: user, resume: true)
        XCTAssertEqual(review.customerDraft, customer)
        XCTAssertTrue(review.addingCustomer)
        XCTAssertNil(review.pending)
    }

    func testLogoutOnlyWarnsAfterLocalCleanupFails() async throws {
        let device = setup()
        let model = try await workspace(device)
        let available = device.reply(#"{"enabled":false}"#)
        await device.api.stubRead("auth/phone/availability", [available, available])
        await device.api.add(.delayed(device.reply("", status: 204)))
        model.logout()
        await device.api.awaitPending()
        XCTAssertEqual(model.destination, .identity)
        XCTAssertNil(try device.vault.read(.session))
        XCTAssertFalse(model.logoutIncomplete)
        await device.api.complete()
        while model.busy { await Task.yield() }
        XCTAssertFalse(model.logoutIncomplete)

        device.vault.failWrites(to: .session)
        model.logout()
        while model.busy { await Task.yield() }
        XCTAssertTrue(model.logoutIncomplete)
        device.vault.failWrites(to: nil)
        model.logout()
        while model.busy { await Task.yield() }
        XCTAssertFalse(model.logoutIncomplete)
    }

    func testUnreadableDraftDoesNotBlockWorkspaceOrOverwriteUnconfirmedEvidence() async throws {
        let device = setup()
        let key = VaultKey.party(device.user, device.shop)
        let invalid = Data("{broken".utf8)
        try device.vault.replace(invalid, for: key)
        let model = try await workspace(device)
        XCTAssertEqual(model.dashboardShop?.id, device.shop)
        XCTAssertNotNil(model.dashboard.overview)
        XCTAssertNil(model.parties.pending)
        XCTAssertFalse(model.parties.addingCustomer || model.parties.addingSupplier)
        let owner = try XCTUnwrap(model.account)
        do {
            _ = try await device.session.closeEdit(.customer, for: owner)
            XCTFail("Unreadable edit was overwritten")
        } catch MerchantFailure.storage {}
        XCTAssertEqual(try device.vault.read(key), invalid)
    }

    func testFailedRefreshRetainsOnlyFiguresForTheSameShopAndRange() async throws {
        let device = setup()
        let model = try await workspace(device)
        let overview = try XCTUnwrap(model.dashboard.overview)
        model.setDashboardAlertsPage(2)
        await device.api.add(.dropped, .dropped)
        model.refreshDashboard()
        XCTAssertTrue(model.dashboard.loading)
        XCTAssertEqual(model.dashboard.overview, overview)
        await model.dashboardTask?.value
        XCTAssertEqual(model.dashboard.errorKey, "offline")
        XCTAssertEqual(model.dashboard.overview, overview)
        XCTAssertEqual(model.dashboard.alertsPage, 2)
        model.selectDashboardPeriod(.last30)
        XCTAssertNil(model.dashboard.overview)
        await model.dashboardTask?.value
        XCTAssertNil(model.dashboard.overview)
    }

    func testLogoutMarkerBlocksRestartAndLateRefreshIsRevoked() async throws {
        let device = setup()
        _ = try await device.authenticated()
        device.vault.failWrites(to: .session)
        await device.api.add(.dropped)
        do {
            try await device.session.signOut()
            XCTFail("Expected incomplete local logout")
        } catch MerchantFailure.storage {}
        device.vault.failWrites(to: nil)
        let account = try await device.restarted.restore()
        XCTAssertNil(account)

        let owner = try await device.authenticated()
        await device.api.add(
            .reply(device.reply("{}", status: 401)),
            .delayed(device.login(secret: "successor")),
            .reply(device.reply("", status: 204))
        )
        let request = Task { try await device.session.read("dashboard", for: owner) }
        await device.api.awaitPending()
        try await device.session.signOut()
        await device.api.complete()
        do {
            _ = try await request.value
            XCTFail("Late successor was published")
        } catch MerchantFailure.superseded {}
        let revocations = await device.api.writes(to: "auth/token/revoke")
        XCTAssertEqual(revocations, 2)
        XCTAssertNil(try device.vault.read(.session))
    }

    func testWorkspaceClearsOldShopAfterMembershipLoss() async throws {
        let device = setup()
        let model = try await workspace(device)
        XCTAssertNotNil(model.dashboardShop)
        await device.api.add(
            .reply(device.reply("{}", status: 401)),
            .reply(device.login(ownsShop: false, secret: "other"))
        )
        model.refreshDashboard()
        await model.dashboardTask?.value
        XCTAssertEqual(model.destination, .identity)
        XCTAssertNil(model.dashboardShop)
        XCTAssertNil(model.dashboard.overview)
        XCTAssertNil(model.subscription.status)
        XCTAssertEqual(model.notice, "session_expired")
    }

    func testCompetingTrialAndSupersedingPaidCoverageAreIndependentOfConsent() async throws {
        let device = setup()
        let account = try await device.authenticated()
        let conflict = device.reply(#"{"code":"Trial.OperationPending"}"#, status: 409)
        await device.api.add(.reply(conflict))
        let pending = try await device.session.acceptTrial(device.preview, for: account)
        XCTAssertEqual(pending, .pending(nil))
        XCTAssertNil(try device.vault.read(device.trialKey))

        let acceptance = Acceptance(policy: try XCTUnwrap(device.preview.policy))
        try device.vault.save(TrialRecord(acceptance: acceptance), for: device.trialKey)
        let paid = String(decoding: device.subscription.data, as: UTF8.self)
            .replacingOccurrences(of: "\"Trial\"", with: "\"Paid\"")
        await device.api.add(
            .reply(device.receipt("Applied", key: acceptance.operationKey)),
            .reply(device.reply(paid))
        )
        let result = try await device.session.trial(for: account)
        guard case .active = result else { return XCTFail("Verified paid coverage should open the workspace") }
        XCTAssertNil(try device.vault.read(device.trialKey))
        XCTAssertNil(try device.reply(paid).decode(Subscription.self).trialDeadline(shop: device.shop))
    }

    func testDeniedAffiliationDoesNotKeepInaccessibleSelection() async throws {
        let device = setup()
        let account = try await device.authenticated()
        let billing = BillingAccount(accountId: device.accountID, name: "Example", role: "Owner")
        await device.api.add(.reply(device.reply(#"{"code":"Billing.AccountAccessDenied"}"#, status: 403)))
        do {
            _ = try await device.session.link(.request(billing), for: account)
            XCTFail("Expected refusal")
        } catch MerchantFailure.rejected(403, _, _, _) {}
        XCTAssertNil(try device.vault.read(.affiliation(device.user, device.shop)))
    }

    func testAddressEditKeepsMostRecentDestination() {
        var form = IdentityForm()
        form.identifier = "old@example.test"
        form.move(to: .mail(.registration))
        form.email = "new@example.test"
        form.move(to: .inbox(.registration))
        form.move(to: .mail(.registration))
        XCTAssertEqual(form.email, "new@example.test")
    }

    func testIdentityAndCreditBoundariesAndManualGstMatchTheMerchant() throws {
        XCTAssertTrue(GSTRegistration.validPhone("1234567"))
        XCTAssertFalse(GSTRegistration.validPhone("abc1234567890"))
        XCTAssertFalse(GSTRegistration.validPhone("1234567890123456"))
        var customer = CustomerDraft(
            registeredChoice: true,
            lookupGstin: "27AAPFU0939F1ZV",
            name: "Example",
            phoneNumber: "1234567",
            creditTermsDays: "0"
        )
        customer.useManualEntry()
        XCTAssertEqual(customer.gstin, customer.lookupGstin)
        customer.selectType(.regular)
        XCTAssertNil(PartyLogic.validateCustomer(customer, isOwner: true, canManageCredit: true))
        customer.lookupId = "old"
        customer.editTaxNumber("29")
        XCTAssertNil(customer.lookupId)
        XCTAssertEqual(customer.stateCode, "29")
        var supplier = SupplierDraft(
            registeredChoice: true,
            lookupGstin: "27AAPFU0939F1ZV",
            name: "Supplier",
            address: "Test",
            city: "Mumbai",
            pin: "400001"
        )
        supplier.useManualEntry()
        XCTAssertEqual(supplier.pan, "AAPFU0939F")
        XCTAssertNotNil(PartyLogic.validateSupplier(supplier))
        supplier.selectType(.regular)
        XCTAssertNil(PartyLogic.validateSupplier(supplier))
        supplier.pan = "ABCDE1234F"
        XCTAssertNotNil(PartyLogic.validateSupplier(supplier))
        supplier.lookupId = "old"
        supplier.selectType(.overseas)
        XCTAssertNil(supplier.lookupId)
        XCTAssertNil(PartyLogic.buildSupplierPayload(supplier).gstin)
    }

    func testInvalidRangeClearsTheOldResultWithoutStartingAnotherRead() async throws {
        let device = setup()
        let model = try await workspace(device)
        let date = Date()
        model.selectDashboardCustomDates(from: date, to: date.addingTimeInterval(-86400))
        XCTAssertTrue(model.dashboard.reversedRange)
        XCTAssertFalse(model.dashboard.loading)
        XCTAssertNil(model.dashboard.overview)
        let now = try Date.ISO8601FormatStyle().parse("2026-12-14T19:00:00Z")
        let zone = try XCTUnwrap(TimeZone(identifier: "Asia/Kolkata"))
        let end = DashboardFormat.businessDay(now, zone: zone)
        XCTAssertEqual(DashboardFormat.isoDate(end), "2026-12-15")
        XCTAssertThrowsError(try device.reply("{}").decode(DashboardOverviewDTO.self))
    }

    private func workspace(_ device: TestDevice) async throws -> RetailModel {
        let model = RetailModel(session: device.session)
        _ = try await device.authenticated()
        let preview = device.reply(
            #"{"shopId":"\#(device.shop)","eligible":false,"reason":"CoverageExists","prospectiveEnd":"2027-02-24T00:00:00Z"}"#
        )
        await device.api.add(.reply(preview))
        try await device.stubWorkspace()
        model.start()
        while model.busy { await Task.yield() }
        await model.dashboardTask?.value
        await model.workspaceTasks.subscription?.value
        return model
    }

    func testPartyEditorsRetainSelectionThroughBothDirections() async throws {
        for customer in [true, false] {
            let device = setup()
            let model = try await workspace(device)
            if customer {
                model.openAddCustomer()
                model.parties.customerDraft.step = .form
            } else {
                model.openAddSupplier()
                model.parties.supplierDraft.step = .form
            }
            let screen = HostedScreen(model)
            defer { screen.close() }
            let compact = CGSize(width: 360, height: 720)
            let wide = CGSize(width: 1024, height: 760)
            try await screen.resize(compact)
            let key = customer ? "customer_name" : "supplier_name"
            let field = try screen.input(key)
            field.text = "sample"
            field.sendActions(for: .editingChanged)
            let position = try XCTUnwrap(field.position(from: field.beginningOfDocument, offset: 3))
            field.selectedTextRange = field.textRange(from: position, to: position)
            for size in [wide, compact, wide] {
                try await screen.resize(size)
                let current = try screen.input(key)
                XCTAssertTrue(current === field)
                XCTAssertEqual(current.text, "sample")
                let selection = try XCTUnwrap(current.selectedTextRange)
                XCTAssertEqual(current.offset(from: current.beginningOfDocument, to: selection.start), 3)
                XCTAssertGreaterThanOrEqual(current.bounds.height, Measure.touch)
            }
            let posts = await device.api.writes(to: customer ? "customers" : "suppliers")
            XCTAssertEqual(posts, 0)
        }
    }

    func testSubscriptionDetailsRemainExpandedAndReachableAfterResizing() async throws {
        let device = setup()
        let model = try await workspace(device)
        XCTAssertNotNil(model.subscription.status)
        let screen = HostedScreen(subscription: model)
        defer { screen.close() }
        let compact = CGSize(width: 360, height: 680)
        try await screen.resize(compact)
        let collapsed = try screen.verticalContentHeight()
        model.toggleSubscriptionDetails()
        try await screen.resize(compact)
        XCTAssertGreaterThan(try screen.verticalContentHeight(), collapsed)
        for size in [CGSize(width: 960, height: 550), compact] {
            try await screen.resize(size)
            XCTAssertTrue(model.subscription.detailsExpanded)
            let top = screen.image()
            let bottom = try await screen.scrollToEnd()
            XCTAssertNotNil(bottom)
            XCTAssertNotEqual(top.pngData(), bottom?.pngData())
        }
        XCTAssertGreaterThan(try screen.verticalContentHeight(), collapsed)
        let requests = await device.api.requests
        XCTAssertEqual(requests.filter { $0.route.hasSuffix("/trading-authority") }.count, 1)
    }

    func testSubscriptionRejectsMismatchedStatusAndForeignAuthority() async throws {
        let device = setup()
        let owner = try await device.authenticated()
        let other = TestDevice()
        await device.api.add(.reply(other.subscription))
        do {
            _ = try await device.session.loadSubscriptionSnapshot(for: owner)
            XCTFail("Wrong shop reached workspace")
        } catch MerchantFailure.invalidResponse {}
        let foreign = device.reply(
            """
            {"schemaVersion":1,"shopId":"\(other.shop)","enforced":true,
             "authorityVerifiedAt":"2026-01-01T00:00:00Z","validUntil":"2099-02-10T00:00:00Z"}
            """
        )
        await device.api.add(.reply(device.subscription), .reply(foreign))
        let snapshot = try await device.session.loadSubscriptionSnapshot(for: owner)
        XCTAssertNil(snapshot.authority)
        XCTAssertEqual(snapshot.authorityErrorKey, "sub_authority_unavailable")
        for (code, key) in [
            ("Licence.Busy", "sub_authority_busy"),
            ("Licence.Expired", "sub_authority_expired"),
            ("Licence.PendingActivation", "sub_authority_pending"),
        ] {
            let denial = device.reply(
                #"{"code":"\#(code)","enforced":false}"#,
                status: code == "Licence.Busy" ? 409 : 403
            )
            await device.api.add(.reply(device.subscription), .reply(denial))
            let value = try await device.session.loadSubscriptionSnapshot(for: owner)
            XCTAssertEqual(value.authorityErrorKey, key)
            XCTAssertEqual(value.denialEnforced, false)
            XCTAssertNil(value.authority)
        }
    }

    func testLookupBackoffSurvivesClosingTheEditorWithoutBlockingManualEntry() async throws {
        let device = setup()
        let model = try await workspace(device)
        model.openAddCustomer()
        await device.api.add(.reply(device.reply(#"{"retryAfterSeconds":20}"#, status: 202)))
        model.parties.customerDraft.lookupGstin = "27AAPFU0939F1ZV"
        model.lookupCustomerGST()
        await model.workspaceTasks.partyLookup?.value
        XCTAssertTrue(model.parties.throttled.keys.contains(.customerLookup))
        model.closeAddCustomer()
        model.openAddCustomer()
        model.parties.customerDraft.lookupGstin = "27AAPFU0939F1ZV"
        model.lookupCustomerGST()
        XCTAssertFalse(model.parties.submitting)
        let calls = await device.api.writes(to: "parties/gst-lookup")
        XCTAssertEqual(calls, 1)
    }

    func testSharedDirectoryAndEntitlementFixtureRetainsPaiseAndScope() throws {
        struct Payload: Decodable {
            let shopId: UUID
            let status: ShopSubscriptionStatusDTO
            let authority: ShopTradingAuthorityDTO
            let customers: DirectoryPage<CustomerDTO>
            let suppliers: DirectoryPage<SupplierDTO>
            let denial: SafeDenial
            let destinations: [String: [String]]
        }
        struct SafeDenial: Decodable {
            let code: String
            let enforced: Bool
        }
        let file = Bundle(for: Self.self)
            .url(forResource: "workspace-v1", withExtension: "json", subdirectory: "fixtures")
        let fixture = try MerchantJSON.decoder().decode(Payload.self, from: Data(contentsOf: XCTUnwrap(file)))
        XCTAssertEqual(fixture.status.shopId?.lowercased(), fixture.shopId.uuidString.lowercased())
        XCTAssertEqual(fixture.authority.shopId, fixture.status.shopId)
        XCTAssertEqual(fixture.customers.items.first?.outstandingDue, Decimal(string: "90071992547409.93"))
        XCTAssertEqual(fixture.suppliers.items.first?.balanceDue, Decimal(string: "-0.01"))
        XCTAssertEqual(fixture.denial.code, "Licence.Expired")
        XCTAssertFalse(fixture.denial.enforced)
        for (role, expected) in fixture.destinations {
            let actual = DashboardNavigation.availableSections(for: role).flatMap(\.items).map(\.id)
            XCTAssertEqual(actual, expected)
        }
    }
}
