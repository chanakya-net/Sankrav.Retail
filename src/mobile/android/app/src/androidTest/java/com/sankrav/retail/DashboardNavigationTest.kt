package com.sankrav.retail

import androidx.activity.ComponentActivity
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.compose.ui.test.DeviceConfigurationOverride
import androidx.compose.ui.test.ForcedSize
import androidx.compose.ui.test.Locales
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.assertIsNotDisplayed
import androidx.compose.ui.test.assertIsSelected
import androidx.compose.ui.test.hasAnyAncestor
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasScrollAction
import androidx.compose.ui.test.hasTestTag
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.isNotDisplayed
import androidx.compose.ui.test.isSelectable
import androidx.compose.ui.test.junit4.v2.createAndroidComposeRule
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithTag
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.performTouchInput
import androidx.compose.ui.test.swipeDown
import androidx.compose.ui.test.then
import androidx.compose.ui.test.waitUntilAtLeastOneExists
import androidx.compose.ui.test.waitUntilDoesNotExist
import androidx.compose.ui.text.intl.LocaleList
import androidx.compose.ui.unit.DpRect
import androidx.compose.ui.unit.DpSize
import androidx.compose.ui.unit.dp
import com.sankrav.retail.core.session.Account
import com.sankrav.retail.core.session.Shop
import com.sankrav.retail.features.dashboard.DashboardOverviewDto
import com.sankrav.retail.features.dashboard.DashboardState
import com.sankrav.retail.features.parties.PartiesState
import com.sankrav.retail.features.shops.ShopAction
import com.sankrav.retail.features.shops.ShopState
import com.sankrav.retail.features.shops.ShopStep
import com.sankrav.retail.features.subscription.ShopSubscriptionStatusDto
import com.sankrav.retail.features.subscription.SubscriptionAction
import com.sankrav.retail.features.subscription.SubscriptionState
import com.sankrav.retail.theme.Appearance
import com.sankrav.retail.theme.Brightness
import com.sankrav.retail.theme.Fold
import com.sankrav.retail.theme.RetailTheme
import org.junit.Assert.assertEquals
import org.junit.Rule
import org.junit.Test

internal class DashboardNavigationTest {
    @get:Rule(order = 0)
    val responsiveness = ResponsivenessRule()

    @get:Rule(order = 1)
    val compose = createAndroidComposeRule<ComponentActivity>()
    private val compact = DpSize(360.dp, 800.dp)
    private val expanded = DpSize(860.dp, 840.dp)
    private var size by mutableStateOf(compact)
    private var fold by mutableStateOf<Fold?>(null)
    private var panel by mutableStateOf(Panel.Form)
    private val actions = mutableListOf<ShellAction>()
    private var subscriptionRefreshes = 0
    private var picking by mutableStateOf(false)
    private val selectedShops = mutableListOf<String>()

