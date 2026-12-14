package com.sankrav.retail

import com.sankrav.retail.features.dashboard.DashboardAction
import com.sankrav.retail.features.dashboard.DashboardAlertDto
import com.sankrav.retail.features.dashboard.DashboardChartMode
import com.sankrav.retail.features.dashboard.DashboardClient
import com.sankrav.retail.features.dashboard.DashboardLoadResult
import com.sankrav.retail.features.dashboard.DashboardPeriod
import com.sankrav.retail.features.dashboard.DashboardState
import com.sankrav.retail.features.dashboard.applyDashboardLoad
import com.sankrav.retail.features.dashboard.formatInr
import com.sankrav.retail.features.dashboard.formatSignedPercent
import com.sankrav.retail.features.dashboard.isDashboardRoleAllowed
import com.sankrav.retail.features.dashboard.prioritizedAlerts
import com.sankrav.retail.features.dashboard.reduceDashboard
import com.sankrav.retail.features.dashboard.resolveDateRange
import kotlinx.coroutines.test.runTest
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test
import java.math.BigDecimal
import java.time.LocalDate

internal class DashboardTest {
    private val samplePayload =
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
        """.trimIndent()

    @Test
    fun clientLoadsFullDashboardOverviewWithExactDecimals() =
        runTest {
            MerchantHarness().use { harness ->
                val account = harness.owner()
                val client = DashboardClient(harness.api, harness.sessions)
                harness.enqueue(samplePayload)

                val result = client.fetch(account, LocalDate.of(2026, 12, 8), LocalDate.of(2026, 12, 14))
                val request = harness.expect("GET", "dashboard?from=2026-12-08&to=2026-12-14")
                assertTrue(checkNotNull(request.headers["Authorization"]).startsWith("Bearer "))
                assertTrue(result is DashboardLoadResult.Loaded)
                val overview = (result as DashboardLoadResult.Loaded).overview
                assertEquals(148, overview.salesCount)
                assertEquals(BigDecimal("482450"), overview.salesRevenue)
                assertEquals(BigDecimal("114920"), overview.tradingProfit)
                assertEquals(BigDecimal("86340.50"), overview.economics?.operatingProfit)
                assertEquals("CN-014", overview.latestSales.single().cancellationReference)
                val ordered = prioritizedAlerts(overview.alerts)
                assertEquals(listOf("LowStock", "ExpiringBatch", "PendingPurchaseOrder"), ordered.map { it.alertType })
            }
        }

    @Test
    fun clientMapsErrorsAndSessionExpirySafely() =
        runTest {
            MerchantHarness().use { harness ->
                val account = harness.owner()
                val client = DashboardClient(harness.api, harness.sessions)

                harness.fail("Dashboard.Forbidden", 403)
                val denied = client.fetch(account, LocalDate.of(2026, 12, 8), LocalDate.of(2026, 12, 14))
                assertTrue(denied is DashboardLoadResult.Failed)
                assertEquals(R.string.access_denied, (denied as DashboardLoadResult.Failed).problem.messageId)

                harness.enqueue("not-json")
                val malformed = client.fetch(account, LocalDate.of(2026, 12, 8), LocalDate.of(2026, 12, 14))
                assertTrue(malformed is DashboardLoadResult.Failed)
                assertEquals(R.string.dashboard_load_failed, (malformed as DashboardLoadResult.Failed).problem.messageId)

                harness.drop()
                val offline = client.fetch(account, LocalDate.of(2026, 12, 8), LocalDate.of(2026, 12, 14))
                assertTrue(offline is DashboardLoadResult.Failed)
                assertEquals(R.string.offline, (offline as DashboardLoadResult.Failed).problem.messageId)
            }
        }

    @Test
    fun dateRangeValidationAndRoleChecksMatchWebContract() {
        val today = LocalDate.of(2026, 12, 14)
        val last7 = resolveDateRange(DashboardPeriod.Last7, today, null, null)
        assertNotNull(last7)
        assertEquals(LocalDate.of(2026, 12, 8), last7?.from)
        assertEquals(today, last7?.to)

        val last30 = resolveDateRange(DashboardPeriod.Last30, today, null, null)
        assertEquals(LocalDate.of(2026, 11, 15), last30?.from)

        assertNull(resolveDateRange(DashboardPeriod.Custom, today, today, today.minusDays(1)))
        assertNull(resolveDateRange(DashboardPeriod.Custom, today, today.minusDays(90), today))
        assertNotNull(resolveDateRange(DashboardPeriod.Custom, today, today.minusDays(89), today))

        assertTrue(isDashboardRoleAllowed("Owner"))
        assertTrue(isDashboardRoleAllowed("manager"))
        assertFalse(isDashboardRoleAllowed("Staff"))
        assertFalse(isDashboardRoleAllowed(null))
    }

    @Test
    fun reducerAndFormattingBehaveConsistently() {
        val today = LocalDate.of(2026, 12, 14)
        val (customState, shouldLoad) = reduceDashboard(DashboardState(), DashboardAction.SelectPeriod(DashboardPeriod.Custom), today)
        assertTrue(shouldLoad)
        assertEquals(LocalDate.of(2026, 12, 8), customState.customFrom)
        assertEquals(today, customState.customTo)

        val (tooLongState, shouldLoadTooLong) =
            reduceDashboard(customState, DashboardAction.SelectCustomDates(today.minusDays(95), today), today)
        assertFalse(shouldLoadTooLong)
        assertTrue(tooLongState.customRangeTooLong)

        val (chartState, loadChart) = reduceDashboard(customState, DashboardAction.SelectChartMode(DashboardChartMode.Sales), today)
        assertFalse(loadChart)
        assertEquals(DashboardChartMode.Sales, chartState.chartMode)

        val (expandedState, _) = reduceDashboard(chartState, DashboardAction.ToggleDetails, today)
        assertTrue(expandedState.detailsExpanded)

        val alerts =
            listOf(
                DashboardAlertDto(alertType = "PendingPurchaseOrder", title = "PO"),
                DashboardAlertDto(alertType = "LowStock", title = "Low"),
            )
        assertEquals("LowStock", prioritizedAlerts(alerts).first().alertType)
        assertEquals("+12.4%", formatSignedPercent(BigDecimal("12.44")))
        assertEquals("-2.1%", formatSignedPercent(BigDecimal("-2.1")))
        assertTrue(formatInr(BigDecimal("482450")).contains("4,82,450"))
        assertFalse(applyDashboardLoad(DashboardState(loading = true), DashboardLoadResult.ScopeDropped).loading)
    }
}
