package com.sankrav.retail.features.parties

import androidx.annotation.StringRes
import com.sankrav.retail.R
import com.sankrav.retail.core.GstStates
import com.sankrav.retail.core.MoneyDecimal
import com.sankrav.retail.core.PartyTaxpayerKind
import com.sankrav.retail.core.classifyTaxpayerType
import com.sankrav.retail.core.isValidGstin
import com.sankrav.retail.core.isValidPan
import com.sankrav.retail.core.isValidPhone
import com.sankrav.retail.core.isValidUin
import com.sankrav.retail.core.parseCreditLimitPaise
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.JsonPrimitive
import kotlinx.serialization.json.buildJsonObject
import kotlinx.serialization.json.put
import java.math.BigDecimal
import java.text.NumberFormat
import java.util.Locale

internal const val MAX_CREDIT_TERMS_DAYS = 365
private const val MAX_NAME_LENGTH = 180
internal const val RUPEE_PREFIX = "\u20B9"

@Serializable
internal data class CustomerDto(
    val customerId: String = "",
    val name: String = "",
    val phoneNumber: String = "",
    val address: String? = null,
    val isActive: Boolean = true,
    val creditLimit: MoneyDecimal? = null,
    val outstandingDue: MoneyDecimal? = null,
    val gstin: String? = null,
    val uin: String? = null,
    val registrationType: String? = null,
    val stateCode: String? = null,
    val creditPolicyMode: String = "NoCredit",
    val creditTermsDays: Int? = null,
)

@Serializable
internal data class SupplierDto(
    val supplierId: String = "",
    val name: String = "",
    val contactPersonName: String? = null,
    val contactPersonPhone: String? = null,
    val address: String? = null,
    val city: String? = null,
    val stateCode: String? = null,
    val stateName: String? = null,
    val pin: String? = null,
    val isSystem: Boolean = false,
    val registrationType: String? = null,
    val gstin: String? = null,
    val pan: String? = null,
    val legalName: String? = null,
    val isActive: Boolean = true,
    val isPreferred: Boolean = false,
    val balanceDue: MoneyDecimal? = null,
)

@Serializable
internal data class PartyGstAddressDto(
    val full: String? = null,
    val city: String? = null,
    val district: String? = null,
    val state: String? = null,
    val pincode: String? = null,
)

@Serializable
internal data class PartyGstLookupDto(
    val gstin: String? = null,
    val lookupId: String? = null,
    val legalName: String? = null,
    val tradeName: String? = null,
    val status: String? = null,
    val taxpayerType: String? = null,
    val address: PartyGstAddressDto? = null,
    val retryAfterSeconds: Int? = null,
)

internal enum class PartyGstStep { Choice, Lookup, Form }

internal enum class CreditPolicyMode(
    val wire: String,
    @param:StringRes val label: Int,
    @param:StringRes val hint: Int,
) {
    NoCredit("NoCredit", R.string.customer_credit_no, R.string.customer_credit_no_hint),
    Enforced("Enforced", R.string.customer_credit_enforced, R.string.customer_credit_enforced_hint),
}

internal enum class CustomerRegType(
    val wire: String?,
    @param:StringRes val label: Int,
) {
    Auto(null, R.string.customer_gst_auto),
    Regular("Regular", R.string.supplier_gst_regular),
    Composition("Composition", R.string.supplier_gst_composition),
    Uin("Uin", R.string.supplier_gst_uin),
    Sez("Sez", R.string.supplier_gst_sez),
}

internal enum class SupplierRegType(
    val wire: String,
    @param:StringRes val label: Int,
) {
    Choose("", R.string.supplier_gst_type),
    Unregistered("Unregistered", R.string.supplier_gst_unregistered),
    Regular("Regular", R.string.supplier_gst_regular),
    Composition("Composition", R.string.supplier_gst_composition),
    Sez("Sez", R.string.supplier_gst_sez),
    Overseas("Overseas", R.string.supplier_gst_overseas),
    ;

    val requiresGstin: Boolean
        get() = this == Choose || this == Regular || this == Composition || this == Sez
}

