package com.sankrav.retail

import android.graphics.Bitmap
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.compose.ui.graphics.asAndroidBitmap
import androidx.compose.ui.semantics.SemanticsActions
import androidx.compose.ui.semantics.SemanticsProperties
import androidx.compose.ui.test.DeviceConfigurationOverride
import androidx.compose.ui.test.ForcedSize
import androidx.compose.ui.test.Locales
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.captureToImage
import androidx.compose.ui.test.click
import androidx.compose.ui.test.hasAnyAncestor
import androidx.compose.ui.test.hasTestTag
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.compose.ui.test.onNodeWithTag
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.onRoot
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.performSemanticsAction
import androidx.compose.ui.test.performTouchInput
import androidx.compose.ui.test.swipeLeft
import androidx.compose.ui.test.swipeRight
import androidx.compose.ui.test.swipeUp
import androidx.compose.ui.test.then
import androidx.compose.ui.text.TextLayoutResult
import androidx.compose.ui.text.intl.LocaleList
import androidx.compose.ui.unit.DpRect
import androidx.compose.ui.unit.DpSize
import androidx.compose.ui.unit.dp
import androidx.test.platform.app.InstrumentationRegistry
import com.sankrav.retail.core.session.Account
import com.sankrav.retail.core.session.Shop
import com.sankrav.retail.features.dashboard.DashboardAlertDto
import com.sankrav.retail.features.dashboard.DashboardChartMode
import com.sankrav.retail.features.dashboard.DashboardEconomicsDto
import com.sankrav.retail.features.dashboard.DashboardLatestSaleDto
import com.sankrav.retail.features.dashboard.DashboardOverviewDto
import com.sankrav.retail.features.dashboard.DashboardPeriod
import com.sankrav.retail.features.dashboard.DashboardState
import com.sankrav.retail.features.dashboard.RevenueVsExpensesPointDto
import com.sankrav.retail.features.dashboard.SalesTrendPointDto
import com.sankrav.retail.features.dashboard.reduceDashboard
import com.sankrav.retail.theme.Appearance
import com.sankrav.retail.theme.Fold
import com.sankrav.retail.theme.RetailTheme
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Rule
import org.junit.Test
import java.io.File
import java.math.BigDecimal
import java.time.LocalDate

internal class DashboardLedgerTest {
    @get:Rule
    val compose = createComposeRule()
    private val phone = DpSize(390.dp, 820.dp)
    private val foldable = DpSize(860.dp, 840.dp)
    private var size by mutableStateOf(phone)
    private var fold by mutableStateOf<Fold?>(null)
    private var dashboard by mutableStateOf(DashboardState(overview = sampleOverview()))
    private val today = LocalDate.of(2026, 12, 14)

    private fun sampleOverview() =
        DashboardOverviewDto(
            startDate = "2026-12-08",
            endDate = "2026-12-14",
            salesCount = 148,
            salesRevenue = BigDecimal("482450"),
            customerCreditDue = BigDecimal("34600"),
            netExpense = BigDecimal("28580"),
            supplierPayables = BigDecimal("61200"),
            lowStockItemCount = 7,
            stockValue = BigDecimal("642800"),
            grossTradingProfitChangePercent = BigDecimal("12.4"),
            cancellationAmount = BigDecimal("4200"),
            cancellationCount = 3,
            economics =
                DashboardEconomicsDto(
                    grossTradingProfit = BigDecimal("114920"),
                    operatingProfit = BigDecimal("86340.50"),
                    operatingProfitStatus = "Complete",
                    limitations = listOf("historical-cost-snapshots-preserved"),
                ),
            alerts =
                (1..6).map { idx ->
                    DashboardAlertDto(
                        alertType = if (idx <= 3) "LowStock" else "ExpiringBatch",
                        priority = if (idx <= 3) 2 else 0,
                        title = if (idx <= 3) "Low stock" else "Expiring batch",
                        message = "Alert item $idx needs review.",
                        actionRoute = "/inventory",
                    )
                },
            salesTrendSeries =
                listOf(
                    SalesTrendPointDto("2026-12-13", BigDecimal("86900"), BigDecimal("85400")),
                    SalesTrendPointDto("2026-12-14", BigDecimal("72800"), BigDecimal("72800")),
                ),
            revenueVsExpenses =
                listOf(
                    RevenueVsExpensesPointDto("2026-12-13", BigDecimal("85400"), BigDecimal("5380")),
                    RevenueVsExpensesPointDto("2026-12-14", BigDecimal("72800"), BigDecimal("3000")),
                ),
            latestSales =
                listOf(
                    DashboardLatestSaleDto(
                        saleId = "s-1",
                        invoiceNumber = "INV-2026-1480",
                        customerDisplayName = "Meera Nair",
                        soldAt = "2026-12-14T06:18:00Z",
                        totalAmount = BigDecimal("1420"),
                        status = "Cancelled",
                        cancellationReference = "CN-014",
                        cancelledAt = "2026-12-14T07:00:00Z",
                    ),
                ),
        )

