import Foundation
import XCTest

@testable import SankravRetail

private struct Contract: Decodable {
    struct Recovery: Decodable {
        let event: String
        let action: String
        let automaticWrites: Int
    }

    struct UnitCase: Decodable {
        let decimal: String
        let scale: Int
        let expected: Int64?
    }

    struct Rejection: Codable {
        let status: Int
        let code: String
        let title: String
    }

    let contract: String
    let version: Int
    let login: SignedInResponse
    let error: Rejection
    let recovery: [Recovery]
    let units: [UnitCase]
}

@MainActor
final class ContractTests: XCTestCase {
    private func setup() throws -> Contract {
        let resource = Bundle(for: Self.self)
            .url(forResource: "mobile-onboarding-v1", withExtension: "json", subdirectory: "contracts")
        let fixture = try MerchantJSON.decoder().decode(Contract.self, from: Data(contentsOf: XCTUnwrap(resource)))
        XCTAssertEqual(fixture.contract, "mobile-onboarding")
        XCTAssertEqual(fixture.version, 1)
        return fixture
    }

    func testSuccessAndSafeErrorIgnoreFutureFieldsAndDoNotShowWireText() throws {
        let example = try setup()
        let owner = try example.login.validated(at: Date(timeIntervalSince1970: 1_800_000_000))
        XCTAssertEqual(owner.shop?.role, "Owner")
        XCTAssertEqual(owner.activeShopID, example.login.activeShopId)
        let response = Response(status: example.error.status, data: try JSONEncoder().encode(example.error))
        XCTAssertThrowsError(try response.validated()) { error in
            let failure = error as? MerchantFailure
            XCTAssertEqual(failure?.message, "invalid_credentials")
            XCTAssertNotEqual(failure?.message, example.error.title)
        }
    }

    func testExactUnitsRejectRoundingAndOverflowAndRoundTripAtContractScale() throws {
        let fixture = try setup()
        XCTAssertEqual(fixture.units.count, 6)
        for example in fixture.units {
            let actual = InvoiceUnits(example.decimal, scale: example.scale)
            XCTAssertEqual(actual?.value, example.expected)
            if let actual { XCTAssertEqual(InvoiceUnits(actual.decimal, scale: actual.scale), actual) }
        }
        XCTAssertEqual(InvoiceUnits("-92233720368547758.08", scale: 2)?.value, Int64.min)
        XCTAssertNil(InvoiceUnits("1e3", scale: 2))
        XCTAssertNil(InvoiceUnits("12,000.00", scale: 2))
        XCTAssertNil(InvoiceUnits("1.0501", scale: 3))
    }

    func testRecoveryCasesRunActualClientWithNoAutomaticMutationReplay() async throws {
        let fixture = try setup()
        let events: Set<String> = [
            "refreshInterrupted", "shopResponseLost", "Shop.SelectExistingShop", "Shop.GstLookupExpired",
            "trialResponseLost", "PolicyChanged", "Pending", "Applied", "NeedsReview", "UnknownStatus",
        ]
        XCTAssertEqual(Set(fixture.recovery.map(\.event)), events)
        XCTAssertEqual(fixture.recovery.count, events.count)
        for example in fixture.recovery {
            let device = TestDevice()
            let action: String
            switch example.event {
            case "refreshInterrupted":
                try device.vault.save(StoredSession.pending, for: .session)
                do {
                    _ = try await device.session.restore()
                    return XCTFail("Pending marker was not honored")
                } catch MerchantFailure.expired {
                    action = "signIn"
                }
            case "shopResponseLost", "Shop.SelectExistingShop", "Shop.GstLookupExpired":
                action = try await lostShop(device, event: example.event)
            default:
                action = try await recoverTrial(device, event: example.event)
            }
            XCTAssertEqual(action, example.action, example.event)
            let requests = await device.api.requests
            let automaticWrites = requests.filter {
                $0.body != nil && $0.route != "identity/app/complete" && $0.route != "shops"
            }
            XCTAssertEqual(automaticWrites.count, example.automaticWrites, example.event)
        }
    }

