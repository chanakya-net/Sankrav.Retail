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
        XCTAssertEqual(GSTRegistration.parseCreditLimitPaise("15000.50"), 1_500_050)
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
