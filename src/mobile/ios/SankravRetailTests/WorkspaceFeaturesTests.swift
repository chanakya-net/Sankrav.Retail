import Foundation
import XCTest

@testable import SankravRetail

@MainActor
final class WorkspaceFeaturesTests: XCTestCase {
    private var validGstin: String { makeValidGstin("29AAACF7412K1Z") }

    func testMenuHasAllTwentyTwoItemsWithSymbolsAndRoleFiltering() {
        let ownerItems = DashboardNavigation.visibleSections(for: "Owner").flatMap(\.items)
        let managerItems = DashboardNavigation.visibleSections(for: "Manager").flatMap(\.items)
        let staffItems = DashboardNavigation.visibleSections(for: "Staff").flatMap(\.items)

        XCTAssertEqual(DashboardNavigation.sections.flatMap(\.items).count, 22)
        XCTAssertEqual(ownerItems.count, 22)
        XCTAssertTrue(ownerItems.allSatisfy { !$0.symbol.isEmpty })
        XCTAssertTrue(ownerItems.contains { $0.id == "nav_customers" })
        XCTAssertTrue(ownerItems.contains { $0.id == "nav_products" })
        XCTAssertTrue(ownerItems.contains { $0.id == "nav_audit_log" })

        XCTAssertFalse(managerItems.contains { $0.id == "nav_suppliers" })
        XCTAssertFalse(managerItems.contains { $0.id == "nav_bank_accounts" })
        XCTAssertFalse(managerItems.contains { $0.id == "nav_audit_log" })
        XCTAssertTrue(managerItems.contains { $0.id == "nav_customers" })

        XCTAssertEqual(staffItems.count, 7)
        XCTAssertTrue(staffItems.contains { $0.id == "nav_subscription" })
        XCTAssertTrue(staffItems.contains { $0.id == "nav_tills" })

        let ownerTabs = BottomTabCatalog.tabs(role: "Owner", attention: .warning)
        XCTAssertEqual(ownerTabs.map(\.id), ["dashboard_title", "nav_customers", "nav_suppliers", "nav_more"])
        XCTAssertEqual(ownerTabs[3].attention, .warning)

        let staffTabs = BottomTabCatalog.tabs(role: "Staff", attention: .none)
        XCTAssertEqual(staffTabs.map(\.id), ["dashboard_title", "nav_sales_history", "nav_subscription", "nav_more"])
    }

    func testSubscriptionSnapshotDecodesStatusAuthorityAndBillingAccount() async throws {
        let device = TestDevice()
        let owner = try await device.authenticated()
        let shopId = try XCTUnwrap(owner.activeShopID).uuidString.lowercased()
        let accountId = UUID().uuidString.lowercased()
        let statusJSON =
            """
            {
              "schemaVersion":1,
              "shopId":"\(shopId)",
              "evaluatedAt":"2026-12-14T10:00:00Z",
              "state":"Grace",
              "accountId":"\(accountId)",
              "observeOnly":false,
              "entitlementSynchronization":"Applied",
              "term":{
                "state":"Grace",
                "basis":"Paid",
                "evidenceState":"Complete",
                "startsAt":"2026-11-10T00:00:00Z",
                "paidThrough":"2026-12-10T00:00:00Z",
                "graceEndsAt":"2026-12-17T00:00:00Z",
                "purchasedCapacity":2,
                "memberAllowance":5,
                "commercial":{"pricePaise":799900,"currency":"INR"}
              },
              "synchronization":{"state":"Applied","delivery":"Acknowledged","lastSynchronizedAt":"2026-12-14T09:50:00Z"}
            }
            """
        let authorityJSON =
            """
            {"schemaVersion":1,"shopId":"\(shopId)","authorityVerifiedAt":"2026-12-14T10:00:00Z",
            "validUntil":"2026-12-15T18:29:00Z","enforced":true}
            """
        let accountsJSON =
            """
            {"accounts":[{"accountId":"\(accountId)","name":"Sankrav Retail Billing","role":"Owner"}]}
            """
        await device.api.add(
            .reply(device.reply(statusJSON)),
            .reply(device.reply(authorityJSON)),
            .reply(device.reply(accountsJSON))
        )

        let snapshot = try await device.session.loadSubscriptionSnapshot(for: owner)
        XCTAssertEqual(snapshot.status.state, "Grace")
        XCTAssertEqual(snapshot.billingAccountName, "Sankrav Retail Billing")
        XCTAssertEqual(snapshot.authority?.enforced, true)

        var state = SubscriptionViewState()
        state.status = snapshot.status
        XCTAssertTrue(state.needsAttention)
        XCTAssertFalse(state.isCritical)
        XCTAssertEqual(state.attention, .warning)
        XCTAssertEqual(
            SubscriptionFormat.formatPaisePrice(
                SubscriptionCommercialDTO(pricePaise: 799900, currency: "INR", planVersionId: nil)
            ),
            "₹7,999"
        )
    }

