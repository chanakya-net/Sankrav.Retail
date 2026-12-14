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
private val istDateTimeFormatter: DateTimeFormatter = DateTimeFormatter.ofPattern("dd MMM yyyy, hh:mm a 'IST'", Locale.ENGLISH)
private val istDateFormatter: DateTimeFormatter = DateTimeFormatter.ofPattern("dd MMM yyyy", Locale.ENGLISH)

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
    val schemaVersion: Int = 1,
    val shopId: String = "",
    val evaluatedAt: String = "",
    val state: String = "PendingActivation",
    val term: SubscriptionTermDto? = null,
    val accountId: String? = null,
    val observeOnly: Boolean = false,
    val enforcedSuspensionMode: String? = null,
    val suspension: SubscriptionSuspensionDto? = null,
    val entitlementSynchronization: String = "",
    val synchronization: SubscriptionSyncDto? = null,
)

@Serializable
internal data class ShopTradingAuthorityDto(
    val schemaVersion: Int = 1,
    val shopId: String = "",
    val authorityVerifiedAt: String = "",
    val validUntil: String = "",
    val enforced: Boolean = false,
)

@Serializable
internal data class BillingAccountSummaryDto(
    val accountId: String = "",
    val name: String = "",
)

@Serializable
internal data class BillingAccountListDto(
    val items: List<BillingAccountSummaryDto> = emptyList(),
)

internal enum class SubscriptionTone { Success, Warning, Danger, Info, Neutral }

internal data class SubscriptionState(
    val loading: Boolean = false,
    val loaded: Boolean = false,
    val status: ShopSubscriptionStatusDto? = null,
    val authority: ShopTradingAuthorityDto? = null,
    @param:StringRes val authorityErrorRes: Int? = null,
    val billingAccountName: String? = null,
    val error: Problem? = null,
    val detailsExpanded: Boolean = false,
) {
    val needsAttention: Boolean
        get() = status?.state in setOf("Grace", "Expired", "Suspended", "PendingActivation", "NeedsReview", "EvidenceIncomplete")

    val isCritical: Boolean
        get() = status?.state in setOf("Expired", "Suspended")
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
    ) : SubscriptionLoadResult

    data class Failed(
        val problem: Problem,
    ) : SubscriptionLoadResult

    data object Expired : SubscriptionLoadResult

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

internal fun daysRemaining(
    status: ShopSubscriptionStatusDto,
    now: Instant,
): Long? {
    val end = parseInstantOrNull(status.term?.accessEndsAt ?: status.term?.paidThrough) ?: return null
    val hours = Duration.between(now, end).toHours()
    return if (hours <= 0L) 0L else (hours + 23L) / 24L
}

internal fun termProgressFraction(
    term: SubscriptionTermDto?,
    now: Instant,
): Float? {
    val start = parseInstantOrNull(term?.startsAt) ?: return null
    val end = parseInstantOrNull(term?.accessEndsAt ?: term?.paidThrough) ?: return null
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
