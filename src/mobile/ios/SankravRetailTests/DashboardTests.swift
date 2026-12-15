import Foundation
import XCTest

@testable import SankravRetail

@MainActor
final class DashboardTests: XCTestCase {
    func testSessionLoadsDashboardOverviewWithQueryParametersAndExactDecimals() async throws {
        let device = TestDevice()
        let owner = try await device.authenticated()
        await device.api.add(.reply(device.reply(try device.dashboardFixture())))

        let overview = try await device.session.dashboard(from: "2026-12-08", to: "2026-12-14", for: owner)
        let requests = await device.api.requests
        let request = try XCTUnwrap(requests.last)
        XCTAssertEqual(request.route, "dashboard")
        XCTAssertEqual(
            request.query,
            [URLQueryItem(name: "from", value: "2026-12-08"), URLQueryItem(name: "to", value: "2026-12-14")]
        )
        XCTAssertEqual(overview.salesCount, 148)
        XCTAssertNil(overview.profitChangePercent)
        XCTAssertEqual(overview.revenueVsExpenses.first?.revenue, Decimal(string: "-50.25"))
        XCTAssertEqual(overview.salesRevenue, Decimal(string: "482450"))
        XCTAssertEqual(overview.tradingProfit, Decimal(string: "114920"))
        XCTAssertEqual(overview.economics?.operatingProfit, Decimal(string: "86340.50"))
        XCTAssertEqual(overview.latestSales.first?.cancellationReference, "CN-014")
        let ordered = DashboardFormat.prioritizedAlerts(overview.alerts)
        XCTAssertEqual(ordered.map(\.alertType), ["ExpiringBatch", "PendingPurchaseOrder", "LowStock"])
    }

    func testKnownAlertsTranslateWithoutChangingMerchantNamesOrUnknownMessages() throws {
        let device = TestDevice()
        let overview = try device.reply(device.dashboardFixture()).decode(DashboardOverviewDTO.self)
        for language in ["bn", "en", "gu", "hi", "kn", "ml", "mr", "ta", "te"] {
            let locale = Locale(identifier: language + "-IN")
            let order = try XCTUnwrap(overview.alerts.first { $0.alertType == "PendingPurchaseOrder" })
            let batch = try XCTUnwrap(overview.alerts.first { $0.alertType == "ExpiringBatch" })
            let stock = try XCTUnwrap(overview.alerts.first { $0.alertType == "LowStock" })
            XCTAssertEqual(
                order.displayMessage(locale: locale),
                "PO-94 · " + locale.catalogValue("alert_pending_order")
            )
            XCTAssertTrue(batch.displayMessage(locale: locale).contains(locale.catalogValue("alert_expires_today")))
            XCTAssertEqual(
                stock.displayMessage(locale: locale),
                "Atta · \(locale.catalogValue("alert_stock")) 2 · \(locale.catalogValue("alert_reorder")) 5"
            )
        }
        let unusual = DashboardAlertDTO(
            alertType: "LowStock",
            priority: 0,
            title: "",
            message: "Custom owner message",
            actionLabel: "",
            actionRoute: ""
        )
        XCTAssertEqual(unusual.displayMessage(locale: Locale(identifier: "hi-IN")), unusual.message)
    }