    func testCustomerValidationPayloadAndPaiseParsing() throws {
        XCTAssertTrue(GSTRegistration.valid(validGstin))
        XCTAssertFalse(GSTRegistration.valid("29AAACF7412K1Z0"))
        XCTAssertTrue(GSTRegistration.validPAN("AAACF7412K"))
        XCTAssertFalse(GSTRegistration.validPAN("BADPAN"))
        XCTAssertEqual(GSTRegistration.parseCreditLimitPaise("0"), 0)
        XCTAssertEqual(GSTRegistration.parseCreditLimitPaise("15000.5"), 1_500_050)
        XCTAssertEqual(GSTRegistration.parseCreditLimitPaise("15000.50"), 1_500_050)
        XCTAssertNil(GSTRegistration.parseCreditLimitPaise(""))
        XCTAssertNil(GSTRegistration.parseCreditLimitPaise("12,50"))
        XCTAssertNil(GSTRegistration.parseCreditLimitPaise("1.2.3"))
        XCTAssertNil(GSTRegistration.parseCreditLimitPaise("12abc"))
        XCTAssertNil(GSTRegistration.parseCreditLimitPaise("-10"))
        XCTAssertNil(GSTRegistration.parseCreditLimitPaise("10.123"))

        let missingLimit = CustomerDraft(
            step: .form,
            name: "Kaveri Provision",
            phoneNumber: "9876543210",
            creditPolicyMode: .enforced,
            creditLimit: "0"
        )
        XCTAssertEqual(
            PartyLogic.validateCustomer(missingLimit, isOwner: true, canManageCredit: true),
            "customer_credit_enforced_err"
        )

        let stateMismatch = CustomerDraft(
            step: .form,
            name: "Kaveri Provision",
            phoneNumber: "9876543210",
            gstin: validGstin,
            stateCode: "27"
        )
        XCTAssertEqual(
            PartyLogic.validateCustomer(stateMismatch, isOwner: true, canManageCredit: true),
            "customer_gst_state_mismatch"
        )

        let valid = CustomerDraft(
            step: .form,
            lookupId: UUID().uuidString,
            name: "Kaveri Provision",
            phoneNumber: "9876543210",
            address: "118 100 Feet Road",
            gstin: validGstin,
            registrationType: .regular,
            stateCode: "29",
            creditPolicyMode: .enforced,
            creditLimit: "25000",
            creditTermsDays: "15",
            alsoAddAsSupplier: true,
            supplierCity: "Bengaluru",
            supplierPin: "560038"
        )
        XCTAssertNil(PartyLogic.validateCustomer(valid, isOwner: true, canManageCredit: true))
        let payload = PartyLogic.buildCustomerPayload(valid, isOwner: true, canManageCredit: true)
        XCTAssertEqual(payload.creditPolicyMode, "Enforced")
        XCTAssertEqual(payload.creditLimit, Decimal(25000))
        XCTAssertEqual(payload.alsoAddAsSupplier, true)
    }