@Serializable
internal data class CustomerDraft(
    val step: PartyGstStep = PartyGstStep.Choice,
    val registeredChoice: Boolean? = null,
    val lookupGstin: String = "",
    val lookupId: String? = null,
    val lookupStatus: String? = null,
    val lookupExpired: Boolean = false,
    val prefillVersion: Int = 0,
    val name: String = "",
    val phoneNumber: String = "",
    val address: String = "",
    val gstin: String = "",
    val registrationType: CustomerRegType = CustomerRegType.Auto,
    val stateCode: String = "",
    val supplierCity: String = "",
    val supplierPin: String = "",
    val creditPolicyMode: CreditPolicyMode = CreditPolicyMode.NoCredit,
    val creditLimit: String = "0",
    val creditTermsDays: String = "",
    val alsoAddAsSupplier: Boolean = false,
    val isActive: Boolean = true,
)

@Serializable
internal data class SupplierDraft(
    val step: PartyGstStep = PartyGstStep.Choice,
    val registeredChoice: Boolean? = null,
    val lookupGstin: String = "",
    val lookupId: String? = null,
    val lookupStatus: String? = null,
    val lookupExpired: Boolean = false,
    val prefillVersion: Int = 0,
    val name: String = "",
    val contactPersonName: String = "",
    val contactPersonPhone: String = "",
    val address: String = "",
    val city: String = "",
    val pin: String = "",
    val registrationType: SupplierRegType = SupplierRegType.Unregistered,
    val gstin: String = "",
    val stateCode: String = "",
    val pan: String = "",
    val legalName: String = "",
    val alsoAddAsCustomer: Boolean = false,
    val isActive: Boolean = true,
    val isPreferred: Boolean = false,
)

internal fun applyCustomerLookup(
    draft: CustomerDraft,
    lookup: PartyGstLookupDto,
): CustomerDraft {
    val gstin =
        lookup.gstin
            .orEmpty()
            .trim()
            .uppercase()
    val stateCode = gstin.take(2).takeIf { it in GstStates.all }.orEmpty()
    val tradeName =
        lookup.tradeName
            .orEmpty()
            .ifBlank { lookup.legalName.orEmpty() }
            .take(180)
    val regType =
        when (classifyTaxpayerType(lookup.taxpayerType)) {
            PartyTaxpayerKind.Composition -> CustomerRegType.Composition
            PartyTaxpayerKind.Sez -> CustomerRegType.Sez
            PartyTaxpayerKind.Regular -> CustomerRegType.Regular
        }
    return draft.copy(
        step = PartyGstStep.Form,
        lookupGstin = gstin,
        lookupId = lookup.lookupId,
        lookupStatus = lookup.status,
        lookupExpired = false,
        prefillVersion = draft.prefillVersion + 1,
        name = tradeName.ifBlank { draft.name },
        address =
            lookup.address
                ?.full
                .orEmpty()
                .take(320)
                .ifBlank { draft.address },
        gstin = gstin,
        registrationType = if (lookup.status.equals("Active", ignoreCase = true)) regType else CustomerRegType.Auto,
        stateCode = stateCode.ifBlank { draft.stateCode },
        supplierCity = (lookup.address?.city ?: lookup.address?.district).orEmpty().take(120).ifBlank { draft.supplierCity },
        supplierPin =
            lookup.address
                ?.pincode
                .orEmpty()
                .take(16)
                .ifBlank { draft.supplierPin },
    )
}

internal fun applySupplierLookup(
    draft: SupplierDraft,
    lookup: PartyGstLookupDto,
): SupplierDraft {
    val gstin =
        lookup.gstin
            .orEmpty()
            .trim()
            .uppercase()
    val stateCode = gstin.take(2).takeIf { it in GstStates.all }.orEmpty()
    val tradeName =
        lookup.tradeName
            .orEmpty()
            .ifBlank { lookup.legalName.orEmpty() }
            .take(180)
    val regType =
        when (classifyTaxpayerType(lookup.taxpayerType)) {
            PartyTaxpayerKind.Composition -> SupplierRegType.Composition
            PartyTaxpayerKind.Sez -> SupplierRegType.Sez
            PartyTaxpayerKind.Regular -> SupplierRegType.Regular
        }
    val derivedPan = if (gstin.length >= 12) gstin.substring(2, 12) else ""
    return draft.copy(
        step = PartyGstStep.Form,
        lookupGstin = gstin,
        lookupId = lookup.lookupId,
        lookupStatus = lookup.status,
        lookupExpired = false,
        prefillVersion = draft.prefillVersion + 1,
        name = tradeName.ifBlank { draft.name },
        legalName =
            lookup.legalName
                .orEmpty()
                .take(180)
                .ifBlank { draft.legalName },
        address =
            lookup.address
                ?.full
                .orEmpty()
                .take(320)
                .ifBlank { draft.address },
        city = (lookup.address?.city ?: lookup.address?.district).orEmpty().take(120).ifBlank { draft.city },
        pin =
            lookup.address
                ?.pincode
                .orEmpty()
                .take(16)
                .ifBlank { draft.pin },
        registrationType = if (lookup.status.equals("Active", ignoreCase = true)) regType else SupplierRegType.Choose,
        gstin = gstin,
        stateCode = stateCode.ifBlank { draft.stateCode },
        pan = derivedPan.ifBlank { draft.pan },
    )
}

