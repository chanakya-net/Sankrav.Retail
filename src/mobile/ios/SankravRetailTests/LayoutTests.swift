import SwiftUI
import XCTest

@testable import SankravRetail

@MainActor
final class LayoutTests: XCTestCase {
    private let outer = CGSize(width: 360, height: 720)
    private let inner = CGSize(width: 1024, height: 760)
    private let short = CGSize(width: 740, height: 315)

    private func setup(_ device: TestDevice) async throws -> HostedScreen {
        let model = RetailModel(session: device.session)
        let screen = HostedScreen(model)
        model.start()
        try await model.awaitReady()
        return screen
    }

    func testLiveIdentifierAndCursorSurviveBothDirectionsAndKeyboardResize() async throws {
        let device = TestDevice()
        let screen = try await setup(device)
        defer { screen.close() }
        try await screen.resize(outer)
        let initial = try screen.input("identifier")
        XCTAssertTrue(initial.becomeFirstResponder())
        defer { initial.resignFirstResponder() }
        initial.text = "sample"
        initial.sendActions(for: .editingChanged)
        let position = try XCTUnwrap(initial.position(from: initial.beginningOfDocument, offset: 3))
        initial.selectedTextRange = initial.textRange(from: position, to: position)
        var prefix = "sam"
        let sizes = [inner, outer, inner, short, inner, outer]
        for (size, character) in zip(sizes, "abcdef") {
            try await screen.resize(size)
            let current = try screen.input("identifier")
            XCTAssertTrue(current === initial)
            XCTAssertTrue(current.isFirstResponder)
            XCTAssertEqual(current.text, prefix + "ple")
            XCTAssertEqual(screen.model.identity.identifier, prefix + "ple")
            let selection = try XCTUnwrap(current.selectedTextRange)
            XCTAssertTrue(selection.isEmpty)
            XCTAssertEqual(current.offset(from: current.beginningOfDocument, to: selection.start), prefix.count)
            current.insertText(String(character))
            prefix.append(character)
            XCTAssertEqual(current.text, prefix + "ple")
            XCTAssertEqual(screen.model.identity.identifier, prefix + "ple")
            XCTAssertGreaterThanOrEqual(current.bounds.height, Measure.touch)
        }
        let count = await device.api.writes(to: "auth/login")
        XCTAssertEqual(count, 0)
    }

