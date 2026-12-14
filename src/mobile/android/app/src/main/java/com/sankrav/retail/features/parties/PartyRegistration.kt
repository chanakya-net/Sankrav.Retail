package com.sankrav.retail.features.parties

import com.sankrav.retail.core.GstStates

private fun String.state() = take(2).takeIf { it in GstStates.all }.orEmpty()

private fun String.pan() = if (length >= 12) substring(2, 12) else ""

internal fun CustomerDraft.manual(): CustomerDraft {
    val number = if (registeredChoice == true) lookupGstin.trim().uppercase() else ""
    return copy(
        step = PartyGstStep.Form,
        gstin = number,
        lookupId = null,
        lookupStatus = null,
        lookupExpired = false,
        registrationType = if (number.isNotEmpty() && number == gstin) registrationType else CustomerRegType.Auto,
        stateCode = number.state(),
    )
}

internal fun SupplierDraft.manual(): SupplierDraft {
    val number = if (registeredChoice == true) lookupGstin.trim().uppercase() else ""
    return copy(
        step = PartyGstStep.Form,
        gstin = number,
        lookupId = null,
        lookupStatus = null,
        lookupExpired = false,
        registrationType = if (registeredChoice == true) SupplierRegType.Choose else SupplierRegType.Unregistered,
        stateCode = number.state(),
        pan = number.pan(),
    )
}

internal fun CustomerDraft.withTaxNumber(raw: String): CustomerDraft {
    val number = raw.trim().uppercase()
    if (number == gstin) return this
    return copy(
        gstin = number,
        stateCode = if (stateCode.isEmpty() || stateCode == gstin.state()) number.state() else stateCode,
        lookupId = null,
        lookupStatus = null,
        lookupExpired = false,
    )
}

internal fun SupplierDraft.withTaxNumber(raw: String): SupplierDraft {
    val number = raw.trim().uppercase()
    if (number == gstin) return this
    return copy(
        gstin = number,
        stateCode = if (stateCode.isEmpty() || stateCode == gstin.state()) number.state() else stateCode,
        pan = if (pan.isEmpty() || pan == gstin.pan()) number.pan() else pan,
        lookupId = null,
        lookupStatus = null,
        lookupExpired = false,
    )
}

internal fun SupplierDraft.withType(type: SupplierRegType): SupplierDraft {
    if (type == registrationType) return this
    val base = copy(registrationType = type, lookupId = null, lookupStatus = null, lookupExpired = false)
    val domestic = if (stateCode == "96") "" else stateCode
    return when (type) {
        SupplierRegType.Overseas -> base.copy(gstin = "", pan = "", stateCode = "96", alsoAddAsCustomer = false)
        SupplierRegType.Unregistered -> base.copy(gstin = "", pan = "", stateCode = domestic)
        else -> base.copy(stateCode = domestic)
    }
}