@StringRes
internal fun validateCustomerDraft(
    draft: CustomerDraft,
    isOwner: Boolean,
    canManageCredit: Boolean,
): Int? {
    if (draft.name.trim().length !in 1..MAX_NAME_LENGTH) return R.string.validation_failed
    if (!draft.phoneNumber.isValidPhone() || draft.phoneNumber.trim().length > 32) return R.string.invalid_phone
    val gstError = validateCustomerTax(draft)
    if (gstError != null) return gstError
    val alsoSupplier = isOwner && draft.alsoAddAsSupplier && draft.registrationType != CustomerRegType.Uin
    if (alsoSupplier && !hasSupplierCrossFields(draft)) return R.string.validation_failed
    return if (canManageCredit && draft.creditPolicyMode == CreditPolicyMode.Enforced) validateCustomerCredit(draft) else null
}

@StringRes
private fun validateCustomerTax(draft: CustomerDraft): Int? {
    val gstin = draft.gstin.trim().uppercase()
    if (draft.registeredChoice == true && (gstin.isEmpty() || draft.registrationType == CustomerRegType.Auto)) return R.string.gst_invalid
    if (gstin.isEmpty()) return if (draft.registrationType == CustomerRegType.Auto) null else R.string.gst_invalid
    val valid = if (draft.registrationType == CustomerRegType.Uin) gstin.isValidUin() else gstin.isValidGstin()
    if (!valid) return R.string.gst_invalid
    if (draft.stateCode.isNotEmpty() && gstin.take(2) != draft.stateCode) return R.string.customer_gst_state_mismatch
    return null
}

private fun hasSupplierCrossFields(draft: CustomerDraft): Boolean {
    val hasState = draft.stateCode.isNotEmpty() || draft.gstin.trim().length >= 2
    return draft.address.trim().isNotEmpty() &&
        hasState &&
        draft.supplierCity.trim().isNotEmpty() &&
        draft.supplierPin.trim().isNotEmpty()
}

@StringRes
private fun validateCustomerCredit(draft: CustomerDraft): Int? {
    val paise = parseCreditLimitPaise(draft.creditLimit) ?: return R.string.validation_failed
    if (paise <= 0L) return R.string.customer_credit_enforced_err
    val termsRaw = draft.creditTermsDays.trim()
    if (termsRaw.isNotEmpty()) {
        val days = termsRaw.toIntOrNull() ?: return R.string.validation_failed
        if (days !in 0..MAX_CREDIT_TERMS_DAYS) return R.string.validation_failed
    }
    return null
}

internal fun buildAddCustomerJson(
    draft: CustomerDraft,
    isOwner: Boolean,
    canManageCredit: Boolean,
): JsonObject {
    val isUin = draft.registrationType == CustomerRegType.Uin
    val alsoSupplier = isOwner && draft.alsoAddAsSupplier && !isUin
    val enforced = canManageCredit && draft.creditPolicyMode == CreditPolicyMode.Enforced
    val paise = if (enforced) parseCreditLimitPaise(draft.creditLimit) ?: 0L else 0L
    val limitDecimal = BigDecimal.valueOf(paise, 2)
    return buildJsonObject {
        put("name", draft.name.trim())
        put("phoneNumber", draft.phoneNumber.trim())
        put("address", draft.address.trim().ifEmpty { null })
        put("isActive", draft.isActive)
        put("creditLimit", JsonPrimitive(limitDecimal))
        put("creditPolicyMode", if (canManageCredit) draft.creditPolicyMode.wire else CreditPolicyMode.NoCredit.wire)
        if (enforced) {
            draft.creditTermsDays
                .trim()
                .toIntOrNull()
                ?.let { put("creditTermsDays", it) }
        }
        putCustomerTaxFields(draft, isUin)
        if (alsoSupplier) {
            put("alsoAddAsSupplier", true)
            put("supplierCity", draft.supplierCity.trim())
            put("supplierPin", draft.supplierPin.trim())
        }
    }
}

