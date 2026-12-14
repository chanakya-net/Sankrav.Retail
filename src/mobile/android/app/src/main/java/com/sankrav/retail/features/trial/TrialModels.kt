package com.sankrav.retail.features.trial

import com.sankrav.retail.R
import com.sankrav.retail.core.api.ProtocolFailure
import com.sankrav.retail.core.session.instant
import com.sankrav.retail.core.session.requireId
import kotlinx.serialization.Serializable
import java.time.Instant
import java.util.UUID

@Serializable
internal class TrialPolicy(
    val policyId: String,
    val policyRevision: Int,
    val termsVersion: String,
    val memberCap: Int,
    val accountTrialCap: Int,
    val developmentFixture: Boolean,
) {
    fun validate() {
        policyId.requireId()
        if (policyRevision <= 0 || termsVersion.isBlank() || termsVersion.length > 80 ||
            termsVersion.any(Char::isISOControl) || memberCap < 1 || accountTrialCap < 1
        ) {
            throw ProtocolFailure()
        }
    }
}

@Serializable
internal class Preview(
    val shopId: String,
    val policy: TrialPolicy?,
    val eligible: Boolean,
    val reason: String?,
    val prospectiveEnd: String,
    val activeMembers: Int,
) {
    fun validate(shop: String) {
        if (shopId != shop || activeMembers < 1) throw ProtocolFailure()
        policy?.validate()
        if (eligible && (policy == null || reason != null || activeMembers > policy.memberCap)) throw ProtocolFailure()
        prospectiveEnd.instant()
    }
}

@Serializable
internal data class Consent(
    val policyId: String,
    val policyRevision: Int,
    val termsVersion: String,
    val operationKey: String,
    val termsAccepted: Boolean,
) {
    fun validate() {
        operationKey.requireId()
        policyId.requireId()
        if (!termsAccepted || policyRevision <= 0 || termsVersion.isBlank() || termsVersion.length > 80) throw ProtocolFailure()
    }

    companion object {
        fun accepted(policy: TrialPolicy) =
            Consent(policy.policyId, policy.policyRevision, policy.termsVersion, UUID.randomUUID().toString(), true)
    }

    fun matches(policy: TrialPolicy?) =
        policyId == policy?.policyId &&
            policyRevision == policy.policyRevision &&
            termsVersion == policy.termsVersion
}

internal enum class ReceiptState { Unconfirmed, Pending, Applied }

@Serializable
internal data class SavedConsent(
    val acceptance: Consent,
    val receipt: ReceiptState,
)

@Serializable
internal class Operation(
    val operationKey: String,
    val status: String,
    val reason: String?,
    val acceptedAt: String,
    val endsAt: String,
)

@Serializable
internal data class Subscription(
    val schemaVersion: Int,
    val shopId: String,
    val state: String,
    val evaluatedAt: String,
    val term: Term?,
    val entitlementSynchronization: String,
    val synchronization: Synchronization? = null,
) {
    @Serializable
    data class Term(
        val state: String,
        val basis: String?,
        val evidenceState: String,
        val startsAt: String,
        val paidThrough: String,
        val accessEndsAt: String? = null,
        val graceEndsAt: String? = null,
    ) {
        fun deadline(): Instant {
            val fallback = if (state == "Grace") graceEndsAt ?: paidThrough else paidThrough
            return (accessEndsAt ?: fallback).instant()
        }
    }

    @Serializable
    data class Synchronization(
        val state: String,
        val delivery: String,
        val savedAccountRevision: Long,
        val savedShopRevision: Long,
        val appliedAccountRevision: Long? = null,
        val appliedShopRevision: Long? = null,
        val lastSynchronizedAt: String? = null,
        val attention: String? = null,
    ) {
        fun acknowledged(): Boolean =
            state == "Applied" && delivery == "Acknowledged" && attention == null &&
                savedAccountRevision > 0 && savedShopRevision > 0 &&
                appliedAccountRevision != null && appliedAccountRevision >= savedAccountRevision &&
                appliedShopRevision != null && appliedShopRevision >= savedShopRevision &&
                lastSynchronizedAt?.instant() != null
    }

    fun trialDeadline(shop: String): Instant? = accessDeadline(shop, allowedBases = setOf("Trial"), allowGrace = false)

    fun activeAccessDeadline(shop: String): Instant? =
        accessDeadline(shop, allowedBases = setOf("Trial", "Paid", "Complimentary", "Temporary"), allowGrace = true)

    private fun accessDeadline(
        shop: String,
        allowedBases: Set<String>,
        allowGrace: Boolean,
    ): Instant? {
        if (schemaVersion != 1 || shopId != shop) throw ProtocolFailure()
        val stateAllowed = state == "Active" || (allowGrace && state == "Grace")
        val basis = term?.basis
        if (!stateAllowed || term == null || term.state != state || basis !in allowedBases) return null
        if (term.evidenceState != "Complete" || entitlementSynchronization != "Applied") return null
        if (synchronization?.acknowledged() != true) return null
        val now = evaluatedAt.instant()
        val end = term.deadline()
        return end.takeIf { term.startsAt.instant() <= now && now < end }
    }
}

internal sealed interface TrialState {
    data object Loading : TrialState

    data object Unknown : TrialState

    data object Denied : TrialState

    data object OwnerOnly : TrialState

    data object Unavailable : TrialState

    data object Retry : TrialState

    data object Pending : TrialState

    data class Offer(
        val preview: Preview,
        val checked: Boolean = false,
    ) : TrialState

    data class Review(
        val reason: String?,
    ) : TrialState

    data class Active(
        val deadline: Instant,
    ) : TrialState
}

internal enum class TrialAction {
    Toggle,
    Accept,
    Refresh,
    Retry,
}

internal fun trialReason(reason: String?): Int =
    when (reason) {
        "AffiliationRequired" -> R.string.trial_affiliation
        "AlreadyUsed" -> R.string.trial_used
        "PolicyChanged" -> R.string.trial_changed
        "PolicyUnavailable" -> R.string.trial_unavailable
        "MemberCap" -> R.string.trial_member_limit
        "AccountCap" -> R.string.trial_account_limit
        "ConsentOutsideWindow" -> R.string.trial_outside
        "CoverageExists" -> R.string.trial_covered
        else -> R.string.trial_ineligible
    }
