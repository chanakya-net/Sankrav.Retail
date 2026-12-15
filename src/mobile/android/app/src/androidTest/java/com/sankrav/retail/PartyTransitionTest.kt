package com.sankrav.retail

import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.compose.ui.test.DeviceConfigurationOverride
import androidx.compose.ui.test.ForcedSize
import androidx.compose.ui.test.assertIsNotEnabled
import androidx.compose.ui.test.assertTextEquals
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.compose.ui.test.onNodeWithTag
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.performTextInput
import androidx.compose.ui.test.performTextInputSelection
import androidx.compose.ui.text.TextRange
import androidx.compose.ui.unit.DpSize
import androidx.compose.ui.unit.dp
import androidx.test.platform.app.InstrumentationRegistry
import com.sankrav.retail.features.parties.CustomerDraft
import com.sankrav.retail.features.parties.CustomersScreen
import com.sankrav.retail.features.parties.PartiesState
import com.sankrav.retail.features.parties.PartyAction
import com.sankrav.retail.features.parties.PartyGstStep
import com.sankrav.retail.features.parties.PartyKind
import com.sankrav.retail.features.parties.SupplierDraft
import com.sankrav.retail.features.parties.SuppliersScreen
import com.sankrav.retail.theme.RetailTheme
import org.junit.Rule
import org.junit.Test

internal class PartyTransitionTest {
    @get:Rule
    val compose = createComposeRule()
    private var wide by mutableStateOf(false)
    private var state by mutableStateOf(PartiesState())

    private fun setup(customer: Boolean) {
        state =
            PartiesState(
                addingCustomer = customer,
                addingSupplier = !customer,
                customerDraft = CustomerDraft(step = PartyGstStep.Form),
                supplierDraft = SupplierDraft(step = PartyGstStep.Form),
            )
        compose.setContent {
            val size = if (wide) DpSize(960.dp, 840.dp) else DpSize(360.dp, 800.dp)
            DeviceConfigurationOverride(DeviceConfigurationOverride.ForcedSize(size)) {
                RetailTheme {
                    if (customer) {
                        CustomersScreen(state, true, true, wide, ::edit)
                    } else {
                        SuppliersScreen(state, true, wide, ::edit)
                    }
                }
            }
        }
        compose.waitForIdle()
    }

    private fun edit(action: PartyAction) {
        when (action) {
            is PartyAction.EditCustomer -> state = state.copy(customerDraft = action.draft)
            is PartyAction.EditSupplier -> state = state.copy(supplierDraft = action.draft)
            else -> error("Unexpected action during resize")
        }
    }

    @Test
    fun emptyRecoveryPageNeverClaimsAMatchAndOnlyAllowsReviewAtTheEnd() {
        setup(customer = true)
        val app = InstrumentationRegistry.getInstrumentation().targetContext
        compose.runOnIdle {
            state =
                PartiesState(
                    pending = PartyKind.Customer,
                    customersLoaded = true,
                    customerDraft = CustomerDraft(name = "Market", phoneNumber = "9000000001"),
                    customerSearch = "9000000001",
                    customerHasNext = true,
                )
        }
        compose.onNodeWithText(app.getString(R.string.party_found)).assertDoesNotExist()
        compose.onNodeWithText(app.getString(R.string.party_review_retry)).assertDoesNotExist()
        compose.runOnIdle {
            wide = true
            state = state.copy(customerHasNext = false, customerPage = 2)
        }
        compose.onNodeWithText(app.getString(R.string.party_review_retry)).assertExists()
        compose.onNodeWithText(app.getString(R.string.party_found)).assertDoesNotExist()
    }

    @Test
    fun customerRetainsCursorAcrossBothWidths() {
        setup(customer = true)
        verify("customer")
    }

    @Test
    fun supplierRetainsCursorAcrossBothWidths() {
        setup(customer = false)
        verify("supplier")
    }

    @Test
    fun changingRegistrationWithoutAGstinClearsBothPanAndItsDisplayedText() {
        setup(customer = false)
        val app = InstrumentationRegistry.getInstrumentation().targetContext
        compose.onNodeWithText(app.getString(R.string.supplier_gst_regular)).performScrollTo().performClick()
        val pan = compose.onNodeWithTag("supplier-pan")
        pan.performScrollTo().performTextInput("AAACF7412K")
        pan.assertTextEquals("AAACF7412K")
        compose.onNodeWithText(app.getString(R.string.supplier_gst_unregistered)).performScrollTo().performClick()
        compose.runOnIdle { check(state.supplierDraft.pan.isEmpty()) }
        pan.performScrollTo().assertTextEquals("")
    }

    private fun verify(kind: String) {
        val field = compose.onNodeWithTag("$kind-name")
        field.performScrollTo().performTextInput("sample")
        field.performTextInputSelection(TextRange(2))
        compose.runOnIdle { wide = true }
        field.performScrollTo().performTextInput("X")
        field.assertTextEquals("saXmple")
        compose.runOnIdle { wide = false }
        field.performScrollTo().performTextInput("Y")
        field.assertTextEquals("saXYmple")
        compose.runOnIdle { state = state.copy(writing = true, submitting = true) }
        compose.onNodeWithTag("party-back").assertIsNotEnabled()
        compose.onNodeWithTag("submit-$kind").assertIsNotEnabled()
    }
}
