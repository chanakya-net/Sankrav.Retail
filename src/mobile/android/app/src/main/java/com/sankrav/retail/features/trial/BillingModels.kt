package com.sankrav.retail.features.trial

import com.sankrav.retail.R
import com.sankrav.retail.core.api.ProtocolFailure
import com.sankrav.retail.core.session.requireId
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.JsonElement
import java.util.UUID

@Serializable
internal class BillingAccount(
    val accountId: String,
    val name: String,
    val role: String,
) {
    fun validate() {
        accountId.requireId()
        if (name.isBlank() || role !in setOf("Owner", "Manager")) throw ProtocolFailure()
    }
}

@Serializable
internal class BillingPage(
    val accounts: List<BillingAccount>,
    val nextCursor: String? = null,
)

@Serializable
internal class LinkRequest(
    val accountId: String,
    val requestId: String,
    val shopId: String,
    val accountName: String,
    val term: JsonElement?,
) {
    fun validate(
        account: String,
        shop: String,
    ) {
        requestId.requireId()
        if (accountId != account || shopId != shop || accountName.isBlank() || term != null) throw ProtocolFailure()
    }
}

@Serializable
internal class OwnerConsent(
    val request: LinkRequest,
    val shopName: String,
    val ownerName: String,
    val status: String,
)

internal enum class LinkStep(
    val title: Int,
) {
    Choose(R.string.billing_choose),
    Create(R.string.billing_create),
    Request(R.string.affiliation_request),
    Read(R.string.affiliation_refresh),
    Grant(R.string.affiliation_waiting),
    Accept(R.string.affiliation_granted),
    Revoke(R.string.affiliation_revoke),
    Pending(R.string.affiliation_pending),
    Review(R.string.affiliation_review),
    Applied(R.string.affiliation_applied),
}

@Serializable
internal data class BillingDraft(
    val step: LinkStep,
    val name: String,
    val accountId: String? = null,
    val requestId: String? = null,
    val operationKey: String,
) {
    companion object {
        fun begin(
            step: LinkStep,
            name: String,
            accountId: String? = null,
            requestId: String? = null,
        ) = BillingDraft(step, name, accountId, requestId, UUID.randomUUID().toString())
    }

    fun transition(next: LinkStep) = if (next == step) this else copy(step = next, operationKey = UUID.randomUUID().toString())
}

internal data class BillingState(
    val draft: BillingDraft,
    val accounts: List<BillingAccount> = emptyList(),
    val consent: OwnerConsent? = null,
)

internal sealed interface BillingAction {
    class Name(
        val value: String,
    ) : BillingAction

    class Choose(
        val account: BillingAccount,
    ) : BillingAction

    data object Submit : BillingAction

    data object Revoke : BillingAction

    data object Refresh : BillingAction
}
