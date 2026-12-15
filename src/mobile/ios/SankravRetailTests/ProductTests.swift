import Foundation
import Vision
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
        try await model.awaitReady()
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

    func testAllUnitAliasesMatchTheSharedContract() throws {
        struct Contract: Decodable {
            struct Unit: Decodable {
                let code: String
                let scale: Int
                let aliases: [String]
            }
            let units: [Unit]
        }
        let url = Bundle(for: Self.self)
            .url(forResource: "quantity-units-v1", withExtension: "json", subdirectory: "contracts")
        let contract = try JSONDecoder().decode(Contract.self, from: Data(contentsOf: XCTUnwrap(url)))
        XCTAssertEqual(ProductUnits.codes, contract.units.map(\.code))
        var expected: [String: Int] = [:]
        for unit in contract.units {
            for alias in unit.aliases { expected[alias] = unit.scale }
        }
        XCTAssertEqual(ProductUnits.scales, expected)
    }

    func testClosingEditorCannotBypassRetryAfter() async throws {
        let device = setup()
        let screen = try await openEditor(device)
        let model = screen.model
        defer {
            model.productCooldown?.cancel()
            screen.close()
        }
        var rejection = device.reply("{}", status: 429)
        rejection.retryAfter = Date().addingTimeInterval(60)
        await device.api.add(.reply(rejection))
        model.generateProductBarcode()
        await model.productTask?.value
        XCTAssertTrue(model.products.cooling)
        model.closeProduct()
        await model.productTask?.value
        XCTAssertFalse(model.products.adding)
        XCTAssertTrue(model.products.cooling)
        await model.refreshProductPage()
        model.addProduct()
        XCTAssertFalse(model.products.adding)
        let reads = await device.api.requests.filter { $0.route == "items" }
        XCTAssertTrue(reads.isEmpty)
    }

    func testRefreshingKeepsRowsAndCoalescesRequests() async throws {
        let device = setup()
        let screen = try await openEditor(device)
        defer { screen.close() }
        let model = screen.model
        let response = device.reply(
            """
            {"pageNumber":2,"pageSize":20,"totalCount":21,"items":[\(item)]}
            """
        )
        let page = try response.decode(DirectoryPage<ProductDTO>.self)
        model.products = ProductsState(query: DirectoryQuery(page: 2, search: "Rice"), filter: .inactive, page: page)
        await device.api.add(.delayed(response))
        let first = Task { await model.refreshProductPage() }
        try await device.api.awaitPending()
        XCTAssertEqual(model.products.page?.items.first?.barcode, "001")
        // The main actor cannot release the reply until the second refresh suspends.
        let release = Task { @MainActor in await device.api.complete() }
        await model.refreshProductPage()
        await release.value
        await first.value
        let reads = await device.api.requests.filter { $0.route == "items" }
        XCTAssertEqual(reads.count, 1)
        XCTAssertEqual(model.products.page?.pageNumber, 2)
        XCTAssertNil(model.products.errorKey)
    }

    func testOnlyZeroPrefixedEAN13ScansUseTheUPCARepresentation() {
        let upc = "036000291452"
        let encoded = "0" + upc
        XCTAssertEqual(BarcodeResult(payload: encoded, symbology: .ean13), .code(upc))
        XCTAssertEqual(BarcodeResult(payload: upc, symbology: .ean13), .code(upc))
        XCTAssertEqual(BarcodeResult(payload: "8901030865923", symbology: .ean13), .code("8901030865923"))
        XCTAssertEqual(BarcodeResult(payload: encoded, symbology: .code128), .code(encoded))
        XCTAssertEqual(BarcodeResult(payload: encoded, symbology: .qr), .code(encoded))
        XCTAssertEqual(BarcodeResult(payload: encoded), .code(encoded))
    }

    func testUncertainCreateWaitsForRetryAfterAndExplicitReconciliation() async throws {
        let device = setup()
        let screen = try await openEditor(device)
        let model = screen.model
        defer {
            model.productCooldown?.cancel()
            screen.close()
        }
        var rejection = device.reply("{}", status: 503)
        await device.api.stubRead(
            "items",
            [
                device.reply(#"{"items":[],"totalCount":0,"pageNumber":1,"pageSize":20}"#)
            ]
        )
        model.updateProduct(draft)
        rejection.retryAfter = Date().addingTimeInterval(5)
        await device.api.add(.reply(rejection))
        model.saveProduct()
        await model.productTask?.value
        XCTAssertTrue(model.products.pending)
        XCTAssertTrue(model.products.cooling)
        XCTAssertEqual(model.products.errorKey, "throttled")
        await model.refreshProductPage()
        await model.productCooldown?.value
        XCTAssertFalse(model.products.cooling)
        model.showProducts()
        let before = await device.api.requests.filter { $0.route == "items" }
        XCTAssertEqual(before.count, 1)
        XCTAssertNotNil(before.first?.body)
        await model.refreshProductPage()
        let after = await device.api.requests.filter { $0.route == "items" }
        XCTAssertEqual(after.count, 2)
        XCTAssertNil(after.last?.body)
        XCTAssertEqual(after.last?.query.first { $0.name == "search" }?.value, "001")
        XCTAssertTrue(model.products.pending)
        XCTAssertNil(model.products.errorKey)
    }
}
