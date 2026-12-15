package com.sankrav.retail

import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.compose.ui.test.DeviceConfigurationOverride
import androidx.compose.ui.test.FontScale
import androidx.compose.ui.test.ForcedSize
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.click
import androidx.compose.ui.test.hasScrollToIndexAction
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.compose.ui.test.onNodeWithTag
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.performTextInput
import androidx.compose.ui.test.performTouchInput
import androidx.compose.ui.test.swipeDown
import androidx.compose.ui.test.then
import androidx.compose.ui.unit.DpSize
import androidx.compose.ui.unit.dp
import androidx.test.platform.app.InstrumentationRegistry
import com.sankrav.retail.features.parties.PartiesState
import com.sankrav.retail.features.parties.PartyAction
import com.sankrav.retail.features.parties.PartyGstStep
import com.sankrav.retail.features.parties.SupplierDto
import com.sankrav.retail.features.parties.SupplierRegType
import com.sankrav.retail.features.parties.SuppliersScreen
import com.sankrav.retail.features.parties.formatPartyAmount
import com.sankrav.retail.theme.RetailTheme
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Rule
import org.junit.Test
import java.math.BigDecimal

internal class SupplierEntryTest {
    @get:Rule
    val compose = createComposeRule()
    private val app = InstrumentationRegistry.getInstrumentation().targetContext
    private var state by mutableStateOf(PartiesState())
    private var refreshes = 0
    private var opens = 0

    private fun setup(
        initial: PartiesState = PartiesState(addingSupplier = true),
        owner: Boolean = true,
        scale: Float = 1f,
    ) {
        state = initial
        compose.setContent {
            val size = DeviceConfigurationOverride.ForcedSize(DpSize(360.dp, 800.dp))
            DeviceConfigurationOverride(size then DeviceConfigurationOverride.FontScale(scale)) {
                RetailTheme { SuppliersScreen(state, owner, false, ::handle) }
            }
        }
    }

    private fun handle(action: PartyAction) {
        when (action) {
            is PartyAction.EditSupplier -> state = state.copy(supplierDraft = action.draft)
            PartyAction.RefreshSuppliers -> refreshes++
            PartyAction.OpenAddSupplier -> opens++
            else -> error("Unexpected supplier action")
        }
    }

    @Test
    fun pullToRefreshPreservesSearchAndOffersOneAddAction() {
        setup(PartiesState(suppliersLoaded = true, supplierSearch = "Bamboo"))
        compose.onNodeWithText(app.getString(R.string.supplier_empty_desc)).assertDoesNotExist()
        compose.onNodeWithTag("suppliers-refresh").assertDoesNotExist()
        val add = compose.onNodeWithTag("add-supplier-button").assertIsDisplayed()
        compose.onNode(hasScrollToIndexAction()).performTouchInput { swipeDown() }
        compose.waitForIdle()
        assertEquals(1, refreshes)
        assertEquals("Bamboo", state.supplierSearch)
        add.performTouchInput { click() }
        compose.waitForIdle()
        assertEquals(1, opens)
    }

    @Test
    fun nonOwnerCannotOpenTheSupplierForm() {
        setup(owner = false)
        compose.onNodeWithTag("add-supplier-button").assertDoesNotExist()
        compose.onNodeWithText(app.getString(R.string.party_gst_title)).assertDoesNotExist()
    }

    @Test
    fun switchingFromLookupToUnregisteredClearsTheEnteredNumber() {
        setup()
        compose.onNodeWithText(app.getString(R.string.party_gst_registered)).performClick()
        compose.onNodeWithTag("party-lookup-gstin").performTextInput("29")
        compose.onNodeWithText(app.getString(R.string.back)).performClick()
        compose.onNodeWithText(app.getString(R.string.party_gst_unregistered)).performClick()
        compose.onNodeWithTag("supplier-name").assertIsDisplayed()
        assertEquals("", state.supplierDraft.lookupGstin)
        assertEquals(SupplierRegType.Unregistered, state.supplierDraft.registrationType)
    }

    @Test
    fun skipLookupUsesTheEnteredGstinWithoutFetchingOrSaving() {
        setup()
        compose.onNodeWithText(app.getString(R.string.party_gst_registered)).performClick()
        compose.onNodeWithTag("party-lookup-gstin").performTextInput("29AAACF7412K1Z")
        compose.onNodeWithTag("party-gst-manual").performScrollTo().performClick()
        compose.waitForIdle()
        val draft = state.supplierDraft
        assertEquals(PartyGstStep.Form, draft.step)
        assertEquals("29AAACF7412K1Z", draft.gstin)
        assertEquals("AAACF7412K", draft.pan)
        assertEquals("29", draft.stateCode)
        assertEquals(SupplierRegType.Choose, draft.registrationType)
    }

    @Test
    fun largeTextSeparatesTheBalanceFromTheAddAction() {
        val due = BigDecimal("18340.75")
        val supplier = SupplierDto("1", "Kaveri Wholesale Foods", isPreferred = true, balanceDue = due)
        setup(PartiesState(suppliersLoaded = true, suppliers = listOf(supplier)), scale = 2f)
        val amount = compose.onNodeWithText(formatPartyAmount(due)).assertIsDisplayed().fetchSemanticsNode()
        val add = compose.onNodeWithTag("add-supplier-button").fetchSemanticsNode()
        assertTrue(amount.boundsInRoot.bottom <= add.boundsInRoot.top)
    }
}
