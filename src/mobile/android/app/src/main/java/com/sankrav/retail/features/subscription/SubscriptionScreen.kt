package com.sankrav.retail.features.subscription

import androidx.annotation.StringRes
import androidx.compose.animation.AnimatedVisibility
import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.material3.pulltorefresh.PullToRefreshBox
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.CustomAccessibilityAction
import androidx.compose.ui.semantics.customActions
import androidx.compose.ui.semantics.semantics
import com.sankrav.retail.R
import com.sankrav.retail.core.ui.Action
import com.sankrav.retail.core.ui.Detail
import com.sankrav.retail.core.ui.FactList
import com.sankrav.retail.core.ui.Heading
import com.sankrav.retail.core.ui.Notice
import com.sankrav.retail.core.ui.Style
import com.sankrav.retail.core.ui.Tone
import com.sankrav.retail.theme.AdaptiveGrid
import com.sankrav.retail.theme.DashboardType
import com.sankrav.retail.theme.LocalBrand
import com.sankrav.retail.theme.Scale
import com.sankrav.retail.theme.SectionCard
import kotlinx.coroutines.delay
import java.time.Duration
import java.time.Instant

@Composable
internal fun SubscriptionScreen(
    state: SubscriptionState,
    isOwner: Boolean,
    wideBody: Boolean,
    onAction: (SubscriptionAction) -> Unit,
) {
    val authority = state.authority
    LaunchedEffect(authority) {
        val end = parseInstantOrNull(authority?.validUntil) ?: return@LaunchedEffect
        val wait = Duration.between(Instant.now(), end).toMillis()
        if (wait > 0) {
            delay(wait)
            onAction(SubscriptionAction.Refresh)
        }
    }
    Column(Modifier.fillMaxSize()) {
        val status = state.status
        SubscriptionHeader(status)
        if (status == null) {
            if (state.loading) LinearProgressIndicator(Modifier.fillMaxWidth())
            EmptyOrErrorBody(state, onAction)
            return@Column
        }
        val refreshLabel = stringResource(R.string.sub_refresh)
        PullToRefreshBox(
            isRefreshing = state.loading,
            enabled = !state.loading,
            onRefresh = { onAction(SubscriptionAction.Refresh) },
            modifier =
                Modifier.fillMaxSize().testTag("subscription-content").semantics {
                    if (!state.loading) {
                        customActions =
                            listOf(
                                CustomAccessibilityAction(refreshLabel) {
                                    onAction(SubscriptionAction.Refresh)
                                    true
                                },
                            )
                    }
                },
        ) {
            if (wideBody) {
                WideSubscriptionBody(state, status, isOwner, onAction)
            } else {
                CompactSubscriptionBody(state, status, isOwner, onAction)
            }
        }
    }
}

@Composable
private fun SubscriptionHeader(status: ShopSubscriptionStatusDto?) {
    val colors = LocalBrand.current
    Column {
        Surface(color = colors.surface) {
            Row(
                modifier = Modifier.fillMaxWidth().padding(horizontal = Scale.field, vertical = Scale.sm),
                verticalAlignment = Alignment.CenterVertically,
                horizontalArrangement = Arrangement.spacedBy(Scale.sm),
            ) {
                Column(Modifier.weight(1f)) {
                    Heading(R.string.nav_subscription)
                    Text(stringResource(R.string.sub_shop_desc), style = DashboardType.micro, color = colors.muted)
                }
                if (status != null) {
                    StatusPill(subscriptionStateLabel(status.state), subscriptionStateTone(status.state))
                }
            }
        }
        HorizontalDivider(color = colors.border)
    }
}

@Composable
private fun EmptyOrErrorBody(
    state: SubscriptionState,
    onAction: (SubscriptionAction) -> Unit,
) {
    Column(
        modifier = Modifier.fillMaxSize().verticalScroll(rememberScrollState()).padding(Scale.field),
        verticalArrangement = Arrangement.spacedBy(Scale.field),
    ) {
        if (state.error != null) {
            Notice(state.error.messageId, Tone.Error)
            Action(R.string.sub_refresh, Style.Secondary) { onAction(SubscriptionAction.Refresh) }
        } else {
            SectionCard {
                Text(stringResource(R.string.loading), style = MaterialTheme.typography.bodyMedium, color = LocalBrand.current.muted)
            }
        }
    }
}

