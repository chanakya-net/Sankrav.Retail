package com.sankrav.retail.features.subscription

import androidx.annotation.StringRes
import com.sankrav.retail.R
import com.sankrav.retail.core.ui.Problem
import kotlinx.serialization.Serializable
import java.text.NumberFormat
import java.time.Duration
import java.time.Instant
import java.time.ZoneId
import java.time.format.DateTimeFormatter
import java.time.format.DateTimeParseException
import java.util.Locale

private val istZone: ZoneId = ZoneId.of("Asia/Kolkata")
private val istDateTimeFormatter: DateTimeFormatter get() = DateTimeFormatter.ofPattern("dd MMM yyyy, hh:mm a 'IST'", Locale.getDefault())
private val istDateFormatter: DateTimeFormatter get() = DateTimeFormatter.ofPattern("dd MMM yyyy", Locale.getDefault())

@Serializable
internal data class SubscriptionCommercialDto(
    val pricePaise: Long? = null,
    val currency: String? = null,
    val planVersionId: String? = null,
)

@Serializable
internal data class SubscriptionTermDto(
    val termId: String? = null,
    val state: String = "",
    val evidenceState: String = "",
    val basis: String? = null,
    val billingPeriod: String? = null,
    val timeZone: String? = null,
    val startsAt: String? = null,
    val paidThrough: String? = null,
    val graceEndsAt: String? = null,
    val accessEndsAt: String? = null,
    val nextDeadline: String? = null,
    val nextPeriodEndsAt: String? = null,
    val coverageMode: String? = null,
    val purchasedCapacity: Int? = null,
    val memberAllowance: Int? = null,
    val commercial: SubscriptionCommercialDto? = null,
)

@Serializable
internal data class SubscriptionSuspensionDto(
    val mode: String = "",
    val effectiveAt: String? = null,
    val customerExplanation: String? = null,
)

@Serializable
internal data class SubscriptionSyncDto(
    val state: String = "",
    val delivery: String = "",
    val savedAccountRevision: Long = 0,
    val savedShopRevision: Long = 0,
    val appliedAccountRevision: Long? = null,
    val appliedShopRevision: Long? = null,
    val lastSynchronizedAt: String? = null,
    val attention: String? = null,
)

@Serializable
internal data class ShopSubscriptionStatusDto(
    val schemaVersion: Int = 0,
    val shopId: String = "",
    val evaluatedAt: String = "",
    val state: String = "",
    val term: SubscriptionTermDto? = null,
    val accountId: String? = null,
    val closedAt: String? = null,
    val observeOnly: Boolean = false,
    val enforcedSuspensionMode: String? = null,
    val suspension: SubscriptionSuspensionDto? = null,
    val entitlementSynchronization: String = "",
    val synchronization: SubscriptionSyncDto? = null,
)

@Serializable
internal data class ShopTradingAuthorityDto(
    val schemaVersion: Int = 0,
    val shopId: String = "",
    val authorityVerifiedAt: String = "",
    val validUntil: String = "",
    val enforced: Boolean,
)

@Serializable
internal data class BillingAccountSummaryDto(
    val accountId: String = "",
    val name: String = "",
)

@Serializable
internal data class BillingAccountListDto(
    val accounts: List<BillingAccountSummaryDto> = emptyList(),
    val nextCursor: String? = null,
)

internal enum class SubscriptionTone { Success, Warning, Danger, Info, Neutral }

internal data class SubscriptionState(
    val loading: Boolean = false,
    val loaded: Boolean = false,
    val status: ShopSubscriptionStatusDto? = null,
    val authority: ShopTradingAuthorityDto? = null,
    @param:StringRes val authorityErrorRes: Int? = null,
    val billingAccountName: String? = null,
    val denialEnforced: Boolean? = null,
    val error: Problem? = null,
    val detailsExpanded: Boolean = false,
) {
    val needsAttention: Boolean
        get() =
            status?.state in setOf("Grace", "Expired", "Suspended", "PendingActivation", "NeedsReview", "EvidenceIncomplete") ||
                !status?.enforcedSuspensionMode.isNullOrBlank() ||
                !status?.closedAt.isNullOrBlank() ||
                status?.entitlementSynchronization in setOf("Pending", "NeedsReview") ||
                authorityErrorRes != null || error != null

    val isCritical: Boolean
        get() =
            status?.state in setOf("Expired", "Suspended", "NeedsReview") ||
                !status?.enforcedSuspensionMode.isNullOrBlank() || !status?.closedAt.isNullOrBlank() || denialEnforced == true
}

