import Foundation
import XCTest

@testable import SankravRetail

@MainActor
final class ProductTests: XCTestCase {
    private func setup() -> TestDevice { TestDevice() }

    private let draft = ProductDraft(name: " Rice ", barcode: " 001 ", unit: "kg", hsn: "1006", rate: "2.50")
    private let item = """
        {"id":"a","name":"Rice","barcode":"001","uom":"kg","isActive":false,
        "currentStock":0.125,"unitPrice":109.05,"stockStatus":"inactive"}
        """

    func testAllProductsIncludesInactiveAndCanRequestNextPage() async throws {
        let device = setup()
        let owner = try await device.authenticated()
        await device.api.add(
            .reply(
                device.reply(
                    """
                    {"items":[\(item)],"totalCount":41,"pageNumber":2,"pageSize":20}
                    """
                )
            )
        )
        let page = try await device.session.loadProducts(
            for: owner,
            query: DirectoryQuery(page: 2, search: " Rice "),
            filter: .all
        )
        let requests = await device.api.requests
        XCTAssertEqual(requests.last?.route, "items")
        XCTAssertEqual(requests.last?.query.last?.value, "all")
        XCTAssertTrue(page.hasNext)
        XCTAssertEqual(page.items.first?.isActive, false)
        XCTAssertEqual(page.items.first?.currentStock, Decimal(string: "0.125"))
    }

    func testProductSubmissionClearsStoredDraft() async throws {
        let device = setup()
        let owner = try await device.authenticated()
        await device.api.add(.reply(device.reply(item)))
        let saved = try await device.session.createProduct(draft, mode: .regular, for: owner)
        XCTAssertEqual(saved.barcode, "001")
        let state = try await device.session.restoreProducts(for: owner)
        XCTAssertNil(state.edit)
        let writes = await device.api.writes(to: "items")
        XCTAssertEqual(writes, 1)
    }

    func testLostReplyPreventsOverwritingAndAutomaticReplay() async throws {
        let device = setup()
        let owner = try await device.authenticated()
        await device.api.add(.dropped)
        do {
            _ = try await device.session.createProduct(draft, mode: .regular, for: owner)
            XCTFail("Expected lost reply")
        } catch MerchantFailure.offline {}
        let state = try await device.session.restoreProducts(for: owner)
        XCTAssertTrue(state.pending)
        XCTAssertEqual(state.query.search, "001")
        do {
            try await device.session.storeProduct(nil, for: owner)
            XCTFail("Pending save must remain protected")
        } catch MerchantFailure.storage {}
        let writes = await device.api.writes(to: "items")
        XCTAssertEqual(writes, 1)
    }

    func testPrecisionAndTaxModeAreAppliedToRequest() throws {
        let body = try draft.request(.regular)
        XCTAssertEqual(body.quantityScale, 3)
        XCTAssertEqual(body.defaultTaxRatePercent, Decimal(string: "2.50"))
        XCTAssertNil(try draft.request(.noGST).hsnCode)
        var changed = draft
        changed.hsn = ""
        XCTAssertEqual(changed.validation(.regular), "product_hsn_required")
        changed.supply = .nonGST
        XCTAssertEqual(try changed.request(.regular).defaultTaxRatePercent, 0)
    }

    func testScannerPreservesLeadingZerosAndRejectsUnsafeOrOversizedCodes() {
        XCTAssertEqual(BarcodeResult(payload: " 0012345678905 "), .code("0012345678905"))
        XCTAssertEqual(BarcodeResult(payload: "00\n11"), .invalid)
        XCTAssertEqual(BarcodeResult(payload: String(repeating: "x", count: 129)), .invalid)
        XCTAssertEqual(BarcodeResult(payload: "   "), .invalid)
        XCTAssertEqual(BarcodeResult(payload: nil), .invalid)
    }

    private func openEditor(_ device: TestDevice) async throws -> HostedScreen {
        _ = try await device.authenticated()
        await device.api.add(
            .reply(
                device.reply(
                    """
                    {"shopId":"\(device.shop)","eligible":false,"reason":"CoverageExists","prospectiveEnd":"2027-02-24T00:00:00Z"}
                    """
                )
            )
        )
        try await device.stubWorkspace()
        let model = RetailModel(session: device.session)
        let screen = HostedScreen(model)
        model.start()
        try await screen.awaitReady()
        await device.api.stubRead(
            "shops/\(device.shop.uuidString.lowercased())",
            [
                device.reply(#"{"shopId":"\#(device.shop)","salesGstMode":"Regular"}"#)
            ]
        )
        model.addProduct()
        await model.productTask?.value
        return screen
    }

    func testScannedCodeUpdatesTheDraftWithoutSubmitting() async throws {
        let device = setup()
        let screen = try await openEditor(device)
        defer { screen.close() }
        let model = screen.model
        var blank = draft
        blank.barcode = ""
        model.updateProduct(blank)
        model.scanProductBarcode("0012345678905")
        await model.productDraftTask?.value
        let owner = try XCTUnwrap(model.account)
        let restored = try await device.session.restoreProducts(for: owner)
        XCTAssertEqual(restored.edit?.draft.name, draft.name)
        XCTAssertEqual(restored.edit?.draft.barcode, "0012345678905")
        let writes = await device.api.writes(to: "items")
        XCTAssertEqual(writes, 0)
    }

    func testGeneratedCodeNeedsConsentOnlyWhenReplacingAnExistingValue() async throws {
        let device = setup()
        let screen = try await openEditor(device)
        defer { screen.close() }
        let model = screen.model
        let owner = try XCTUnwrap(model.account)
        var blank = draft
        blank.barcode = ""
        model.updateProduct(blank)
        for code in ["IB-000001", "IB-000002", "IB-000003"] {
            await device.api.add(.reply(device.reply(#"{"barcode":"\#(code)"}"#)))
        }
        model.generateProductBarcode()
        model.generateProductBarcode()
        await model.productTask?.value
        XCTAssertEqual(model.products.edit?.draft.barcode, "IB-000001")
        XCTAssertNil(model.products.replacementBarcode)
        model.generateProductBarcode()
        await model.productTask?.value
        XCTAssertEqual(model.products.replacementBarcode, "IB-000002")
        let prior = try await device.session.restoreProducts(for: owner)
        XCTAssertEqual(prior.edit?.draft.barcode, "IB-000001")
        model.saveProduct()
        model.resolveBarcode(replace: false)
        XCTAssertEqual(model.products.edit?.draft.barcode, "IB-000001")
        model.generateProductBarcode()
        await model.productTask?.value
        model.resolveBarcode(replace: true)
        await model.productDraftTask?.value
        let restored = try await device.session.restoreProducts(for: owner)
        XCTAssertEqual(restored.edit?.draft.barcode, "IB-000003")
        XCTAssertEqual(restored.edit?.draft.name, draft.name)
        let writes = await device.api.writes(to: "items")
        let generated = await device.api.writes(to: "items/barcodes/generate")
        XCTAssertEqual(writes, 0)
        XCTAssertEqual(generated, 3)
    }
}