@Composable
private fun CompactSubscriptionBody(
    state: SubscriptionState,
    status: ShopSubscriptionStatusDto,
    isOwner: Boolean,
    onAction: (SubscriptionAction) -> Unit,
) {
    Column(
        modifier = Modifier.fillMaxSize().verticalScroll(rememberScrollState()).padding(Scale.field),
        verticalArrangement = Arrangement.spacedBy(Scale.field),
    ) {
        state.error?.let { Notice(it.messageId, Tone.Warning) }
        SuspensionSection(status)
        SummaryCard(status, state.billingAccountName, isOwner)
        TimelineCard(status, isOwner)
        TradingAuthorityCard(state)
        TermDatesCard(status)
        SyncDetailsCard(status, state.detailsExpanded) { onAction(SubscriptionAction.ToggleDetails) }
    }
}

@Composable
private fun WideSubscriptionBody(
    state: SubscriptionState,
    status: ShopSubscriptionStatusDto,
    isOwner: Boolean,
    onAction: (SubscriptionAction) -> Unit,
) {
    Column(Modifier.fillMaxSize().padding(Scale.field), verticalArrangement = Arrangement.spacedBy(Scale.field)) {
        state.error?.let { Notice(it.messageId, Tone.Warning) }
        SuspensionSection(status)
        Row(
            modifier = Modifier.fillMaxSize(),
            horizontalArrangement = Arrangement.spacedBy(Scale.hingeGap),
        ) {
            Column(
                modifier = Modifier.weight(1f).fillMaxHeight().verticalScroll(rememberScrollState()),
                verticalArrangement = Arrangement.spacedBy(Scale.field),
            ) {
                SummaryCard(status, state.billingAccountName, isOwner)
                TradingAuthorityCard(state)
            }
            Column(
                modifier = Modifier.weight(1f).fillMaxHeight().verticalScroll(rememberScrollState()),
                verticalArrangement = Arrangement.spacedBy(Scale.field),
            ) {
                TimelineCard(status, isOwner)
                TermDatesCard(status)
                SyncDetailsCard(status, state.detailsExpanded) { onAction(SubscriptionAction.ToggleDetails) }
            }
        }
    }
}

@Composable
private fun SuspensionSection(status: ShopSubscriptionStatusDto) {
    val enforcedMode = status.enforcedSuspensionMode?.ifBlank { null }
    if (enforcedMode != null) {
        val messageRes =
            if (enforcedMode.equals("Security", ignoreCase = true)) {
                R.string.sub_suspension_security
            } else {
                R.string.sub_suspension_trading
            }
        Notice(messageRes, Tone.Error)
    }
    val recorded = status.suspension ?: return
    val recordedMode = recorded.mode.ifBlank { return }
    val titleRes =
        if (recordedMode.equals("Security", ignoreCase = true)) {
            R.string.sub_suspension_saved_security
        } else {
            R.string.sub_suspension_saved_trading
        }
    SectionCard(title = titleRes) {
        recorded.customerExplanation?.ifBlank { null }?.let { explanation ->
            Text(explanation, style = DashboardType.body, color = LocalBrand.current.ink)
        }
        formatIstDateTime(recorded.effectiveAt).ifBlank { null }?.let { time ->
            Detail(R.string.sub_starts_at, time)
        }
    }
}

