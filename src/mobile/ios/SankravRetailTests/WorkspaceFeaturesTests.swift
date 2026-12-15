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
        XCTAssertEqual(staffTabs.map(\.id), ["dashboard_title", "nav_subscription", "nav_more"])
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
        let cursor = UUID()
        let pageOneJSON =
            """
            {"accounts":[{"accountId":"\(cursor)","name":"Other Billing","role":"Owner"}],"nextCursor":"\(cursor)"}
            """
        let pageTwoJSON =
            """
            {"accounts":[{"accountId":"\(accountId)","name":"Sankrav Retail Billing","role":"Owner"}]}
            """
        await device.api.add(
            .reply(device.reply(statusJSON)),
            .reply(device.reply(authorityJSON)),
            .reply(device.reply(pageOneJSON)),
            .reply(device.reply(pageTwoJSON))
        )

        let snapshot = try await device.session.loadSubscriptionSnapshot(for: owner)
        XCTAssertEqual(snapshot.status.state, "Grace")
        XCTAssertEqual(snapshot.billingAccountName, "Sankrav Retail Billing")
        XCTAssertEqual(snapshot.authority?.enforced, true)
        let lastRequest = await device.api.requests.last
        XCTAssertEqual(lastRequest?.route, "billing/accounts")
        XCTAssertEqual(lastRequest?.after, cursor)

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

    func testNoCreditIgnoresHiddenDraftValues() {
        var draft = CustomerDraft(name: "Rao", phoneNumber: "9876543210", creditLimit: "1.234", creditTermsDays: "999")
        XCTAssertNil(PartyLogic.validateCustomer(draft, isOwner: true, canManageCredit: true))
        draft.creditLimit = "8500"
        draft.creditTermsDays = "30"
        let payload = PartyLogic.buildCustomerPayload(draft, isOwner: true, canManageCredit: true)
        XCTAssertEqual(payload.creditLimit, .zero)
        XCTAssertNil(payload.creditTermsDays)
        draft.creditPolicyMode = .enforced
        let restored = PartyLogic.buildCustomerPayload(draft, isOwner: true, canManageCredit: true)
        XCTAssertEqual(restored.creditLimit, 8500)
        XCTAssertEqual(restored.creditTermsDays, 30)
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
            {"pageNumber":1,"pageSize":20,"totalCount":1,"items":[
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
            ]}
            """
        await device.api.add(.reply(device.reply(lookupJSON)), .reply(device.reply(suppliersJSON)))

        let lookup = try await device.session.lookupPartyGST(gstin: validGstin, partyType: "supplier", for: owner)
        XCTAssertEqual(lookup.tradeName, "Fresh Foods Wholesale")

        let suppliers = try await device.session.loadSuppliers(for: owner).items
        XCTAssertEqual(suppliers.count, 1)
        XCTAssertEqual(suppliers.first?.name, "System Supplier")
        XCTAssertNil(suppliers.first?.address)
    }

    func testGstClassificationAndTimelineHideUnderEnforcedSuspension() throws {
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
        let enforced = makeStatus(
            state: "Active",
            term: activeTerm,
            enforced: "Trading",
            suspension: SubscriptionSuspensionDTO(mode: "Trading", effectiveAt: nil, customerExplanation: "Hold")
        )
        XCTAssertTrue(SubscriptionFormat.timelineSteps(enforced, isOwner: true).isEmpty)

        let recordedOnly = makeStatus(
            state: "Active",
            term: activeTerm,
            observeOnly: true,
            suspension: SubscriptionSuspensionDTO(mode: "Trading", effectiveAt: nil, customerExplanation: "Saved")
        )
        XCTAssertFalse(SubscriptionFormat.timelineSteps(recordedOnly, isOwner: true).isEmpty)
    }

    func testPaidSubscriptionCountdownExcludesGracePeriod() throws {
        let now = try XCTUnwrap(SubscriptionFormat.parseISO("2026-12-09T12:00:00Z"))
        let paidWithGraceTerm = SubscriptionTermDTO(
            termId: nil,
            state: "Active",
            evidenceState: "Complete",
            basis: "Paid",
            billingPeriod: nil,
            timeZone: nil,
            startsAt: "2026-11-10T12:00:00Z",
            paidThrough: "2026-12-10T12:00:00Z",
            graceEndsAt: "2026-12-17T12:00:00Z",
            accessEndsAt: "2026-12-17T12:00:00Z",
            nextDeadline: nil,
            nextPeriodEndsAt: nil,
            coverageMode: nil,
            purchasedCapacity: nil,
            memberAllowance: nil,
            commercial: nil
        )
        let paidWithGrace = makeStatus(state: "Active", term: paidWithGraceTerm)
        XCTAssertEqual(SubscriptionFormat.daysRemaining(paidWithGrace, now: now), 1)
        XCTAssertGreaterThan(SubscriptionFormat.termProgress(paidWithGraceTerm, now: now) ?? 0, 0.9)
        let graceStatus = makeStatus(state: "Grace", term: paidWithGraceTerm)
        XCTAssertEqual(SubscriptionFormat.summaryEndISO(graceStatus), "2026-12-17T12:00:00Z")
        XCTAssertEqual(SubscriptionFormat.paidEndISO(graceStatus.term), "2026-12-10T12:00:00Z")
    }

    private func makeStatus(
        state: String,
        term: SubscriptionTermDTO,
        observeOnly: Bool = false,
        enforced: String? = nil,
        suspension: SubscriptionSuspensionDTO? = nil
    ) -> ShopSubscriptionStatusDTO {
        ShopSubscriptionStatusDTO(
            schemaVersion: 1,
            shopId: nil,
            evaluatedAt: nil,
            state: state,
            term: term,
            accountId: nil,
            closedAt: nil,
            observeOnly: observeOnly,
            enforcedSuspensionMode: enforced,
            suspension: suspension,
            entitlementSynchronization: "Applied",
            synchronization: nil
        )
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

    private func makePaidDashboardModel(_ device: TestDevice) async throws -> RetailModel {
        let model = RetailModel(session: device.session)
        let previewJSON =
            """
            {"shopId":"\(device.shop)","eligible":false,"reason":"CoverageExists","prospectiveEnd":"2027-02-24T00:00:00Z"}
            """
        await device.api.add(.reply(device.login()), .reply(device.reply(previewJSON)))
        try await device.stubWorkspace(paid: true)
        model.identity.identifier = "owner@example.test"
        model.identity.password = "sample"
        model.login()
        try await model.awaitReady()
        XCTAssertNotNil(model.dashboardShop)
        await model.workspaceTasks.subscription?.value
        await model.dashboardTask?.value
        XCTAssertEqual(model.dashboard.overview?.salesCount, 148)
        XCTAssertEqual(model.subscription.authority?.enforced, true)
        return model
    }

    func testStaleCustomerLookupAndEditedGstinPreserveActiveDraft() async throws {
        let device = TestDevice()
        let model = try await makePaidDashboardModel(device)
        let lookupJSON =
            """
            {"gstin":"\(validGstin)","lookupId":"22222222-2222-2222-2222-222222222222","tradeName":"Stale Corp"}
            """
        await device.api.add(.delayed(device.reply(lookupJSON)))
        model.openAddCustomer()
        model.parties.customerDraft.lookupGstin = validGstin
        model.lookupCustomerGST()
        let firstLookup = model.workspaceTasks.partyLookup
        try await device.api.awaitPending()
        model.closeAddCustomer()
        model.openAddCustomer()
        await device.api.complete()
        await firstLookup?.value
        XCTAssertEqual(model.parties.customerDraft.name, "")
        XCTAssertFalse(model.parties.submitting)

        let otherGstin = makeValidGstin("27AAACF7412K1Z")
        await device.api.add(.delayed(device.reply(lookupJSON)))
        model.parties.customerDraft.lookupGstin = validGstin
        model.lookupCustomerGST()
        let secondLookup = model.workspaceTasks.partyLookup
        try await device.api.awaitPending()
        model.parties.customerDraft.lookupGstin = otherGstin
        await device.api.complete()
        await secondLookup?.value
        XCTAssertEqual(model.parties.customerDraft.name, "")
        XCTAssertEqual(model.parties.customerDraft.lookupGstin, otherGstin)
    }

    func testPreviousCustomerSaveDoesNotClearNewDraft() async throws {
        let device = TestDevice()
        let model = try await makePaidDashboardModel(device)
        let existingJSON =
            #"[{"customerId":"existing-1","name":"Existing","phoneNumber":"9000000001","isActive":true,"creditLimit":0}]"#
        let page = #"{"pageNumber":1,"pageSize":20,"totalCount":1,"items":\#(existingJSON)}"#
        let savedJSON =
            #"{"customerId":"cust-1","name":"First Customer","phoneNumber":"9876543210","isActive":true,"creditLimit":0}"#
        await device.api.add(
            .delayed(device.reply(page)),
            .reply(device.reply(savedJSON)),
            .reply(device.reply(page))
        )
        model.refreshCustomers()
        let initialRefresh = model.workspaceTasks.customers
        try await device.api.awaitPending()
        model.openAddCustomer()
        model.parties.customerDraft = CustomerDraft(step: .form, name: "First Customer", phoneNumber: "9876543210")
        model.submitCustomer()
        await model.workspaceTasks.partyWrites.values.first?.value
        await model.workspaceTasks.customers?.value
        await device.api.complete()
        await initialRefresh?.value
        XCTAssertEqual(Set(model.parties.customers.map(\.id)), ["existing-1", "cust-1"])
        XCTAssertTrue(model.parties.customersLoaded)

        let secondJSON =
            #"{"customerId":"cust-2","name":"Second Customer","phoneNumber":"9876543211","isActive":true,"creditLimit":0}"#
        await device.api.add(.delayed(device.reply(secondJSON)))
        model.openAddCustomer()
        model.parties.customerDraft = CustomerDraft(step: .form, name: "Second Customer", phoneNumber: "9876543211")
        model.submitCustomer()
        let secondWrite = model.workspaceTasks.partyWrites.values.first
        try await device.api.awaitPending()
        model.closeAddCustomer()
        model.openAddCustomer()
        model.submitCustomer()
        XCTAssertTrue(model.parties.writing)
        XCTAssertEqual(model.parties.customerDraft.name, "Second Customer")
        await device.api.complete()
        await secondWrite?.value
        let writes = await device.api.writes(to: "customers")
        XCTAssertEqual(writes, 2)
        model.openAddCustomer()
        model.parties.customerDraft.name = "Third Draft"
        XCTAssertTrue(model.parties.addingCustomer)
        XCTAssertEqual(model.parties.customerDraft.name, "Third Draft")
        XCTAssertEqual(Set(model.parties.customers.map(\.id)), ["existing-1", "cust-1", "cust-2"])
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