    private fun setup() {
        val shop = Shop("shop", "Kaveri Supermart", "Owner")
        val account = Account("user", "session", shop.shopId, listOf(shop), 1)
        val events =
            RetailEvents(
                shell = {},
                authentication = {},
                setup = {},
                trial = {},
                billing = {},
                dashboard = { action ->
                    val current = dashboard.overview
                    dashboard = reduceDashboard(dashboard, action, today).first.copy(overview = current)
                },
            )
        compose.setContent {
            val config = DeviceConfigurationOverride.ForcedSize(size) then DeviceConfigurationOverride.Locales(LocaleList("en-IN"))
            DeviceConfigurationOverride(config) {
                RetailTheme {
                    WindowContent(RetailState(Stage.Dashboard, account, Appearance(), dashboard = dashboard), events, fold)
                }
            }
        }
    }

    @Test
    fun ledgerInteractionsSurvivePhoneFoldableAndHingeTransitions() {
        setup()
        compose.onNodeWithTag("sales-revenue-card").assertIsDisplayed()
        compose.onNodeWithTag("gross-profit-card").assertIsDisplayed()
        compose.onNodeWithText("Custom").performClick()
        assertEquals(DashboardPeriod.Custom, dashboard.period)
        compose.onNodeWithTag("dashboard-from-date").assertIsDisplayed()
        compose.onNodeWithTag("dashboard-calc-details").performScrollTo().performClick()
        compose.onNodeWithText("Historical cost snapshots are preserved.").assertIsDisplayed()
        compose.onNodeWithTag("dashboard-chart-card").performScrollTo()
        compose.onNodeWithText("Trend").performClick()
        assertEquals(DashboardChartMode.Sales, dashboard.chartMode)

        compose.runOnIdle { size = foldable }
        compose.waitForIdle()
        compose.onNodeWithTag("dashboard-hero").performScrollTo().assertIsDisplayed()
        compose.onNodeWithTag("dashboard-chart-card").performScrollTo().assertIsDisplayed()
        assertEquals(DashboardPeriod.Custom, dashboard.period)
        assertEquals(DashboardChartMode.Sales, dashboard.chartMode)

        compose.runOnIdle { fold = Fold(DpRect(420.dp, 0.dp, 440.dp, 840.dp), vertical = true) }
        compose.waitForIdle()
        compose.onNodeWithTag("dashboard-hero").assertIsDisplayed()

        compose.runOnIdle {
            size = phone
            fold = null
        }
        compose.waitForIdle()
        compose.onNodeWithTag("dashboard-sales-card").performScrollTo().assertIsDisplayed()
        compose.onNodeWithText("INV-2026-1480").performScrollTo().assertIsDisplayed()
        compose.onNodeWithText("Alert item 6 needs review.").performScrollTo().assertIsDisplayed()
        compose.onNodeWithText("Next").performScrollTo().performClick()
        assertEquals(2, dashboard.alertsPage)
        compose.onNodeWithText("Alert item 3 needs review.").performScrollTo().assertIsDisplayed()
    }