@OptIn(ExperimentalLayoutApi::class)
@Composable
private fun SummaryCard(
    status: ShopSubscriptionStatusDto,
    billingAccountName: String?,
    isOwner: Boolean,
) {
    val colors = LocalBrand.current
    val now = Instant.now()
    val progress = if (status.state == "Active") termProgressFraction(status.term, now) else null
    val remaining = if (status.state == "Active") daysRemaining(status, now) else null
    val endDate = formatIstDate(summaryEndIso(status))
    SectionCard {
        FlowRow(horizontalArrangement = Arrangement.spacedBy(Scale.sm), verticalArrangement = Arrangement.spacedBy(Scale.sm)) {
            StatusPill(subscriptionStateLabel(status.state), subscriptionStateTone(status.state))
            subscriptionBasisLabel(status.term?.basis)?.let { StatusPill(it, SubscriptionTone.Neutral) }
            StatusPill(
                if (status.observeOnly) R.string.sub_enforcement_observe else R.string.sub_enforcement_enforced,
                if (status.observeOnly) SubscriptionTone.Info else SubscriptionTone.Success,
            )
        }
        Text(stringResource(subscriptionHeadlineLabel(status)), style = MaterialTheme.typography.titleMedium, color = colors.ink)
        if (endDate.isNotBlank()) {
            Detail(R.string.sub_valid_until, endDate)
        }
        if (status.state == "PendingActivation") {
            Notice(if (isOwner) R.string.sub_renew_web else R.string.sub_no_plan_member, Tone.Info)
        }
        if (progress != null) {
            LinearProgressIndicator(
                progress = { progress },
                modifier = Modifier.fillMaxWidth().height(Scale.progressHeight).clip(Scale.pill),
                color = colors.primary,
                trackColor = colors.surface2,
                gapSize = Scale.none,
                drawStopIndicator = {},
            )
        }
        SummaryFactsRow(status, billingAccountName, isOwner, remaining)
    }
}

@Composable
private fun SummaryFactsRow(
    status: ShopSubscriptionStatusDto,
    billingAccountName: String?,
    isOwner: Boolean,
    remainingDays: Long?,
) {
    val notRecorded = stringResource(R.string.sub_not_recorded)
    val shops = status.term?.purchasedCapacity?.toString() ?: notRecorded
    val members = status.term?.memberAllowance?.toString() ?: notRecorded
    val thirdCaption = if (isOwner) R.string.billing_account else R.string.sub_valid_until
    val thirdValue =
        if (isOwner) {
            billingAccountName ?: notRecorded
        } else {
            formatIstDate(summaryEndIso(status)).ifBlank { notRecorded }
        }
    val fontScale = LocalDensity.current.fontScale
    HorizontalDivider(color = LocalBrand.current.border)
    BoxWithConstraints(Modifier.fillMaxWidth()) {
        val threeCols = maxWidth >= Scale.factsThreeColMin * fontScale.coerceAtLeast(1f)
        if (threeCols) {
            Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(Scale.field)) {
                Column(Modifier.weight(1f)) { Detail(R.string.sub_shops_covered, shops) }
                Column(Modifier.weight(1f)) { Detail(R.string.sub_members_allowed, members) }
                Column(Modifier.weight(1f)) { Detail(thirdCaption, thirdValue) }
            }
        } else {
            AdaptiveGrid(columns = 2) {
                Detail(R.string.sub_shops_covered, shops)
                Detail(R.string.sub_members_allowed, members)
                Detail(thirdCaption, thirdValue)
            }
        }
    }
    if (remainingDays != null && remainingDays > 0L) {
        Detail(R.string.sub_paid_through, formatIstDateTime(paidEndIso(status.term)))
    }
}

@Composable
private fun TimelineCard(
    status: ShopSubscriptionStatusDto,
    isOwner: Boolean,
) {
    val steps = subscriptionTimelineSteps(status, isOwner)
    if (steps.isEmpty()) return
    val colors = LocalBrand.current
    SectionCard(title = R.string.sub_timeline_heading) {
        steps.forEach { step ->
            Row(
                modifier = Modifier.fillMaxWidth(),
                horizontalArrangement = Arrangement.spacedBy(Scale.sm),
                verticalAlignment = Alignment.Top,
            ) {
                Box(
                    modifier =
                        Modifier
                            .padding(top = Scale.xs)
                            .size(Scale.timelineDot)
                            .clip(Scale.pill)
                            .background(if (step.active) colors.primary else colors.borderStrong),
                )
                Column(Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(Scale.xs)) {
                    Text(stringResource(step.heading), style = DashboardType.microStrong, color = colors.muted)
                    Text(stringResource(step.body), style = DashboardType.body, color = colors.ink)
                }
            }
        }
    }
}

@Composable
private fun TradingAuthorityCard(state: SubscriptionState) {
    SectionCard(title = R.string.sub_authority_heading) {
        Text(stringResource(R.string.sub_zone), style = DashboardType.micro, color = LocalBrand.current.muted)
        val authority = state.authority
        if (authority != null && isCurrentAuthority(authority, Instant.now())) {
            Notice(if (authority.enforced) R.string.sub_enforced else R.string.sub_observe_only, Tone.Success)
            Detail(R.string.sub_valid_until, formatIstDateTime(authority.validUntil))
        } else {
            Notice(state.authorityErrorRes ?: R.string.sub_authority_unavailable, Tone.Warning)
            if (state.denialEnforced == false) Notice(R.string.sub_observe_only)
        }
    }
}