    private func lostShop(_ device: TestDevice, event: String) async throws -> String {
        let owner = try await device.authenticated(ownsShop: false)
        let refusal = device.reply(#"{"code":"\#(event)"}"#, status: 409)
        await device.api.add(event == "shopResponseLost" ? .dropped : .reply(refusal), .reply(device.reply("[]")))
        let result = try await device.session.createFirstShop(device.draft.payload(), for: owner)
        if event == "Shop.GstLookupExpired" { XCTAssertEqual(result, .expired(try device.draft.payload())) }
        let requests = await device.api.requests
        XCTAssertEqual(requests.map(\.route), ["identity/app/complete", "shops", "shops/me"])
        return requests.last?.route == "shops/me" ? "reloadMemberships" : "failed"
    }

    private func recoverTrial(_ device: TestDevice, event: String) async throws -> String {
        let owner = try await device.authenticated()
        let saved = try Acceptance(policy: XCTUnwrap(device.preview.policy))
        try device.vault.save(TrialRecord(acceptance: saved), for: device.trialKey)
        let status = event == "PolicyChanged" ? "NeedsReview" : event
        let result = device.receipt(status, key: saved.operationKey, reason: event == "PolicyChanged" ? event : nil)
        await device.api.add(event == "trialResponseLost" ? .dropped : .reply(result), .reply(device.subscription))
        let state = try await device.session.trial(for: owner)
        let requests = await device.api.requests
        XCTAssertEqual(
            requests[1].route,
            device.trialPath + "/operations/" + saved.operationKey.uuidString.lowercased()
        )
        let record = try device.vault.load(TrialRecord.self, from: device.trialKey)?.acceptance
        switch state {
        case .active:
            XCTAssertTrue(requests.last?.route.hasSuffix("/status") == true)
            XCTAssertNil(record)
            return "checkEntitlement"
        case .pending:
            XCTAssertEqual(record, saved)
            return "checkStatus"
        case .review(let reason):
            XCTAssertNil(record)
            return reason == "PolicyChanged" ? "newConsent" : "review"
        case .uncertain:
            XCTAssertEqual(record, saved)
            return event == "trialResponseLost" ? "recoverExistingConsent" : "deny"
        default:
            return "failed"
        }
    }

    func testTrialAcceptanceUsesExistingContractAndIdentifiers() throws {
        struct Fixture: Decodable {
            let acceptance: Acceptance
            let startsAt: Date
            let endsAt: Date
            let durationDays: Int
            let automaticCharge: Bool
        }
        let resource = Bundle(for: Self.self)
            .url(forResource: "shop-trial-v1", withExtension: "json", subdirectory: "contracts/licensing")
        let fixture = try MerchantJSON.decoder().decode(Fixture.self, from: Data(contentsOf: XCTUnwrap(resource)))
        let encoded = try JSONEncoder().encode(fixture.acceptance)
        XCTAssertEqual(try JSONDecoder().decode(Acceptance.self, from: encoded), fixture.acceptance)
        XCTAssertTrue(fixture.acceptance.termsAccepted)
        XCTAssertFalse(fixture.automaticCharge)
        XCTAssertEqual(fixture.endsAt.timeIntervalSince(fixture.startsAt), TimeInterval(fixture.durationDays * 86_400))
    }
}

private struct InvoiceFixture: Decodable {
    struct Example: Decodable {
        struct Input: Decodable {
            let lines: [Line]
        }

        let name: String
        let input: Input?
        let lines: [Line]?
    }

    struct Line: Decodable {
        let unitPrice: Decimal?
        let salesPrice: Decimal?
        let quantity: Decimal
        let taxRatePercent: Decimal
    }

    let cases: [Example]
}

private struct QuantityFixture: Decodable {
    struct Unit: Decodable {
        let code: String
        let scale: Int
    }

    let maxScale: Int
    let units: [Unit]
}

private struct PermitFixture: Decodable {
    struct Signed: Decodable {
        struct Fields: Decodable {
            let userId: UUID
            let sessionId: UUID
            let shopId: UUID
            let grantId: UUID
            let leaseId: UUID
            let permitId: UUID?
            let snapshotId: UUID?
        }

        let type: String
        let fields: Fields
        let canonical: String
        let token: String
    }

    let grant: Signed
    let permit: Signed
}

private struct DeliveryFixture: Decodable {
    struct Record: Decodable {
        struct Evidence: Decodable {
            let grantId: UUID
            let permitId: UUID
            let leaseId: UUID
            let snapshotId: UUID
            let signedPermit: String
        }

        let licencePermit: Evidence
    }