    private fun setup(
        multiple: Boolean = false,
        parties: PartiesState = PartiesState(),
    ) {
        val shop = Shop("shop", "Lakeview Stores", "Owner")
        val shops = if (multiple) listOf(shop, Shop("second", "Hilltop Market", "Owner")) else listOf(shop)
        val account = Account("user", "session", shop.shopId, shops, 1)
        val status = ShopSubscriptionStatusDto(state = "Active", entitlementSynchronization = "Applied")
        var subscription by mutableStateOf(SubscriptionState(loaded = true, status = status))
        val onSubscription: (SubscriptionAction) -> Unit = {
            if (it == SubscriptionAction.Refresh) subscriptionRefreshes++
            if (it == SubscriptionAction.ToggleDetails) {
                subscription = subscription.copy(detailsExpanded = !subscription.detailsExpanded)
            }
        }
        val select: (ShopAction) -> Unit = { action ->
            if (action is ShopAction.Select) selectedShops.add(action.id)
        }
        val events = RetailEvents(actions::add, {}, select, {}, {}, subscription = onSubscription)
        compose.setContent {
            val config = DeviceConfigurationOverride.ForcedSize(size) then DeviceConfigurationOverride.Locales(LocaleList("en-IN"))
            DeviceConfigurationOverride(config) {
                RetailTheme {
                    val dashboard = DashboardState(overview = DashboardOverviewDto(salesRevenue = java.math.BigDecimal.TEN))
                    val state =
                        RetailState(
                            if (picking) Stage.Setup(ShopState(ShopStep.Picker, choices = shops)) else Stage.Dashboard,
                            account,
                            Appearance(),
                            panel,
                            parties = parties,
                            dashboard = dashboard,
                            subscription = subscription,
                        )
                    WindowContent(state, events, fold)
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
        row("Customers").assertIsDisplayed()
        row("Purchasing").performClick()
        row("Customers").assertDoesNotExist()
        row("Suppliers").performClick()
        val menu = hasTestTag("dashboard-menu")
        compose.waitUntilAtLeastOneExists(menu, 5_000)
        row("Purchasing").assertIsNotDisplayed()
        compose.onNode(menu).performClick()
        // The selected row stays composed offscreen. The bottom bar disappears only once the drawer opens.
        compose.waitUntilDoesNotExist(menu, 5_000)
        row("Suppliers").assertIsDisplayed().assertIsSelected()
        // Dispatch one Back per step without depending on emulator key delivery.
        compose.runOnIdle { compose.activity.onBackPressedDispatcher.onBackPressed() }
        compose.waitUntil("Back closes the drawer", 5_000) { row("Purchasing").isNotDisplayed() }
        row("Purchasing").assertIsNotDisplayed()
        compose.onNode(menu).assertIsDisplayed()
        compose.onNode(hasText("Suppliers") and !hasClickAction()).assertIsDisplayed()
        compose.runOnIdle { compose.activity.onBackPressedDispatcher.onBackPressed() }
        compose.waitUntilAtLeastOneExists(hasText("Sales Revenue"), 5_000)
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
                "Sales" to listOf("Customers"),
                "Inventory" to listOf("Products"),
                "Purchasing" to listOf("Suppliers"),
                "Shop settings" to listOf("Subscription"),
            )
        compose.onNodeWithTag("dashboard-menu").performClick()
        row("Finance").assertDoesNotExist()
        for ((title, labels) in sections) {
            row(title).performScrollTo().performClick()
            for (label in labels) {
                row(label).performScrollTo().assertIsDisplayed().performClick()
                if (label == "Subscription") {
                    compose.onNodeWithTag("subscription-content").assertIsDisplayed()
                } else {
                    compose.onNode(hasText(label) and !hasClickAction()).assertIsDisplayed()
                }
                compose.onNodeWithTag("dashboard-menu").performClick()
                row(label).performScrollTo().assertIsSelected()
            }
        }
        compose.onNode(hasText("Dashboard") and isSelectable()).performScrollTo().performClick()
        compose.onNodeWithText("Sales Revenue").assertIsDisplayed()
        assertEquals(emptyList<ShellAction>(), actions)
    }

    @Test
    fun shopPickerPreservesDestinationAndOnlySelectsADifferentShop() {
        setup(multiple = true)
        compose.onNodeWithText("Customers").performClick()
        compose.runOnIdle { picking = true }
        row("Lakeview Stores").assertIsSelected()
        compose.onNodeWithText("Current shop").assertIsDisplayed()
        compose.runOnIdle { picking = false }
        compose.onNode(hasText("Customers") and !hasClickAction()).assertIsDisplayed()
        assertEquals(emptyList<String>(), selectedShops)
        compose.runOnIdle { picking = true }
        row("Hilltop Market").performClick()
        assertEquals(listOf("second"), selectedShops)
    }

    @Test
    fun appearanceAndLanguageRemainReachableAcrossResize() {
        panel = Panel.Settings
        setup()
        row("Dark").performClick()
        row("Lagoon").performScrollTo().performClick()
        val styles = actions.filterIsInstance<ShellAction.Style>()
        assertEquals(Brightness.Dark, styles.first().appearance.mode)
        assertEquals("lagoon", styles.last().appearance.palette)
        compose.onNodeWithTag("settings-Language").performScrollTo().performClick()
        compose.waitUntilAtLeastOneExists(hasText("ಕನ್ನಡ"), 5_000)
        compose.runOnIdle { size = expanded }
        row("English").assertIsSelected()
        compose.runOnIdle { compose.activity.onBackPressedDispatcher.onBackPressed() }
        compose.onNodeWithTag("settings-License").performScrollTo().performClick()
        // FontLicense reads the bundled resource on Dispatchers.IO, outside Compose idling.
        val license = hasText("SIL OPEN FONT LICENSE", substring = true, ignoreCase = true)
        compose.waitUntilAtLeastOneExists(license, 5_000)
        compose.onNode(license).assertExists()
        row("Done").performClick()
        assertEquals(ShellAction.Back, actions.last())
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
    fun subscriptionRefreshRemainsReachableAcrossWidthsAndHinges() {
        setup()
        compose.onNodeWithText("Subscription").performClick()
        val content = compose.onNodeWithTag("subscription-content")
        val panes = compose.onAllNodes(hasScrollAction() and hasAnyAncestor(hasTestTag("subscription-content")))
        compose.onNodeWithTag("subscription-refresh").assertDoesNotExist()
        content.assertIsDisplayed()
        panes[0].performTouchInput { swipeDown() }
        compose.waitForIdle()
        assertEquals(1, subscriptionRefreshes)
        row("Technical sync details").performScrollTo().performClick()
        val detail = compose.onNodeWithText("Last synchronized")
        detail.performScrollTo().assertIsDisplayed()
        compose.runOnIdle { size = expanded }
        content.assertIsDisplayed()
        panes[0].performTouchInput { swipeDown() }
        panes[1].performTouchInput { swipeDown() }
        compose.waitForIdle()
        assertEquals(3, subscriptionRefreshes)
        detail.performScrollTo().assertIsDisplayed()
        compose.runOnIdle { fold = Fold(DpRect(420.dp, 0.dp, 440.dp, 840.dp), true) }
        content.assertIsDisplayed()
        compose.runOnIdle {
            fold = null
            size = compact
        }
        detail.performScrollTo().assertIsDisplayed()
        content.assertIsDisplayed()
        compose.onNodeWithTag("subscription-refresh").assertDoesNotExist()
        assertEquals(emptyList<ShellAction>(), actions)
    }

    @Test
    fun compactBottomBarStaysVisibleOnDashboardWhenPartyFormDraftIsOpen() {
        setup(parties = PartiesState(addingCustomer = true, addingSupplier = true))
        compose.onNodeWithTag("dashboard-menu").assertIsDisplayed()
        compose.onNodeWithText("Subscription").assertIsDisplayed()
    }
}