@Composable
private fun TermDatesCard(status: ShopSubscriptionStatusDto) {
    val term = status.term
    val notRecorded = stringResource(R.string.sub_not_recorded)
    val endLabel =
        when (term?.basis) {
            "Trial" -> R.string.trial_deadline
            "Complimentary" -> R.string.sub_courtesy_ends
            else -> R.string.sub_paid_through
        }
    val grace = formatIstDateTime(term?.graceEndsAt).ifBlank { stringResource(R.string.sub_no_grace) }
    val price = formatPaisePrice(term?.commercial).ifBlank { notRecorded }
    SectionCard(title = R.string.sub_heading) {
        FactList(
            listOf(
                R.string.sub_starts_at to formatIstDateTime(term?.startsAt).ifBlank { notRecorded },
                endLabel to formatIstDateTime(paidEndIso(term)).ifBlank { notRecorded },
                R.string.sub_grace_ends to grace,
                R.string.sub_price to price,
                R.string.sub_timezone to stringResource(R.string.sub_zone),
            ),
        )
    }
}

@Composable
private fun SyncDetailsCard(
    status: ShopSubscriptionStatusDto,
    expanded: Boolean,
    onToggle: () -> Unit,
) {
    val colors = LocalBrand.current
    val syncState = status.synchronization?.state?.ifBlank { null } ?: status.entitlementSynchronization
    SectionCard {
        TextButton(onClick = onToggle, modifier = Modifier.fillMaxWidth()) {
            Text(
                text = stringResource(R.string.sub_sync_heading),
                modifier = Modifier.weight(1f),
                style = DashboardType.sectionTitle,
                color = colors.ink,
            )
            StatusPill(
                subscriptionSyncLabel(syncState),
                if (syncState == "Applied") SubscriptionTone.Success else SubscriptionTone.Warning,
            )
        }
        AnimatedVisibility(expanded) {
            val sync = status.synchronization
            val notRecorded = stringResource(R.string.sub_not_recorded)
            Column(Modifier.padding(top = Scale.sm), verticalArrangement = Arrangement.spacedBy(Scale.sm)) {
                HorizontalDivider(color = colors.border)
                FactList(
                    listOf(
                        R.string.sub_sync_delivery to (sync?.delivery?.ifBlank { null } ?: notRecorded),
                        R.string.sub_sync_last to formatIstDateTime(sync?.lastSynchronizedAt).ifBlank { notRecorded },
                    ),
                )
            }
        }
    }
}

@Composable
private fun StatusPill(
    @StringRes label: Int,
    tone: SubscriptionTone,
) {
    val colors = LocalBrand.current
    val bg =
        when (tone) {
            SubscriptionTone.Success -> colors.successBg
            SubscriptionTone.Warning -> colors.warnBg
            SubscriptionTone.Danger -> colors.dangerBg
            SubscriptionTone.Info -> colors.infoBg
            SubscriptionTone.Neutral -> colors.surface2
        }
    val border =
        when (tone) {
            SubscriptionTone.Success -> colors.successBorder
            SubscriptionTone.Warning -> colors.warnBorder
            SubscriptionTone.Danger -> colors.dangerBorder
            SubscriptionTone.Info -> colors.infoBorder
            SubscriptionTone.Neutral -> colors.border
        }
    val fg =
        when (tone) {
            SubscriptionTone.Success -> colors.successFg
            SubscriptionTone.Warning -> colors.warnFg
            SubscriptionTone.Danger -> colors.dangerFg
            SubscriptionTone.Info -> colors.infoFg
            SubscriptionTone.Neutral -> colors.ink2
        }
    Surface(shape = Scale.chip, color = bg, border = BorderStroke(Scale.stroke, border)) {
        Text(
            text = stringResource(label),
            modifier = Modifier.padding(horizontal = Scale.sm, vertical = Scale.xs),
            style = DashboardType.microStrong,
            color = fg,
        )
    }
}