private fun kotlinx.serialization.json.JsonObjectBuilder.putCustomerTaxFields(
    draft: CustomerDraft,
    isUin: Boolean,
) {
    val gstin = draft.gstin.trim().uppercase()
    val state = draft.stateCode.ifEmpty { if (gstin.length >= 2) gstin.take(2) else "" }
    put("gstin", if (isUin) null else gstin.ifEmpty { null })
    if (isUin && gstin.isNotEmpty()) put("uin", gstin)
    if (gstin.isNotEmpty()) draft.registrationType.wire?.let { put("registrationType", it) }
    put("stateCode", state.ifEmpty { null })
    if (!isUin && draft.lookupGstin == gstin && gstin.isNotEmpty()) draft.lookupId?.let { put("gstLookupId", it) }
}

@StringRes
internal fun validateSupplierDraft(draft: SupplierDraft): Int? {
    val basicValid =
        draft.name.trim().length in 1..MAX_NAME_LENGTH &&
            draft.address.trim().isNotEmpty() &&
            draft.city.trim().isNotEmpty() &&
            draft.pin.trim().isNotEmpty()
    if (!basicValid || draft.registrationType == SupplierRegType.Choose) return R.string.validation_failed
    val phone = draft.contactPersonPhone.trim()
    val alsoCustomer = draft.registrationType != SupplierRegType.Overseas && draft.alsoAddAsCustomer
    if (phone.isNotEmpty() && !phone.isValidPhone()) return R.string.invalid_phone
    if (alsoCustomer && phone.isEmpty()) return R.string.invalid_phone
    return validateSupplierTax(draft)
}

@StringRes
private fun validateSupplierTax(draft: SupplierDraft): Int? {
    val gstin = draft.gstin.trim().uppercase()
    if (draft.registrationType.requiresGstin) {
        if (!gstin.isValidGstin()) return R.string.gst_invalid
        if (draft.stateCode.isNotEmpty() && gstin.take(2) != draft.stateCode) return R.string.customer_gst_state_mismatch
    }
    if (draft.registrationType == SupplierRegType.Unregistered && draft.stateCode.isEmpty()) return R.string.validation_failed
    val pan = draft.pan.trim().uppercase()
    if (draft.registrationType != SupplierRegType.Overseas && pan.isNotEmpty()) {
        if (!pan.isValidPan()) return R.string.validation_failed
        if (draft.registrationType.requiresGstin && gstin.length >= 12 && pan != gstin.substring(2, 12)) {
            return R.string.validation_failed
        }
    }
    return null
}

internal fun buildAddSupplierJson(draft: SupplierDraft): JsonObject {
    val isOverseas = draft.registrationType == SupplierRegType.Overseas
    val gstin = if (draft.registrationType.requiresGstin) draft.gstin.trim().uppercase() else ""
    val state = if (isOverseas) "96" else draft.stateCode.ifEmpty { gstin.take(2) }
    val pan = if (isOverseas) "" else draft.pan.trim().uppercase()
    return buildJsonObject {
        put("name", draft.name.trim())
        put("contactPersonName", draft.contactPersonName.trim().ifEmpty { null })
        put("contactPersonPhone", draft.contactPersonPhone.trim().ifEmpty { null })
        put("address", draft.address.trim())
        put("city", draft.city.trim())
        put("pin", draft.pin.trim())
        put("registrationType", draft.registrationType.wire)
        put("gstin", gstin.ifEmpty { null })
        put("stateCode", state.ifEmpty { null })
        put("pan", pan.ifEmpty { null })
        put("legalName", draft.legalName.trim().ifEmpty { null })
        put("isActive", draft.isActive)
        put("isPreferred", draft.isPreferred)
        draft.lookupId?.takeIf { draft.lookupGstin == gstin && gstin.isNotEmpty() }?.let { put("gstLookupId", it) }
        if (!isOverseas && draft.alsoAddAsCustomer) put("alsoAddAsCustomer", true)
    }
}

internal fun formatPartyAmount(amount: BigDecimal?): String {
    if (amount == null) return "—"
    val format = NumberFormat.getCurrencyInstance(Locale.getDefault())
    format.currency = java.util.Currency.getInstance("INR")
    format.minimumFractionDigits = if (amount.stripTrailingZeros().scale() <= 0) 0 else 2
    format.maximumFractionDigits = 2
    return format.format(amount)
}

internal fun stateLabel(code: String?): String = if (code.isNullOrBlank()) "" else GstStates.all[code]?.let { "$it ($code)" } ?: code