    func testSupplierValidationLookupAndNullableSystemSupplierDecoding() async throws {
        let overseas = SupplierDraft(
            step: .form,
            name: "Global Imports",
            address: "10 Harbor Rd",
            city: "Singapore",
            pin: "018956",
            registrationType: .overseas
        )
        XCTAssertNil(PartyLogic.validateSupplier(overseas))
        XCTAssertEqual(PartyLogic.buildSupplierPayload(overseas).stateCode, "96")

        let device = TestDevice()
        let owner = try await device.authenticated()
        let lookupJSON =
            """
            {
              "gstin":"\(validGstin)",
              "lookupId":"22222222-2222-2222-2222-222222222222",
              "tradeName":"Fresh Foods Wholesale",
              "legalName":"Fresh Foods Enterprises Pvt Ltd",
              "status":"Active",
              "taxpayerType":"Regular",
              "address":{"full":"Plot 14 APMC","city":"Bengaluru","pincode":"560022"}
            }
            """
        let suppliersJSON =
            """
            [
              {
                "supplierId":"33333333-3333-3333-3333-333333333333",
                "name":"System Supplier",
                "contactPersonName":null,
                "contactPersonPhone":null,
                "address":null,
                "city":null,
                "stateCode":null,
                "pin":null,
                "isSystem":true,
                "isActive":true,
                "isPreferred":false,
                "balanceDue":0,
                "registrationType":"Unregistered"
              }
            ]
            """
        await device.api.add(.reply(device.reply(lookupJSON)), .reply(device.reply(suppliersJSON)))

        let lookup = try await device.session.lookupPartyGST(gstin: validGstin, partyType: "supplier", for: owner)
        XCTAssertEqual(lookup.tradeName, "Fresh Foods Wholesale")

        let suppliers = try await device.session.loadSuppliers(for: owner)
        XCTAssertEqual(suppliers.count, 1)
        XCTAssertEqual(suppliers.first?.name, "System Supplier")
        XCTAssertNil(suppliers.first?.address)
    }

    func testGstClassificationAndTimelineHideUnderEnforcedSuspension() {
        let comp = PartyGstLookupDTO(
            gstin: validGstin,
            lookupId: "1",
            legalName: nil,
            tradeName: "Comp Co",
            status: "Active",
            taxpayerType: "Composition Scheme",
            address: nil,
            retryAfterSeconds: nil
        )
        let sez = PartyGstLookupDTO(
            gstin: validGstin,
            lookupId: "2",
            legalName: nil,
            tradeName: "SEZ Co",
            status: "Active",
            taxpayerType: "SEZ Unit",
            address: nil,
            retryAfterSeconds: nil
        )
        XCTAssertEqual(PartyLogic.applyLookup(comp, to: CustomerDraft()).registrationType, .composition)
        XCTAssertEqual(PartyLogic.applyLookup(sez, to: CustomerDraft()).registrationType, .sez)
        XCTAssertEqual(PartyLogic.applyLookup(comp, to: SupplierDraft()).registrationType, .composition)
        XCTAssertEqual(PartyLogic.applyLookup(sez, to: SupplierDraft()).registrationType, .sez)

        let activeTerm = SubscriptionTermDTO(
            termId: nil,
            state: "Active",
            evidenceState: "Complete",
            basis: "Paid",
            billingPeriod: nil,
            timeZone: nil,
            startsAt: nil,
            paidThrough: nil,
            graceEndsAt: nil,
            accessEndsAt: nil,
            nextDeadline: nil,
            nextPeriodEndsAt: nil,
            coverageMode: nil,
            purchasedCapacity: nil,
            memberAllowance: nil,
            commercial: nil
        )
        let enforced = ShopSubscriptionStatusDTO(
            schemaVersion: 1,
            shopId: nil,
            evaluatedAt: nil,
            state: "Active",
            term: activeTerm,
            accountId: nil,
            closedAt: nil,
            observeOnly: false,
            enforcedSuspensionMode: "Trading",
            suspension: SubscriptionSuspensionDTO(mode: "Trading", effectiveAt: nil, customerExplanation: "Hold"),
            entitlementSynchronization: "Applied",
            synchronization: nil
        )
        XCTAssertTrue(SubscriptionFormat.timelineSteps(enforced, isOwner: true).isEmpty)

        let recordedOnly = ShopSubscriptionStatusDTO(
            schemaVersion: 1,
            shopId: nil,
            evaluatedAt: nil,
            state: "Active",
            term: activeTerm,
            accountId: nil,
            closedAt: nil,
            observeOnly: true,
            enforcedSuspensionMode: nil,
            suspension: SubscriptionSuspensionDTO(mode: "Trading", effectiveAt: nil, customerExplanation: "Saved"),
            entitlementSynchronization: "Applied",
            synchronization: nil
        )
        XCTAssertFalse(SubscriptionFormat.timelineSteps(recordedOnly, isOwner: true).isEmpty)
    }