    @Test
    fun swipeThePlotToBrowseDatesAndTapToInspectWithoutBlockingVerticalScroll() {
        val points =
            (29 downTo 0).map { day ->
                RevenueVsExpensesPointDto(today.minusDays(day.toLong()).toString(), BigDecimal(day + 1), BigDecimal.ZERO)
            }
        val overview =
            sampleOverview().copy(
                startDate = points.first().date,
                revenueVsExpenses = points,
                salesTrendSeries = points.map { SalesTrendPointDto(it.date, it.revenue) },
            )
        dashboard = DashboardState(overview = overview, period = DashboardPeriod.Last30)
        setup()
        val card = compose.onNodeWithTag("dashboard-chart-card")
        val plot = compose.onNodeWithTag("dashboard-chart-plot")

        fun offset() = plot.fetchSemanticsNode().config[SemanticsProperties.HorizontalScrollAxisRange].value()

        for (mode in listOf("Comparison", "Trend")) {
            card.performScrollTo()
            compose.onNodeWithText(mode).performClick()
            val end = offset()
            plot.performTouchInput { swipeRight() }
            val earlier = offset()
            assertTrue(earlier < end)
            plot.performTouchInput { click() }
            val selected = checkNotNull(dashboard.selectedBarIndex)
            assertTrue(selected < points.lastIndex)
            val amount = "₹${points[selected].revenue}.00"
            compose.onNode(hasText(amount) and hasAnyAncestor(hasTestTag("dashboard-chart-summary"))).assertIsDisplayed()
            plot.performTouchInput { swipeLeft() }
            assertTrue(offset() > earlier)
        }
        val top = card.fetchSemanticsNode().positionInRoot.y
        plot.performTouchInput { swipeUp() }
        assertTrue(card.fetchSemanticsNode().positionInRoot.y < top)
    }

    @Test
    fun thirtyDaysKeepEveryHeaderLabelAndExposeSignedDailyValuesOnTheFold() {
        val dates = (29 downTo 0).map { today.minusDays(it.toLong()).toString() }
        val amounts =
            dates.mapIndexed { i, date ->
                val value = if (i == 0) "-16000.25" else (25000 + (i * 13283 % 61000)).toString()
                RevenueVsExpensesPointDto(date, BigDecimal(value), (1200 + (i * 3067 % 18000)).toBigDecimal())
            }
        val overview =
            sampleOverview().copy(
                startDate = dates.first(),
                revenueVsExpenses = amounts,
                salesTrendSeries = amounts.map { SalesTrendPointDto(it.date, it.revenue) },
            )
        size = DpSize(852.dp, 883.dp)
        dashboard = DashboardState(overview = overview, period = DashboardPeriod.Last30)
        setup()
        compose.onNodeWithTag("dashboard-chart-plot").assertIsDisplayed()
        savePreview("compare")
        for (label in listOf("Last 7 days", "Last 30 days", "Custom", "Comparison", "Trend")) {
            val results = mutableListOf<TextLayoutResult>()
            compose
                .onNodeWithText(label, useUnmergedTree = true)
                .assertIsDisplayed()
                .performSemanticsAction(SemanticsActions.GetTextLayoutResult) { assertTrue(it(results)) }
            val layout = results.single()
            assertFalse(label, layout.didOverflowHeight || layout.multiParagraph.didExceedMaxLines)
            for (line in 0 until layout.lineCount) {
                assertTrue(label, layout.getLineLeft(line) >= -0.5f && layout.getLineRight(line) <= layout.size.width + 0.5f)
            }
            assertFalse(label, (0 until layout.lineCount).any { layout.isLineEllipsized(it) })
        }
        compose.onNodeWithTag("dashboard-chart-day").performSemanticsAction(SemanticsActions.SetProgress) { assertTrue(it(0f)) }
        compose.onNode(hasText("-₹16,000.25") and hasAnyAncestor(hasTestTag("dashboard-chart-summary"))).assertIsDisplayed()
        assertEquals(0, dashboard.selectedBarIndex)
        compose.onNodeWithText("Trend").performClick()
        compose.onNodeWithTag("dashboard-chart-plot").assertIsDisplayed()
        savePreview("trend")
        compose.onNodeWithText("Last 7 days").performClick()
        assertEquals(DashboardPeriod.Last7, dashboard.period)
    }

    private fun savePreview(mode: String) {
        val picture = compose.onRoot().captureToImage().asAndroidBitmap()
        val destination = InstrumentationRegistry.getInstrumentation().targetContext.getExternalFilesDir(null)
        val file = File.createTempFile("dashboard-$mode-", ".png", destination)
        file.outputStream().use { assertTrue(picture.compress(Bitmap.CompressFormat.PNG, 100, it)) }
    }
}
