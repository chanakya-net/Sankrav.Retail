import Foundation
import XCTest

@testable import SankravRetail

@MainActor
final class DashboardTests: XCTestCase {
    private let sampleJSON =
        """
        {
          "generatedAt":"2026-12-14T08:30:00Z",
          "startDate":"2026-12-08",
          "endDate":"2026-12-14",
          "salesCount":148,
          "salesRevenue":482450,
          "hasNoSalesActivity":false,
          "customerCreditDue":34600,
          "netSalesBooked":482450,
          "netProfit":114920,
          "netProfitChangePercent":12.4,
          "netExpense":28580,
          "supplierPayables":61200,
          "lowStockItemCount":7,
          "stockValue":642800,
          "grossTradingProfitChangePercent":12.4,
          "cancellationAmount":4200,
          "cancellationCount":3,
          "economics":{
            "grossTradingProfit":114920,
            "operatingProfit":86340.50,
            "operatingProfitStatus":"Complete",
            "limitations":["historical-cost-snapshots-preserved","purchase-tax-recoverability-unmodeled"]
          },
          "alerts":[
            {
              "alertType":"PendingPurchaseOrder","priority":1,"title":"Pending purchase order",
              "message":"PO-94 pending","actionLabel":"Review","actionRoute":"/inventory/purchase-orders"
            },
            {
              "alertType":"ExpiringBatch","priority":0,"title":"Expiring batch",
              "message":"Butter expires today","actionLabel":"Review","actionRoute":"/inventory/batches"
            },
            {
              "alertType":"LowStock","priority":2,"title":"Low stock",
              "message":"Atta running low","actionLabel":"Manage","actionRoute":"/inventory"
            }
          ],
          "salesTrendSeries":[
            {"date":"2026-12-13","amount":86900,"netAmount":85400,"cancellationAmount":1500}
          ],
          "revenueVsExpenses":[
            {"date":"2026-12-13","revenue":85400,"expenses":5380}
          ],
          "latestSales":[
            {
              "saleId":"s-1",
              "invoiceNumber":"INV-2026-1480",
              "customerDisplayName":"Meera Nair",
              "soldAt":"2026-12-14T06:18:00Z",
              "totalAmount":1420,
              "status":"Cancelled",
              "cancellationReference":"CN-014",
              "cancelledAt":"2026-12-14T07:00:00Z"
            }
          ]
        }
        """

    func testSessionLoadsDashboardOverviewWithQueryParametersAndExactDecimals() async throws {
        let device = TestDevice()
        let owner = try await device.authenticated()
        await device.api.add(.reply(device.reply(sampleJSON)))

        let overview = try await device.session.dashboard(from: "2026-12-08", to: "2026-12-14", for: owner)
        let requests = await device.api.requests
        let request = try XCTUnwrap(requests.last)
        XCTAssertEqual(request.route, "dashboard")
        XCTAssertEqual(
            request.query,
            [URLQueryItem(name: "from", value: "2026-12-08"), URLQueryItem(name: "to", value: "2026-12-14")]
        )
        XCTAssertEqual(overview.salesCount, 148)
        XCTAssertEqual(overview.salesRevenue, Decimal(string: "482450"))
        XCTAssertEqual(overview.tradingProfit, Decimal(string: "114920"))
        XCTAssertEqual(overview.economics?.operatingProfit, Decimal(string: "86340.50"))
        XCTAssertEqual(overview.latestSales.first?.cancellationReference, "CN-014")
        let ordered = DashboardFormat.prioritizedAlerts(overview.alerts)
        XCTAssertEqual(ordered.map(\.alertType), ["LowStock", "ExpiringBatch", "PendingPurchaseOrder"])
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
        XCTAssertEqual(DashboardFormat.formatDateRange(start: "2026-11-15", end: "2026-12-14"), "15 Nov – 14 Dec 2026")
    }

    func testDashboardStateSurvivesCompactAndUnfoldedResizes() async throws {
        let device = TestDevice()
        _ = try await device.authenticated()
        let covered = device.reply(
            """
            {"shopId":"\(device.shop)","eligible":false,"reason":"CoverageExists","prospectiveEnd":"2027-02-24T00:00:00Z"}
            """
        )
        await device.api.add(.reply(covered), .reply(device.subscription), .reply(device.reply(sampleJSON)))
        let model = RetailModel(session: device.session)
        let screen = HostedScreen(model)
        defer { screen.close() }
        model.start()
        try await screen.awaitReady()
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
        }
    }
}