    func testBillingAccountsExpiryPropagatesInsteadOfBeingSwallowed() async throws {
        let device = TestDevice()
        let owner = try await device.authenticated()
        let shopId = try XCTUnwrap(owner.activeShopID).uuidString.lowercased()
        let accountId = UUID().uuidString.lowercased()
        let statusJSON =
            """
            {"schemaVersion":1,"shopId":"\(shopId)","evaluatedAt":"2026-12-14T10:00:00Z",
            "state":"Active","accountId":"\(accountId)","observeOnly":false,"entitlementSynchronization":"Applied"}
            """
        let authorityJSON =
            """
            {"schemaVersion":1,"shopId":"\(shopId)","authorityVerifiedAt":"2026-12-14T10:00:00Z",
            "validUntil":"2026-12-15T18:29:00Z","enforced":true}
            """
        await device.api.add(
            .reply(device.reply(statusJSON)),
            .reply(device.reply(authorityJSON)),
            .reply(device.reply(#"{"code":"Auth.Expired"}"#, status: 401)),
            .reply(device.reply(#"{"code":"Auth.InvalidRefresh"}"#, status: 401))
        )
        do {
            _ = try await device.session.loadSubscriptionSnapshot(for: owner)
            XCTFail("Expected MerchantFailure.expired")
        } catch let failure as MerchantFailure {
            XCTAssertEqual(failure, .expired)
        }
    }

    func testStaleCustomerLookupDoesNotOverwriteReopenedDraft() async throws {
        let device = TestDevice()
        let model = RetailModel(session: device.session)
        let previewJSON =
            """
            {"shopId":"\(device.shop)","eligible":false,"reason":"CoverageExists","prospectiveEnd":"2027-02-24T00:00:00Z"}
            """
        let dashboardJSON =
            """
            {"summary":{"totalSales":0,"saleCount":0,"averageOrderValue":0,"totalPurchases":0,"purchaseCount":0,
            "customerOutstanding":0,"supplierPayables":0,"lowStockCount":0,"nearExpiryCount":0,"expiredCount":0},
            "salesTrend":[],"topProducts":[],"alerts":[],"latestSales":[]}
            """
        let paidStatus = String(decoding: device.subscription.data, as: UTF8.self)
            .replacingOccurrences(of: "\"Trial\"", with: "\"Paid\"")
        await device.api.add(
            .reply(device.login()),
            .reply(device.reply(previewJSON)),
            .reply(device.reply(paidStatus)),
            .reply(device.reply(dashboardJSON)),
            .reply(device.reply(paidStatus)),
            .reply(device.reply(#"{"schemaVersion":1,"shopId":"\#(device.shop)","enforced":false}"#))
        )
        model.identity.identifier = "owner@example.test"
        model.identity.password = "sample"
        model.login()
        for _ in 0..<40 where model.dashboardShop == nil {
            await Task.yield()
            try await Task.sleep(nanoseconds: 10_000_000)
        }
        XCTAssertNotNil(model.dashboardShop)

        let lookupJSON =
            """
            {"gstin":"\(validGstin)","lookupId":"22222222-2222-2222-2222-222222222222","tradeName":"Stale Corp"}
            """
        await device.api.add(.delayed(device.reply(lookupJSON)))
        model.openAddCustomer()
        model.parties.customerDraft.lookupGstin = validGstin
        model.lookupCustomerGST()
        await device.api.awaitPending()
        model.closeAddCustomer()
        model.openAddCustomer()
        await device.api.complete()
        for _ in 0..<10 { await Task.yield() }
        XCTAssertEqual(model.parties.customerDraft.name, "")
        XCTAssertFalse(model.parties.submitting)
    }

    private func makeValidGstin(_ prefix14: String) -> String {
        let alphabet = Array("0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ")
        var sum = 0
        for (index, ch) in prefix14.enumerated() {
            let value = alphabet.firstIndex(of: ch) ?? 0
            let product = value * (index.isMultiple(of: 2) ? 1 : 2)
            sum += product / alphabet.count + product % alphabet.count
        }
        let check = alphabet[(alphabet.count - sum % alphabet.count) % alphabet.count]
        return prefix14 + String(check)
    }
}
