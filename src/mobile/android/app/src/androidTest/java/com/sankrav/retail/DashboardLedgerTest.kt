package com.sankrav.retail

import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.compose.ui.test.DeviceConfigurationOverride
import androidx.compose.ui.test.ForcedSize
import androidx.compose.ui.test.Locales
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.compose.ui.test.onNodeWithTag
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.then
import androidx.compose.ui.text.intl.LocaleList
import androidx.compose.ui.unit.DpRect
import androidx.compose.ui.unit.DpSize
import androidx.compose.ui.unit.dp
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
import org.junit.Rule
import org.junit.Test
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
                dashboard = { action -> dashboard = reduceDashboard(dashboard, action, today).first.copy(overview = sampleOverview()) },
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
}