    func testEmailPhoneAndPasswordRecoveryKeepCurrentTaskAndNeverResendOnResize() async throws {
        let device = TestDevice()
        await device.api.add(.reply(device.reply(#"{"enabled":true}"#)))
        let screen = try await setup(device)
        defer { screen.close() }
        let model = screen.model
        for purpose in [EmailPurpose.registration, .reset] {
            model.navigate(.mail(purpose))
            try await screen.resize(inner)
            let field = try screen.input("email")
            field.text = "example@example.test"
            field.sendActions(for: .editingChanged)
            await device.api.add(.reply(device.reply("{}", status: 202)))
            model.sendEmail(purpose)
            try await model.awaitReady()
            for size in [outer, inner, outer] {
                try await screen.resize(size)
                XCTAssertEqual(model.identity.step, .inbox(purpose))
                XCTAssertEqual(model.identity.email, "example@example.test")
            }
            model.navigate(.login)
        }
        model.navigate(.phone(.enrollment))
        model.identity.phone = "9876543210"
        let challenge = device.reply(
            """
            {"challengeId":"\(UUID())","maskedDestination":"***","resendAllowedAt":"2099-02-20T10:10:00Z",
            "expiresAt":"2099-02-20T10:12:00Z"}
            """
        )
        await device.api.add(.reply(challenge))
        model.sendCode(.enrollment)
        try await model.awaitReady()
        model.identity.firstName = "Example"
        model.identity.code = "1234"
        for size in [inner, outer, inner] {
            try await screen.resize(size)
            XCTAssertEqual(try screen.input("first_name").text, "Example")
            XCTAssertEqual(try screen.input("code_label").text, "1234")
        }
        let calls = await device.api.requests.filter { $0.body != nil }
        XCTAssertEqual(calls.count, 3)
        XCTAssertNil(try device.vault.read(.session))
    }

    func testVerificationCodeSurvivesResizeButIsClearedForANewChallenge() async throws {
        let device = TestDevice()
        await device.api.add(.reply(device.reply(#"{"enabled":true}"#)))
        let screen = try await setup(device)
        defer { screen.close() }
        let model = screen.model
        let challenge = PhoneChallenge(
            challengeId: UUID(),
            maskedDestination: "••••1234",
            resendAllowedAt: .distantPast,
            expiresAt: .now.addingTimeInterval(300)
        )
        model.identity.move(to: .code(.enrollment, challenge))
        try await screen.resize(outer)
        let code = try screen.input("code_label")
        XCTAssertEqual(code.textContentType, .oneTimeCode)
        code.text = "001234"
        code.sendActions(for: .editingChanged)
        model.identity.firstName = "Ananya"
        try await screen.resize(inner)
        XCTAssertEqual(try screen.input("code_label").text, "001234")
        let next = PhoneChallenge(
            challengeId: UUID(),
            maskedDestination: challenge.maskedDestination,
            resendAllowedAt: .distantPast,
            expiresAt: challenge.expiresAt
        )
        model.identity.move(to: .code(.enrollment, next))
        try await screen.resize(outer)
        XCTAssertEqual(try screen.input("code_label").text, "")
        XCTAssertEqual(try screen.input("first_name").text, "Ananya")
        let writes = await device.api.writes(to: "auth/phone/enrollment/request")
        XCTAssertEqual(writes, 0)
    }

    func testManualGSTEntryPreservesShopAndFocusThroughResizing() async throws {
        let device = TestDevice()
        _ = try await device.authenticated(ownsShop: false)
        let screen = try await setup(device)
        defer { screen.close() }
        let model = screen.model
        model.shop.chooseRegistration(true)
        try await screen.resize(outer)
        let gstin = try screen.input("gstin")
        gstin.text = "29AAACF7412K1ZI"
        gstin.sendActions(for: .editingChanged)
        model.manualDetails()
        try await screen.resize(outer)
        XCTAssertEqual(model.shop.stateCode, "29")
        let name = try screen.input("shop_name")
        XCTAssertTrue(name.becomeFirstResponder())
        defer { name.resignFirstResponder() }
        name.text = "Market"
        name.sendActions(for: .editingChanged)
        for size in [inner, short, outer] {
            try await screen.resize(size)
            XCTAssertTrue(try screen.input("shop_name") === name)
            XCTAssertTrue(name.isFirstResponder)
            XCTAssertEqual(model.shop.name, "Market")
            XCTAssertEqual(model.shop.normalizedGST, "29AAACF7412K1ZI")
        }
    }

    func testShopEditsReviewAndInFlightSaveRetainOneIdentity() async throws {
        let device = TestDevice()
        _ = try await device.authenticated(ownsShop: false)
        let screen = try await setup(device)
        defer { screen.close() }
        let model = screen.model
        model.shop = device.draft
        model.manualDetails()
        for size in [outer, inner, outer, short, inner] {
            try await screen.resize(size)
            XCTAssertEqual(model.shop.step, .details)
            XCTAssertEqual(try screen.input("shop_name").text, device.draft.name)
        }
        model.shopStep(.review)
        try await screen.resize(outer)
        XCTAssertEqual(model.shop.step, .review)
        model.shopStep(.details)
        XCTAssertEqual(model.shop.name, device.draft.name)
        model.shopStep(.review)
        await device.api.add(.delayed(device.switched), .reply(preview(device)))
        model.saveShop()
        try await device.api.awaitPending()
        for size in [outer, inner, outer, inner] {
            try await screen.resize(size)
            model.saveShop()
            XCTAssertTrue(model.busy)
        }
        await device.api.complete()
        try await model.awaitReady()
        XCTAssertEqual(model.destination, .trial)
        XCTAssertEqual(model.account?.activeShopID, device.shop)
        let count = await device.api.writes(to: "shops")
        XCTAssertEqual(count, 1)
    }

    func testTrialOfferRequiresNewConsentAfterRefresh() async throws {
        let device = TestDevice()
        _ = try await device.authenticated()
        await device.api.add(.reply(preview(device)), .reply(preview(device)))
        let screen = try await setup(device)
        defer { screen.close() }
        let model = screen.model
        try await screen.resize(outer)
        XCTAssertEqual(model.trial.taskTitle, "trial_title")
        model.consent = true
        model.refreshTrial()
        try await model.awaitReady()
        try await screen.resize(inner)
        XCTAssertEqual(model.trial.taskTitle, "trial_title")
        XCTAssertFalse(model.consent)
        model.acceptTrial()
        let writes = await device.api.writes(to: device.trialPath)
        XCTAssertEqual(writes, 0)
    }

    func testOwnerConsentAndPendingOperationSurviveResizeAndSuspension() async throws {
        let device = TestDevice()
        _ = try await device.authenticated()
        await device.api.add(.reply(preview(device)))
        let screen = try await setup(device)
        defer { screen.close() }
        let model = screen.model
        guard case .eligible = model.trial else { return XCTFail("Expected trial preview") }
        XCTAssertNil(model.dashboardShop)
        model.consent = true
        for size in [inner, outer, inner] {
            try await screen.resize(size)
            XCTAssertTrue(model.consent)
        }
        await device.api.add(.delayed(device.reply("{}", status: 503)))
        model.acceptTrial()
        try await device.api.awaitPending()
        let record = try XCTUnwrap(device.vault.load(TrialRecord.self, from: device.trialKey))
        for size in [outer, inner, outer] {
            try await screen.resize(size)
            model.acceptTrial()
            XCTAssertEqual(model.trial, .pending(nil))
            XCTAssertEqual(try device.vault.load(TrialRecord.self, from: device.trialKey), record)
        }
        model.changeActivity(active: false)
        await device.api.complete()
        try await model.awaitReady()
        XCTAssertEqual(model.trial, .uncertain)
        await device.api.add(
            .reply(device.receipt("Applied", key: record.acceptance.operationKey)),
            .reply(device.subscription)
        )
        model.retryTrial()
        try await model.awaitReady()
        guard case .active = model.trial else { return XCTFail("Entitlement was not confirmed") }
        for size in [outer, inner, outer] {
            try await screen.resize(size)
            XCTAssertEqual(model.dashboardShop?.shopId, device.shop)
        }
        let count = await device.api.writes(to: device.trialPath)
        XCTAssertEqual(count, 1)
    }

    func testAffiliationFormKeepsSelectionAndNameAcrossSizeChanges() async throws {
        let device = TestDevice()
        _ = try await device.authenticated()
        let missing = device.reply(
            """
            {"shopId":"\(device.shop)","eligible":false,"reason":"AffiliationRequired","prospectiveEnd":"2027-02-24T00:00:00Z"}
            """
        )
        await device.api.add(.reply(missing), .reply(device.reply(#"{"accounts":[]}"#)))
        let screen = try await setup(device)
        defer { screen.close() }
        screen.model.billingName = "Example billing"
        for size in [inner, outer, inner, short, outer] {
            try await screen.resize(size)
            XCTAssertEqual(screen.model.trial, .affiliation(.accounts([])))
            XCTAssertEqual(try screen.input("billing_name").text, "Example billing")
        }
        let calls = await device.api.writes(to: "billing/accounts")
        XCTAssertEqual(calls, 0)
    }

    func testBookTabletopAndOcclusionNeverIntersectPrimaryPane() {
        let vertical = CGRect(x: 492, y: 0, width: 40, height: 760)
        let horizontal = CGRect(x: 0, y: 360, width: 1024, height: 40)
        let corner = CGRect(x: 940, y: 0, width: 84, height: 220)
        for obstacles in [[vertical], [horizontal], [corner], [vertical, corner]] {
            let regions = AdaptiveRegions(size: inner, reserved: obstacles, largeText: false)
            for obstruction in obstacles {
                XCTAssertFalse(regions.form.intersects(obstruction))
                XCTAssertFalse(regions.aside?.intersects(obstruction) ?? false)
            }
            XCTAssertGreaterThanOrEqual(regions.form.width, Measure.paneMinimum)
        }
        XCTAssertNil(AdaptiveRegions(size: short, reserved: [], largeText: false).aside)
        XCTAssertNotNil(AdaptiveRegions(size: inner, reserved: [], largeText: false).aside)
        XCTAssertNil(AdaptiveRegions(size: inner, reserved: [], largeText: true).aside)
    }

    func testMoreListsOnlyPermittedDestinationsOutsideTheTabBar() {
        XCTAssertEqual(BottomTabCatalog.moreItems(role: "Owner").map(\.id), ["nav_products", "nav_subscription"])
        XCTAssertEqual(BottomTabCatalog.moreItems(role: "Manager").map(\.id), ["nav_products"])
        XCTAssertTrue(BottomTabCatalog.moreItems(role: "Staff").isEmpty)
        XCTAssertTrue(BottomTabCatalog.moreItems(role: nil).isEmpty)
    }

    private func signInWithTwoShops(_ device: TestDevice) async throws -> (other: UUID, shops: String) {
        let other = UUID()
        let shops = """
            [{"shopId":"\(device.shop)","shopName":"Market","role":"Owner"},
             {"shopId":"\(other)","shopName":"Branch","role":"Owner"}]
            """
        let login = String(decoding: device.login().data, as: UTF8.self)
            .replacingOccurrences(of: device.memberships, with: shops)
        await device.api.add(.reply(device.reply(login)))
        _ = try await device.session.passwordLogin(identifier: "owner@example.test", password: "fixture")
        return (other, shops)
    }

    func testShopPickerCanSwitchAfterOpeningTheActiveShopFails() async throws {
        let device = TestDevice()
        let (other, shops) = try await signInWithTwoShops(device)
        device.vault.failWrites(to: .draft(device.user))
        let screen = try await setup(device)
        defer { screen.close() }
        let model = screen.model
        XCTAssertEqual(model.destination, .uncertain)
        XCTAssertEqual(model.notice, "storage_unavailable")
        device.vault.failWrites(to: nil)
        model.chooseShop()
        XCTAssertTrue(model.showingShopPicker)
        try await switchToOtherShop(model, device: device, other: other, shops: shops)
    }

    func testThrottledShopPickerKeepsCurrentShopAndDoesNotSendASwitch() async throws {
        let device = TestDevice()
        _ = try await signInWithTwoShops(device)
        var rejection = device.reply("{}", status: 429)
        rejection.retryAfter = Date().addingTimeInterval(60)
        await device.api.add(.reply(rejection))
        let screen = try await setup(device)
        defer { screen.close() }
        let model = screen.model
        XCTAssertEqual(model.retryAt, rejection.retryAfter)
        model.chooseShop()
        XCTAssertTrue(model.showingShopPicker)
        model.select(try XCTUnwrap(model.account?.memberships.last))
        try await model.awaitReady()
        XCTAssertTrue(model.showingShopPicker)
        XCTAssertEqual(model.account?.activeShopID, device.shop)
        let writes = await device.api.writes(to: "shops/switch")
        XCTAssertEqual(writes, 0)
    }

    func testShopPickerCancelPreservesTrialAndOnlyAnotherShopCanSwitch() async throws {
        let device = TestDevice()
        let (other, shops) = try await signInWithTwoShops(device)
        await device.api.add(.reply(preview(device)))
        let screen = try await setup(device)
        defer { screen.close() }
        let model = screen.model
        let original = model.trial
        let account = try XCTUnwrap(model.account)
        model.consent = true
        model.chooseShop()
        XCTAssertTrue(model.showingShopPicker)
        model.select(try XCTUnwrap(account.shop))
        XCTAssertFalse(model.busy)
        model.showingShopPicker = false
        XCTAssertEqual(model.trial, original)
        XCTAssertTrue(model.consent)
        let before = await device.api.writes(to: "shops/switch")
        XCTAssertEqual(before, 0)
        model.chooseShop()
        try await switchToOtherShop(model, device: device, other: other, shops: shops)
    }

    private func switchToOtherShop(_ model: RetailModel, device: TestDevice, other: UUID, shops: String) async throws {
        let switched = device.reply(
            """
            {"accessToken":"next","accessTokenExpiresAt":"2099-02-09T14:21:00Z","activeShopId":"\(other)","shops":\(shops)}
            """
        )
        let offer = String(decoding: preview(device).data, as: UTF8.self)
            .replacingOccurrences(of: device.shop.uuidString, with: other.uuidString)
        await device.api.add(.reply(switched), .reply(device.reply(offer)))
        model.select(try XCTUnwrap(model.account?.memberships.last))
        try await model.awaitReady()
        XCTAssertEqual(model.account?.activeShopID, other)
        XCTAssertFalse(model.showingShopPicker)
        XCTAssertFalse(model.consent)
        let after = await device.api.writes(to: "shops/switch")
        XCTAssertEqual(after, 1)
    }

    func testDashboardSelectionClosesTheDrawerAndTracksItsSection() {
        var navigation = DashboardNavigation()
        for section in DashboardNavigation.sections {
            for entry in section.entries {
                navigation.drawerOpen = true
                navigation.select(entry)
                XCTAssertEqual(navigation.selection, entry)
                XCTAssertEqual(navigation.expanded, section.id)
                XCTAssertFalse(navigation.drawerOpen)
            }
        }
        navigation.select("dashboard_title")
        XCTAssertNil(navigation.expanded)
        XCTAssertEqual(navigation.selection, "dashboard_title")
    }

    func testDashboardPinsNavigationOnlyWhenBothPanesFit() throws {
        let unfolded = CGSize(width: 669, height: 870)
        let regions = AdaptiveRegions(size: unfolded, reserved: [], largeText: false, dashboard: true)
        let sidebar = try XCTUnwrap(regions.aside)
        XCTAssertGreaterThanOrEqual(regions.form.width, Measure.paneMinimum)
        XCTAssertEqual(sidebar.maxX, regions.form.minX)
        for size in [short, outer] {
            XCTAssertNil(AdaptiveRegions(size: size, reserved: [], largeText: false, dashboard: true).aside)
        }
        XCTAssertNil(AdaptiveRegions(size: unfolded, reserved: [], largeText: true, dashboard: true).aside)
    }

    private func preview(_ device: TestDevice) -> Response {
        device.reply(
            """
            {"shopId":"\(device.shop)","eligible":true,"policy":{"policyId":"\(device.policyID)",
            "policyRevision":2,"termsVersion":"test-v1","memberCap":4,"accountTrialCap":1,"developmentFixture":true},
            "activeMembers":1,"prospectiveEnd":"2027-02-24T00:00:00Z"}
            """
        )
    }
}