internal sealed interface SubscriptionAction {
    data object Refresh : SubscriptionAction

    data object ToggleDetails : SubscriptionAction
}

internal sealed interface SubscriptionLoadResult {
    data class Loaded(
        val status: ShopSubscriptionStatusDto,
        val authority: ShopTradingAuthorityDto?,
        @param:StringRes val authorityErrorRes: Int?,
        val billingAccountName: String?,
        val denialEnforced: Boolean? = null,
    ) : SubscriptionLoadResult

    data class Failed(
        val problem: Problem,
    ) : SubscriptionLoadResult

    data class Expired(
        val problem: Problem = Problem(R.string.session_expired),
    ) : SubscriptionLoadResult

    data object ScopeDropped : SubscriptionLoadResult
}

internal fun parseInstantOrNull(iso: String?): Instant? =
    try {
        if (iso.isNullOrBlank()) null else Instant.parse(iso)
    } catch (_: DateTimeParseException) {
        null
    }

internal fun formatIstDateTime(iso: String?): String = parseInstantOrNull(iso)?.atZone(istZone)?.format(istDateTimeFormatter).orEmpty()

internal fun formatIstDate(iso: String?): String = parseInstantOrNull(iso)?.atZone(istZone)?.format(istDateFormatter).orEmpty()

internal fun paidEndIso(term: SubscriptionTermDto?): String? = term?.paidThrough?.ifBlank { null } ?: term?.accessEndsAt?.ifBlank { null }

internal fun summaryEndIso(status: ShopSubscriptionStatusDto): String? =
    if (status.state == "Grace") {
        status.term?.graceEndsAt?.ifBlank { null } ?: status.term?.accessEndsAt?.ifBlank { null } ?: status.term?.paidThrough
    } else {
        paidEndIso(status.term)
    }

internal fun daysRemaining(
    status: ShopSubscriptionStatusDto,
    now: Instant,
): Long? {
    val end = parseInstantOrNull(summaryEndIso(status)) ?: return null
    val millis = Duration.between(now, end).toMillis()
    return if (millis <= 0L) 0L else (millis + 86_399_999L) / 86_400_000L
}

internal fun termProgressFraction(
    term: SubscriptionTermDto?,
    now: Instant,
): Float? {
    val start = parseInstantOrNull(term?.startsAt) ?: return null
    val end = parseInstantOrNull(paidEndIso(term)) ?: return null
    val total = Duration.between(start, end).toMillis()
    if (total <= 0L) return null
    val elapsed = Duration.between(start, now).toMillis().coerceIn(0L, total)
    return (elapsed.toFloat() / total.toFloat()).coerceIn(0.04f, 1f)
}

internal fun formatPaisePrice(commercial: SubscriptionCommercialDto?): String {
    val paise = commercial?.pricePaise ?: return ""
    val rupees = paise / 100L
    val remainder = paise % 100L
    val formatted = NumberFormat.getIntegerInstance(Locale.forLanguageTag("en-IN")).format(rupees)
    val isInr = commercial.currency.equals("INR", ignoreCase = true) || commercial.currency.isNullOrBlank()
    val prefix = if (isInr) "\u20B9" else "${commercial.currency} "
    return if (remainder == 0L) "$prefix$formatted" else "$prefix$formatted.${remainder.toString().padStart(2, '0')}"
}

internal fun subscriptionStateTone(state: String): SubscriptionTone =
    when (state) {
        "Active" -> SubscriptionTone.Success
        "Grace", "PendingActivation" -> SubscriptionTone.Warning
        "Expired", "Suspended" -> SubscriptionTone.Danger
        "Scheduled" -> SubscriptionTone.Info
        else -> SubscriptionTone.Neutral
    }

