package com.sankrav.retail

import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.assertTextContains
import androidx.compose.ui.test.hasScrollToIndexAction
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.compose.ui.test.onNodeWithTag
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.performTextInput
import androidx.compose.ui.test.performTouchInput
import androidx.compose.ui.test.swipeDown
import androidx.test.platform.app.InstrumentationRegistry
import com.sankrav.retail.features.parties.CustomerDraft
import com.sankrav.retail.features.parties.CustomersScreen
import com.sankrav.retail.features.parties.PartiesState
import com.sankrav.retail.features.parties.PartyAction
import com.sankrav.retail.features.parties.PartyGstStep
import com.sankrav.retail.theme.RetailTheme
import org.junit.Assert.assertEquals
import org.junit.Rule
import org.junit.Test

internal class CustomerEntryTest {
    @get:Rule
    val compose = createComposeRule()
    private var state by mutableStateOf(PartiesState())
    private var refreshes = 0

    private fun setup(initial: PartiesState = PartiesState(addingCustomer = true)) {
        state = initial
        compose.setContent {
            RetailTheme { CustomersScreen(state, true, true, false, ::handle) }
        }
    }

    private fun handle(action: PartyAction) {
        when (action) {
            is PartyAction.EditCustomer -> state = state.copy(customerDraft = action.draft)
            PartyAction.RefreshCustomers -> refreshes++
            else -> error("Unexpected customer action")
        }
    }

    @Test
    fun pullRefreshOnEmptyResultsPreservesTheFilter() {
        setup(PartiesState(customersLoaded = true, customerSearch = "Gita"))
        val app = InstrumentationRegistry.getInstrumentation().targetContext
        compose.onNodeWithText(app.getString(R.string.customer_empty_desc)).assertDoesNotExist()
        compose.onNodeWithTag("customers-refresh").assertDoesNotExist()
        compose.onNodeWithTag("add-customer-button").assertIsDisplayed()
        compose.onNode(hasScrollToIndexAction()).performTouchInput { swipeDown() }
        compose.waitForIdle()
        assertEquals(1, refreshes)
        assertEquals("Gita", state.customerSearch)
    }

    @Test
    fun registrationChoicesOpenTheirStepWithoutSubmittingOrStartingALookup() {
        setup()
        val app = InstrumentationRegistry.getInstrumentation().targetContext
        compose.onNodeWithText(app.getString(R.string.party_gst_registered)).performClick()
        compose.onNodeWithTag("party-lookup-gstin").performTextInput("29")
        compose.onNodeWithText(app.getString(R.string.back)).performClick()
        compose.onNodeWithText(app.getString(R.string.party_gst_unregistered)).performClick()
        compose.onNodeWithTag("customer-name").assertIsDisplayed()
        assertEquals("", state.customerDraft.lookupGstin)
        assertEquals(false, state.customerDraft.registeredChoice)
    }

    @Test
    fun manualEntryOpensTheFormAndOnlyEnforcedCreditShowsTheDraftAmounts() {
        setup(PartiesState(addingCustomer = true, customerDraft = CustomerDraft(step = PartyGstStep.Lookup, registeredChoice = true)))
        val app = InstrumentationRegistry.getInstrumentation().targetContext
        compose.onNodeWithTag("party-gst-manual").performScrollTo().performClick()
        val limit = compose.onNodeWithTag("customer-credit-limit")
        val terms = compose.onNodeWithTag("customer-credit-terms")
        limit.assertDoesNotExist()
        terms.assertDoesNotExist()
        val enforced = compose.onNodeWithText(app.getString(R.string.customer_credit_enforced))
        enforced.performScrollTo().performClick()
        limit.performScrollTo().assertIsDisplayed()
        terms.performScrollTo().performTextInput("30")
        compose.onNodeWithText(app.getString(R.string.customer_credit_no)).performScrollTo().performClick()
        limit.assertDoesNotExist()
        terms.assertDoesNotExist()
        enforced.performScrollTo().performClick()
        terms.performScrollTo().assertTextContains("30")
    }
}
