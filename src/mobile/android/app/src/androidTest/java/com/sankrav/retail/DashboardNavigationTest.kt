package com.sankrav.retail

import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.compose.ui.test.DeviceConfigurationOverride
import androidx.compose.ui.test.ForcedSize
import androidx.compose.ui.test.Locales
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.assertIsNotDisplayed
import androidx.compose.ui.test.assertIsSelected
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.isSelectable
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithTag
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.then
import androidx.compose.ui.text.intl.LocaleList
import androidx.compose.ui.unit.DpRect
import androidx.compose.ui.unit.DpSize
import androidx.compose.ui.unit.dp
import androidx.test.platform.app.InstrumentationRegistry
import com.sankrav.retail.core.session.Account
import com.sankrav.retail.core.session.Shop
import com.sankrav.retail.features.parties.PartiesState
import com.sankrav.retail.theme.Appearance
import com.sankrav.retail.theme.Fold
import com.sankrav.retail.theme.RetailTheme
import org.junit.Assert.assertEquals
import org.junit.Rule
import org.junit.Test

internal class DashboardNavigationTest {
    @get:Rule
    val compose = createComposeRule()
    private val compact = DpSize(360.dp, 800.dp)
    private val expanded = DpSize(860.dp, 840.dp)
    private var size by mutableStateOf(compact)
    private var fold by mutableStateOf<Fold?>(null)
    private var panel by mutableStateOf(Panel.Form)
    private val actions = mutableListOf<ShellAction>()

    private fun setup(
        multiple: Boolean = false,
        parties: PartiesState = PartiesState(),
    ) {
        val shop = Shop("shop", "Lakeview Stores", "Owner")
        val shops = if (multiple) listOf(shop, Shop("second", "Hilltop Market", "Owner")) else listOf(shop)
        val account = Account("user", "session", shop.shopId, shops, 1)
        val events = RetailEvents(actions::add, {}, {}, {}, {})
        compose.setContent {
            val config = DeviceConfigurationOverride.ForcedSize(size) then DeviceConfigurationOverride.Locales(LocaleList("en-IN"))
            DeviceConfigurationOverride(config) {
                RetailTheme {
                    WindowContent(RetailState(Stage.Dashboard, account, Appearance(), panel, parties = parties), events, fold)
                }
            }
        }
    }

    private fun row(label: String) = compose.onNode(hasText(label) and hasClickAction())

    @Test
    fun drawerTogglesGroupsAndBackClosesBeforeReturningHome() {
        setup()
        compose.onNodeWithTag("dashboard-menu").performClick()
        row("Sales").performClick()
        row("Sales history").assertIsDisplayed()
        row("Inventory").performClick()
        row("Sales history").assertDoesNotExist()
        row("Stock batches").performClick()
        row("Inventory").assertIsNotDisplayed()
        compose.onNodeWithTag("dashboard-menu").performClick()
        row("Stock batches").assertIsSelected()
        InstrumentationRegistry.getInstrumentation().sendKeyDownUpSync(android.view.KeyEvent.KEYCODE_BACK)
        row("Inventory").assertIsNotDisplayed()
        compose.onNode(hasText("Stock batches") and !hasClickAction()).assertIsDisplayed()
        InstrumentationRegistry.getInstrumentation().sendKeyDownUpSync(android.view.KeyEvent.KEYCODE_BACK)
        compose.onNodeWithText("Sales Revenue").assertIsDisplayed()
        assertEquals(emptyList<ShellAction>(), actions)
    }

    @Test
    fun selectionSurvivesResizingHingeAndAppearance() {
        setup()
        compose.onNodeWithTag("dashboard-menu").performClick()
        row("Purchasing").performClick()
        compose.runOnIdle { size = expanded }
        compose.onNodeWithTag("dashboard-menu").assertDoesNotExist()
        row("Suppliers").assertIsDisplayed().performClick()
        row("Suppliers").assertIsSelected()
        compose.runOnIdle { fold = Fold(DpRect(420.dp, 0.dp, 440.dp, 840.dp), true) }
        row("Suppliers").assertIsSelected().assertIsDisplayed()
        row("Appearance").performScrollTo().performClick()
        compose.runOnIdle { panel = Panel.Settings }
        compose.onNodeWithTag("task").assertIsDisplayed()
        compose.runOnIdle { panel = Panel.Form }
        row("Suppliers").assertIsSelected()
        compose.runOnIdle {
            size = compact
            fold = null
        }
        compose.onNodeWithTag("dashboard-menu").assertIsDisplayed()
        row("Purchasing").assertIsNotDisplayed()
        compose.onNode(hasText("Suppliers") and !hasClickAction()).assertIsDisplayed()
        assertEquals(listOf(ShellAction.Settings), actions)
    }

    @Test
    fun allDestinationsAreReachableInShortWindows() {
        size = DpSize(720.dp, 340.dp)
        setup()
        val sections =
            mapOf(
                "Sales" to listOf("Sales history", "Credit notes", "Customers", "Offline sales review"),
                "Inventory" to listOf("Products", "Services", "Receive stock", "Stock batches", "Stock adjustments"),
                "Purchasing" to listOf("Purchase orders", "Supplier bills", "Suppliers", "Supplier returns"),
                "Finance" to listOf("Tills & day close", "Expenses", "Bank accounts", "Profit & loss", "GST Returns", "Tally export"),
                "Shop settings" to listOf("Discount rules", "Audit log", "Subscription"),
            )
        compose.onNodeWithTag("dashboard-menu").performClick()
        for ((title, labels) in sections) {
            row(title).performScrollTo().performClick()
            for (label in labels) {
                row(label).performScrollTo().assertIsDisplayed().performClick()
                compose.onNode(hasText(label) and !hasClickAction()).assertIsDisplayed()
                compose.onNodeWithTag("dashboard-menu").performClick()
                row(label).performScrollTo().assertIsSelected()
            }
        }
        compose.onNode(hasText("Dashboard") and isSelectable()).performScrollTo().performClick()
        compose.onNodeWithText("Sales Revenue").assertIsDisplayed()
        assertEquals(emptyList<ShellAction>(), actions)
    }

    @Test
    fun switchShopRequiresMultipleShopsAndCloseKeepsDashboard() {
        setup(multiple = true)
        compose.onNodeWithTag("dashboard-menu").performClick()
        compose.onNodeWithContentDescription("Close").performClick()
        row("Sales").assertIsNotDisplayed()
        compose.onNodeWithTag("dashboard-menu").performClick()
        row("Switch active shop").performScrollTo().performClick()
        compose.waitForIdle()
        assertEquals(listOf(ShellAction.Switch), actions)
    }

    @Test
    fun singleShopOffersLogoutWithoutShopSwitching() {
        setup()
        compose.onNodeWithTag("dashboard-menu").performClick()
        row("Switch active shop").assertDoesNotExist()
        compose.onNodeWithTag("logout").performScrollTo().performClick()
        compose.waitForIdle()
        assertEquals(listOf(ShellAction.Logout), actions)
    }

    @Test
    fun compactBottomBarStaysVisibleOnDashboardWhenPartyFormDraftIsOpen() {
        setup(parties = PartiesState(addingCustomer = true, addingSupplier = true))
        compose.onNodeWithTag("dashboard-menu").assertIsDisplayed()
        compose.onNodeWithText("Subscription").assertIsDisplayed()
    }
}
