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
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.performTextInput
import androidx.compose.ui.test.performTextInputSelection
import androidx.compose.ui.text.TextRange
import androidx.compose.ui.unit.DpSize
import androidx.compose.ui.unit.dp
import com.sankrav.retail.features.parties.CustomerDraft
import com.sankrav.retail.features.parties.CustomersScreen
import com.sankrav.retail.features.parties.PartiesState
import com.sankrav.retail.features.parties.PartyAction
import com.sankrav.retail.features.parties.PartyGstStep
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
    fun customerRetainsCursorAcrossBothWidths() {
        setup(customer = true)
        verify("customer")
    }

    @Test
    fun supplierRetainsCursorAcrossBothWidths() {
        setup(customer = false)
        verify("supplier")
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
