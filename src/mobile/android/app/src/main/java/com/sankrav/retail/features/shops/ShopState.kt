package com.sankrav.retail.features.shops

import com.sankrav.retail.R
import com.sankrav.retail.core.session.Account
import com.sankrav.retail.core.session.Shop
import com.sankrav.retail.core.ui.Problem
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.buildJsonObject
import kotlinx.serialization.json.put

internal enum class ShopStep(
    val title: Int,
) {
    Picker(R.string.select_shop),
    Kind(R.string.gst_question),
    Lookup(R.string.gstin),
    Details(R.string.first_shop),
    Tax(R.string.gst_regime),
    Review(R.string.gst_review),
    Reconcile(R.string.shop_unknown),
    Support(R.string.shop_recovery),
}

internal enum class ShopPhase(
    val label: Int,
) {
    Registration(R.string.shop_registration),
    Business(R.string.shop_business),
    Invoicing(R.string.shop_tax),
    Review(R.string.gst_review),
}

internal val ShopStep.phase: ShopPhase?
    get() =
        when (this) {
            ShopStep.Kind, ShopStep.Lookup -> ShopPhase.Registration
            ShopStep.Details -> ShopPhase.Business
            ShopStep.Tax -> ShopPhase.Invoicing
            ShopStep.Review -> ShopPhase.Review
            ShopStep.Picker, ShopStep.Reconcile, ShopStep.Support -> null
        }

internal enum class Regime(
    val label: Int,
) {
    Regular(R.string.gst_regular),
    Composition(R.string.gst_composition),
    Unregistered(R.string.gst_unregistered),
}

internal enum class EInvoice(
    val label: Int,
) {
    BelowThreshold(R.string.einvoice_below),
    Exempt(R.string.einvoice_exempt),
    Required(R.string.einvoice_required),
}

@Serializable
internal data class ShopDraft(
    val name: String = "",
    val address: String = "",
    val city: String = "",
    val state: String = "",
    val stateCode: String = "",
    val pincode: String = "",
    val contact: String = "",
    val mobile: String = "",
    val gstin: String = "",
    val lookupId: String? = null,
    val status: String? = null,
    val regime: Regime? = null,
    val legalName: String = "",
    val eInvoice: EInvoice? = null,
    val series: String = "",
    val creditSeries: String = "",
) {
    val registered get() = regime != Regime.Unregistered

    fun validateDetails() {
        val mandatory = listOf(name, address, city, state, pincode)
        if (mandatory.any { it.isBlank() } || stateCode !in gstStates) throw Problem(R.string.validation_failed)
        if (name.length > 120 || address.length > 320 || city.length > 120 || state.length > 120 ||
            pincode.length > 16 || contact.length > 120 || mobile.length > 32
        ) {
            throw Problem(R.string.validation_failed)
        }
        if (registered && (!gstin.isRegistration() || gstin.take(2) != stateCode)) throw Problem(R.string.gst_invalid)
    }

    fun validateTax() {
        val code = series.trim().uppercase().ifEmpty { "A" }
        val credit = creditSeries.trim().uppercase().ifEmpty { "CN" }
        if (regime == null || (regime == Regime.Regular && eInvoice == null)) throw Problem(R.string.validation_failed)
        if (code == credit || !code.matches(seriesShape) || !credit.matches(seriesShape) || legalName.length > 200) {
            throw Problem(R.string.validation_failed)
        }
    }

    fun request(): JsonObject {
        validateDetails()
        validateTax()
        return buildJsonObject {
            put("name", name.trim())
            put("address", address.trim())
            put("city", city.trim())
            put("state", state.trim())
            put("pincode", pincode.trim())
            if (contact.isNotBlank()) put("contactPerson", contact.trim())
            if (mobile.isNotBlank()) put("mobileNumber", mobile.trim())
            if (registered) {
                put("gstNumber", gstin)
                lookupId?.let { put("gstLookupId", it) }
            }
            put("taxProfile", taxProfile())
        }
    }

    private fun taxProfile() =
        buildJsonObject {
            put("stateCode", stateCode)
            put("taxRegime", regime?.name)
            if (regime == Regime.Regular) put("eInvoiceStatus", eInvoice?.name)
            if (legalName.isNotBlank()) put("legalName", legalName.trim())
            if (series.isNotBlank()) put("invoiceSeriesCode", series.trim().uppercase())
            if (creditSeries.isNotBlank()) put("creditNoteSeriesCode", creditSeries.trim().uppercase())
        }

    companion object {
        private val seriesShape = Regex("[A-Z0-9]{1,4}")
    }
}

internal data class ShopState(
    val step: ShopStep = ShopStep.Kind,
    val draft: ShopDraft = ShopDraft(),
    val choices: List<Shop> = emptyList(),
    val expired: Boolean = false,
    val busyRefusal: Boolean = false,
) {
    fun chooseRegistration(registered: Boolean): ShopState {
        if (registered) {
            val saved = if (draft.registered) draft else ShopDraft()
            return ShopState(ShopStep.Lookup, saved)
        }
        val saved = if (draft.registered) ShopDraft(regime = Regime.Unregistered) else draft
        return ShopState(ShopStep.Details, saved)
    }

    fun previous(): ShopState =
        when (step) {
            ShopStep.Lookup -> copy(step = ShopStep.Kind)
            ShopStep.Details -> copy(step = if (draft.registered) ShopStep.Lookup else ShopStep.Kind)
            ShopStep.Tax -> copy(step = ShopStep.Details)
            ShopStep.Review -> copy(step = ShopStep.Tax)
            else -> this
        }

    fun next(): ShopState =
        when (step) {
            ShopStep.Details -> {
                draft.validateDetails()
                copy(step = ShopStep.Tax)
            }

            ShopStep.Tax -> {
                draft.validateTax()
                copy(step = ShopStep.Review)
            }

            else -> {
                this
            }
        }

    fun manual(): ShopState {
        if (!draft.gstin.isRegistration()) throw Problem(R.string.gst_invalid)
        val code = draft.gstin.take(2)
        val details =
            draft.copy(
                lookupId = null,
                status = null,
                stateCode = code,
                state = draft.state.ifBlank { gstStates.getValue(code) },
            )
        return ShopState(ShopStep.Details, details)
    }
}

internal sealed interface ShopAction {
    class Edit(
        val draft: ShopDraft,
    ) : ShopAction

    class Select(
        val id: String,
    ) : ShopAction

    data object Registered : ShopAction

    data object Unregistered : ShopAction

    data object Lookup : ShopAction

    data object Manual : ShopAction

    data object EditDetails : ShopAction

    data object Next : ShopAction

    data object Submit : ShopAction

    data object Refresh : ShopAction
}

internal sealed interface Destination {
    class Selected(
        val account: Account,
    ) : Destination

    class Setup(
        val state: ShopState,
    ) : Destination
}