    let issuedRecord: Record
}

extension ContractTests {
    func testEveryInvoiceInputRoundTripsWithoutBinaryFloatingPoint() throws {
        let fixtures = [
            ("offline-invoice-arithmetic-v1", 16),
            ("offline-invoice-arithmetic-v1-corpus", 80),
            ("offline-invoice-document-v3", 27),
        ]
        var total = 0
        for (name, count) in fixtures {
            let invoice: InvoiceFixture = try fixture(name)
            XCTAssertEqual(invoice.cases.count, count)
            XCTAssertEqual(Set(invoice.cases.map(\.name)).count, count)
            for example in invoice.cases {
                let lines = try XCTUnwrap(example.input?.lines ?? example.lines)
                XCTAssertFalse(lines.isEmpty)
                for line in lines {
                    let price = try XCTUnwrap(line.salesPrice ?? line.unitPrice)
                    try assertUnits(price, scale: 2)
                    try assertUnits(line.quantity, scale: 3)
                    try assertUnits(line.taxRatePercent, scale: 2)
                    total += 1
                }
            }
        }
        XCTAssertEqual(total, 331)
    }

    func testEveryQuantityScaleEnforcesWholeOrFractionalUnits() throws {
        let quantities: QuantityFixture = try fixture("quantity-units-v1")
        XCTAssertEqual(quantities.maxScale, 3)
        XCTAssertEqual(quantities.units.count, 14)
        XCTAssertEqual(Set(quantities.units.map(\.code)).count, quantities.units.count)
        for unit in quantities.units {
            XCTAssertTrue((0...quantities.maxScale).contains(unit.scale))
            XCTAssertEqual(InvoiceUnits("1.333", scale: unit.scale)?.value, unit.scale == 0 ? nil : 1_333)
        }
        XCTAssertNil(InvoiceUnits("123.4567", scale: quantities.maxScale))
        XCTAssertNil(InvoiceUnits("1E30000", scale: 2))
        XCTAssertNil(InvoiceUnits("1.1", scale: Int.max))
        XCTAssertEqual(InvoiceUnits("92233720368547758.07", scale: 2)?.value, Int64.max)
        XCTAssertEqual(InvoiceUnits("-92233720368547758.08", scale: 2)?.value, Int64.min)
    }

    func testGrantAndPermitIdentityAndSignedBytesSurviveDelivery() throws {
        let example: PermitFixture = try fixture("offline-permit-v1", directory: "contracts/licensing")
        let delivery: DeliveryFixture = try fixture("offline-permit-delivery-v1", directory: "contracts/licensing")
        let grant = example.grant.fields
        let permit = example.permit.fields
        let issued = delivery.issuedRecord.licencePermit
        XCTAssertEqual(example.grant.type, "sankrav-retail-offline-grant+v1")
        XCTAssertEqual(example.permit.type, "sankrav-retail-offline-permit+v1")
        XCTAssertEqual(grant.grantId, permit.grantId)
        XCTAssertEqual(grant.sessionId, permit.sessionId)
        XCTAssertEqual(grant.shopId, permit.shopId)
        XCTAssertEqual(grant.userId, permit.userId)
        XCTAssertEqual(grant.leaseId, permit.leaseId)
        XCTAssertEqual(issued.grantId, grant.grantId)
        XCTAssertEqual(issued.permitId, permit.permitId)
        XCTAssertEqual(issued.leaseId, permit.leaseId)
        XCTAssertEqual(issued.snapshotId, permit.snapshotId)
        XCTAssertTrue(example.permit.token.utf8.elementsEqual(issued.signedPermit.utf8))
        for vector in [example.grant, example.permit] {
            let parts = vector.token.split(separator: ".")
            XCTAssertEqual(parts.count, 3)
            let payload = try XCTUnwrap(parts.dropFirst().first)
            let encoded = Data(vector.canonical.utf8).base64EncodedString()
                .replacingOccurrences(of: "/", with: "_")
                .replacingOccurrences(of: "+", with: "-")
                .replacingOccurrences(of: "=", with: "")
            XCTAssertTrue(payload.utf8.elementsEqual(encoded.utf8))
        }
    }

    private func fixture<T: Decodable>(_ name: String, directory: String = "contracts") throws -> T {
        let location = Bundle(for: Self.self).url(forResource: name, withExtension: "json", subdirectory: directory)
        return try JSONDecoder().decode(T.self, from: Data(contentsOf: XCTUnwrap(location)))
    }

    private func assertUnits(_ amount: Decimal, scale: Int) throws {
        var source = amount
        let locale = Locale(identifier: "en_US_POSIX")
        let parsed = try XCTUnwrap(InvoiceUnits(NSDecimalString(&source, locale), scale: scale))
        XCTAssertEqual(Decimal(string: parsed.decimal, locale: locale), amount)
    }
}