    func testDateRangesFormattingAndRolesMatchWebContract() throws {
        let today = try XCTUnwrap(DashboardFormat.parseISODate("2026-12-14"))
        let last7 = DashboardFormat.resolveRange(period: .last7, today: today, customFrom: nil, customTo: nil)
        XCTAssertEqual(last7, DashboardRange(from: "2026-12-08", to: "2026-12-14"))

        let last30 = DashboardFormat.resolveRange(period: .last30, today: today, customFrom: nil, customTo: nil)
        XCTAssertEqual(last30, DashboardRange(from: "2026-11-15", to: "2026-12-14"))

        let cal = Calendar(identifier: .gregorian)
        let tooOld = try XCTUnwrap(cal.date(byAdding: .day, value: -90, to: today))
        let maxOk = try XCTUnwrap(cal.date(byAdding: .day, value: -89, to: today))
        let tomorrow = try XCTUnwrap(cal.date(byAdding: .day, value: 1, to: today))
        XCTAssertNil(DashboardFormat.resolveRange(period: .custom, today: today, customFrom: tomorrow, customTo: today))
        XCTAssertNil(DashboardFormat.resolveRange(period: .custom, today: today, customFrom: tooOld, customTo: today))
        XCTAssertNotNil(DashboardFormat.resolveRange(period: .custom, today: today, customFrom: maxOk, customTo: today))

        XCTAssertTrue(DashboardFormat.isRoleAllowed("Owner"))
        XCTAssertTrue(DashboardFormat.isRoleAllowed("manager"))
        XCTAssertFalse(DashboardFormat.isRoleAllowed("Staff"))
        XCTAssertFalse(DashboardFormat.isRoleAllowed(nil))

        XCTAssertEqual(DashboardFormat.formatINR(Decimal(string: "482450")), "₹4,82,450")
        XCTAssertEqual(DashboardFormat.formatINR(Decimal(string: "86340.50"), decimals: 2), "₹86,340.50")
        XCTAssertEqual(DashboardFormat.formatINR(Decimal(string: "-12500")), "-₹12,500")
        XCTAssertEqual(DashboardFormat.formatSignedPercent(try XCTUnwrap(Decimal(string: "12.44"))), "+12.4%")
        XCTAssertEqual(DashboardFormat.formatSignedPercent(try XCTUnwrap(Decimal(string: "-2.1"))), "-2.1%")
        let english = Locale(identifier: "en-IN")
        let kannada = Locale(identifier: "kn-IN")
        XCTAssertEqual(
            DashboardFormat.formatDateRange(start: "2026-11-15", end: "2026-12-14", locale: english),
            "15 Nov – 14 Dec 2026"
        )
        let localized = DashboardFormat.formatDateRange(start: "2026-11-15", end: "2026-12-14", locale: kannada)
        XCTAssertTrue(localized.contains("ನವೆಂ"))
        XCTAssertTrue(localized.contains("ಡಿಸೆಂ"))
    }

    func testDashboardStateSurvivesCompactAndUnfoldedResizes() async throws {
        let device = TestDevice()
        _ = try await device.authenticated()
        let covered = device.reply(
            """
            {"shopId":"\(device.shop)","eligible":false,"reason":"CoverageExists","prospectiveEnd":"2027-02-24T00:00:00Z"}
            """
        )
        await device.api.add(.reply(covered))
        try await device.stubWorkspace()
        let model = RetailModel(session: device.session)
        let screen = HostedScreen(model)
        defer { screen.close() }
        model.start()
        try await model.awaitReady()
        let timeout = ContinuousClock.now.advanced(by: .seconds(45))
        while model.dashboard.loading {
            guard ContinuousClock.now < timeout else {
                XCTFail("Dashboard did not finish loading")
                return
            }
            try await Task.sleep(for: .milliseconds(15))
        }

        XCTAssertEqual(model.dashboard.overview?.salesCount, 148)
        model.selectDashboardChartMode(.sales)
        model.toggleDashboardDetails()
        model.setDashboardAlertsPage(2)

        for size in [CGSize(width: 390, height: 820), CGSize(width: 860, height: 840), CGSize(width: 390, height: 820)]
        {
            try await screen.resize(size)
            XCTAssertEqual(model.dashboard.chartMode, .sales)
            XCTAssertTrue(model.dashboard.detailsExpanded)
            XCTAssertEqual(model.dashboard.alertsPage, 2)
            model.selectDashboardChartMode(.compare)
            try await screen.resize(size)
            XCTAssertEqual(model.dashboard.overview?.revenueVsExpenses.count, 1)
            model.selectDashboardChartMode(.sales)
        }
    }
}