@StringRes
internal fun subscriptionStateLabel(state: String): Int =
    when (state) {
        "PendingActivation" -> R.string.sub_state_pending
        "Scheduled" -> R.string.sub_state_scheduled
        "Active" -> R.string.sub_state_active
        "Grace" -> R.string.sub_state_grace
        "Expired" -> R.string.sub_state_expired
        "Suspended" -> R.string.sub_state_suspended
        "EvidenceIncomplete" -> R.string.sub_state_incomplete
        else -> R.string.sub_state_review
    }

@StringRes
internal fun subscriptionBasisLabel(basis: String?): Int? =
    when (basis) {
        "Paid" -> R.string.sub_basis_paid
        "Trial" -> R.string.sub_basis_trial
        "Complimentary" -> R.string.sub_basis_complimentary
        "Temporary" -> R.string.sub_basis_temporary
        else -> null
    }

@StringRes
internal fun subscriptionSyncLabel(syncState: String): Int =
    when (syncState) {
        "Applied" -> R.string.sub_sync_applied
        "Pending" -> R.string.sub_sync_pending
        else -> R.string.sub_sync_review
    }

@StringRes
internal fun subscriptionHeadlineLabel(status: ShopSubscriptionStatusDto): Int =
    when (status.state) {
        "PendingActivation" -> R.string.sub_no_plan_heading
        "Expired" -> R.string.sub_expired_heading
        "Grace" -> R.string.sub_grace_heading
        "Suspended" -> R.string.sub_suspended_heading
        else -> subscriptionBasisLabel(status.term?.basis) ?: R.string.nav_subscription
    }

internal data class SubscriptionTimelineStep(
    @param:StringRes val heading: Int,
    @param:StringRes val body: Int,
    val active: Boolean = false,
)

internal fun subscriptionTimelineSteps(
    status: ShopSubscriptionStatusDto,
    isOwner: Boolean,
): List<SubscriptionTimelineStep> {
    if (!status.closedAt.isNullOrBlank() || !status.enforcedSuspensionMode.isNullOrBlank() || status.state == "Suspended") {
        return emptyList()
    }
    return when (status.state) {
        "Active" -> {
            val isTrial = status.term?.basis == "Trial"
            listOf(
                SubscriptionTimelineStep(R.string.sub_timeline_today, R.string.sub_state_active, active = true),
                SubscriptionTimelineStep(
                    R.string.sub_valid_until,
                    if (isTrial) R.string.sub_timeline_trial_by else R.string.sub_timeline_paid_by,
                ),
                SubscriptionTimelineStep(
                    R.string.sub_grace_ends,
                    if (isTrial) R.string.sub_timeline_trial_after else R.string.sub_timeline_paid_after,
                ),
            )
        }

        "Grace" -> {
            listOf(
                SubscriptionTimelineStep(R.string.sub_timeline_today, R.string.sub_timeline_grace_by, active = true),
                SubscriptionTimelineStep(R.string.sub_grace_ends, R.string.sub_timeline_grace_after),
            )
        }

        "Expired" -> {
            listOf(
                SubscriptionTimelineStep(R.string.sub_timeline_what_works, R.string.sub_timeline_expired_works, active = true),
                SubscriptionTimelineStep(
                    R.string.sub_timeline_next_step,
                    if (isOwner) R.string.sub_renew_web else R.string.sub_timeline_expired_member,
                ),
            )
        }

        else -> {
            listOf(
                SubscriptionTimelineStep(R.string.sub_timeline_today, R.string.sub_timeline_pending_today, active = true),
                SubscriptionTimelineStep(R.string.sub_timeline_what_works, R.string.sub_timeline_pending_works),
            )
        }
    }
}

internal fun isCurrentAuthority(
    authority: ShopTradingAuthorityDto,
    now: Instant,
): Boolean {
    val start = parseInstantOrNull(authority.authorityVerifiedAt) ?: return false
    val end = parseInstantOrNull(authority.validUntil) ?: return false
    return now >= start && now < end
}
