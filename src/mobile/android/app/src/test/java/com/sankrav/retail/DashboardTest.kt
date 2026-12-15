package com.sankrav.retail

import com.sankrav.retail.core.api.merchantJson
import com.sankrav.retail.core.ui.Problem
import com.sankrav.retail.features.dashboard.ChartPoint
import com.sankrav.retail.features.dashboard.DashboardAction
import com.sankrav.retail.features.dashboard.DashboardAlertDto
import com.sankrav.retail.features.dashboard.DashboardChartMode
import com.sankrav.retail.features.dashboard.DashboardClient
import com.sankrav.retail.features.dashboard.DashboardLoadResult
import com.sankrav.retail.features.dashboard.DashboardOverviewDto
import com.sankrav.retail.features.dashboard.DashboardPeriod
import com.sankrav.retail.features.dashboard.DashboardState
import com.sankrav.retail.features.dashboard.allowedDestination
import com.sankrav.retail.features.dashboard.applyDashboardLoad
import com.sankrav.retail.features.dashboard.beginDashboardLoad
import com.sankrav.retail.features.dashboard.chartRange
import com.sankrav.retail.features.dashboard.displayMessage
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
    private val samplePayload = contract("dashboard-v1.json").toString()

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
                assertNull(overview.profitChangePercent)
                assertEquals(BigDecimal("-50.25"), overview.revenueVsExpenses?.single()?.revenue)
                assertEquals(BigDecimal("482450"), overview.salesRevenue)
                assertEquals(BigDecimal("114920"), overview.tradingProfit)
                assertEquals(BigDecimal("86340.50"), overview.economics?.operatingProfit)
                assertEquals("CN-014", overview.latestSales.single().cancellationReference)
                val ordered = prioritizedAlerts(overview.alerts)
                assertEquals(listOf("ExpiringBatch", "PendingPurchaseOrder", "LowStock"), ordered.map { it.alertType })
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
                val cached = DashboardState(overview = merchantJson.decodeFromString<DashboardOverviewDto>(samplePayload))
                assertNull(applyDashboardLoad(cached, denied).overview)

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
    fun failedRefreshKeepsOnlyFiguresMatchingTheRequestedDatesAndRole() {
        val today = LocalDate.of(2026, 12, 14)
        val overview = merchantJson.decodeFromString<DashboardOverviewDto>(samplePayload)
        val initial = DashboardState(overview = overview, alertsPage = 2)
        val (refresh, _) = beginDashboardLoad("Owner", initial, today)
        assertTrue(refresh.loading)
        assertEquals(overview, refresh.overview)
        val failure = DashboardLoadResult.Failed(Problem(R.string.offline))
        val failed = applyDashboardLoad(refresh, failure)
        assertEquals(overview, failed.overview)
        assertEquals(2, failed.alertsPage)
        assertEquals(R.string.offline, failed.error?.messageId)
        val (same, _) = reduceDashboard(failed, DashboardAction.SelectPeriod(DashboardPeriod.Custom), today)
        assertEquals(overview, same.overview)
        assertNull(beginDashboardLoad("Owner", failed, today.plusDays(1)).first.overview)
        assertNull(beginDashboardLoad("Staff", failed, today).first.overview)
        val (changed, _) = reduceDashboard(failed, DashboardAction.SelectPeriod(DashboardPeriod.Last30), today)
        assertNull(changed.overview)
        val (invalid, _) = reduceDashboard(failed, DashboardAction.SelectCustomDates(today, today.minusDays(1)), today)
        assertNull(invalid.overview)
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

    @Test
    fun chartKeepsLossesBelowZeroAndScalesEachSeriesTogether() {
        val loss = ChartPoint("1", BigDecimal("-70.01"), BigDecimal.TEN)
        val gain = ChartPoint("2", BigDecimal("40.00"), BigDecimal("80"))
        val mixed = chartRange(listOf(loss, gain))
        assertEquals(loss.primary, mixed.low)
        assertEquals(gain.secondary, mixed.high)
        assertTrue(mixed.y(loss.primary) > mixed.y(BigDecimal.ZERO))
        assertTrue(mixed.y(gain.primary) < mixed.y(BigDecimal.ZERO))
        val negative = chartRange(listOf(loss.copy(secondary = null)))
        assertEquals(BigDecimal.ZERO, negative.high)
        assertTrue(negative.y(loss.primary) > negative.y(BigDecimal.ZERO))
        val zero = chartRange(listOf(ChartPoint("1", BigDecimal.ZERO, null)))
        assertTrue(zero.y(BigDecimal.ZERO).isFinite())
    }

    @Test
    fun knownMessagesKeepMerchantNamesAndLocalizedLabelsWhileUnknownTextSurvives() {
        val overview = merchantJson.decodeFromString<DashboardOverviewDto>(samplePayload)
        val alerts = overview.alerts.associateBy { it.alertType }
        val labels: (Int) -> String = { it.toString() }
        val stock = alerts.getValue("LowStock")
        assertEquals(
            "Atta · ${R.string.alert_stock} 2 · ${R.string.alert_reorder} 5",
            stock.displayMessage(labels),
        )
        assertEquals(
            "PO-94 · ${R.string.alert_pending_order}",
            alerts.getValue("PendingPurchaseOrder").displayMessage(labels),
        )
        assertEquals(
            "Butter · ${R.string.alert_batch} B2 · ${R.string.alert_expires_today}",
            alerts.getValue("ExpiringBatch").displayMessage(labels),
        )
        val unusual = stock.copy(message = "Custom owner message")
        assertEquals(unusual.message, unusual.displayMessage(labels))
    }

    @Test
    fun aRestoredDestinationMustBeAvailableForTheCurrentRole() {
        assertEquals(R.string.dashboard_title, allowedDestination(R.string.nav_customers, "Staff"))
        assertEquals(R.string.nav_customers, allowedDestination(R.string.nav_customers, "Manager"))
        assertEquals(R.string.dashboard_title, allowedDestination(R.string.nav_suppliers, "Manager"))
        assertEquals(R.string.nav_suppliers, allowedDestination(R.string.nav_suppliers, "Owner"))
        assertEquals(R.string.dashboard_title, allowedDestination(R.string.nav_products, "Staff"))
        assertEquals(R.string.nav_products, allowedDestination(R.string.nav_products, "Manager"))
        assertEquals(R.string.nav_products, allowedDestination(R.string.nav_products, "Owner"))
    }
}
