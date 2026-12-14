package com.sankrav.retail.features.shops

import com.sankrav.retail.R
import com.sankrav.retail.core.api.MerchantApi
import com.sankrav.retail.core.api.ProtocolFailure
import com.sankrav.retail.core.session.Account
import com.sankrav.retail.core.session.Sessions
import com.sankrav.retail.core.session.requireId
import com.sankrav.retail.core.ui.Problem
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.buildJsonObject
import kotlinx.serialization.json.put
import java.time.Clock

@Serializable
private data class RegistrationAddress(
    val full: String? = null,
    val city: String? = null,
    val district: String? = null,
    val state: String? = null,
    val pincode: String? = null,
)

@Serializable
private data class Registration(
    val gstin: String? = null,
    val lookupId: String? = null,
    val legalName: String? = null,
    val tradeName: String? = null,
    val status: String? = null,
    val taxpayerType: String? = null,
    val address: RegistrationAddress? = null,
    val retryAfterSeconds: Int? = null,
) {
    fun fill(draft: ShopDraft): ShopDraft {
        if (gstin != draft.gstin || lookupId == null) throw ProtocolFailure()
        val stateCode = draft.gstin.take(2)
        val name = tradeName.orEmpty().ifBlank { legalName.orEmpty() }.take(120)
        val taxpayer =
            if (status.equals("Active", ignoreCase = true)) {
                Regime.entries.firstOrNull { it != Regime.Unregistered && it.name.equals(taxpayerType, ignoreCase = true) }
            } else {
                null
            }
        return draft.copy(
            name = draft.name.ifBlank { name },
            legalName = draft.legalName.ifBlank { legalName.orEmpty().take(200) },
            stateCode = stateCode,
            state =
                draft.state.ifBlank {
                    address
                        ?.state
                        .orEmpty()
                        .ifBlank { gstStates.getValue(stateCode) }
                        .take(120)
                },
            address = draft.address.ifBlank { address?.full.orEmpty().take(320) },
            city = draft.city.ifBlank { (address?.city ?: address?.district).orEmpty().take(120) },
            pincode = draft.pincode.ifBlank { address?.pincode.orEmpty().take(16) },
            regime = draft.regime ?: taxpayer,
            lookupId = lookupId.requireId(),
            status = status,
        )
    }
}

internal class GstLookup(
    private val api: MerchantApi,
    private val sessions: Sessions,
    private val clock: Clock,
) {
    suspend fun retrieve(
        account: Account,
        draft: ShopDraft,
    ): ShopState {
        if (!draft.gstin.isRegistration()) throw Problem(R.string.gst_invalid)
        val body = buildJsonObject { put("gstin", draft.gstin) }
        val lookup = sessions.send(account) { api.post<Registration>("shops/gst-lookup", body, it) }
        lookup.retryAfterSeconds?.let {
            throw Problem(R.string.gst_unavailable, clock.instant().plusSeconds(it.coerceAtLeast(1).toLong()))
        }
        return ShopState(ShopStep.Details, lookup.fill(draft))
    }
}
