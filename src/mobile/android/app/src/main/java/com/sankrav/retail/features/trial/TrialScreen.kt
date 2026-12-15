package com.sankrav.retail.features.trial

import androidx.annotation.StringRes
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.selection.toggleable
import androidx.compose.material3.Checkbox
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalConfiguration
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.semantics
import com.sankrav.retail.R
import com.sankrav.retail.core.session.instant
import com.sankrav.retail.core.ui.Action
import com.sankrav.retail.core.ui.Detail
import com.sankrav.retail.core.ui.FactList
import com.sankrav.retail.core.ui.Heading
import com.sankrav.retail.core.ui.LocalBusy
import com.sankrav.retail.core.ui.Notice
import com.sankrav.retail.core.ui.Style
import com.sankrav.retail.core.ui.Tone
import com.sankrav.retail.theme.AdaptiveColumns
import com.sankrav.retail.theme.LocalBrand
import com.sankrav.retail.theme.Scale
import com.sankrav.retail.theme.SectionCard
import java.text.NumberFormat
import java.time.Instant
import java.time.ZoneId
import java.time.format.DateTimeFormatterBuilder
import java.time.format.FormatStyle
import java.time.format.TextStyle

@Composable
internal fun TrialScreen(
    state: TrialState,
    send: (TrialAction) -> Unit,
) {
    when (state) {
        is TrialState.Offer -> {
            Offer(state, send)
        }

        TrialState.Retry -> {
            Heading(R.string.trial_status)
            Notice(R.string.trial_unknown, Tone.Warning)
            Action(R.string.trial_retry, submit = true) { send(TrialAction.Retry) }
        }

        else -> {
            TrialStatus(state)
        }
    }
    val style =
        when (state) {
            is TrialState.Offer -> if (state.preview.eligible) Style.Link else Style.Outlined
            TrialState.Retry -> Style.Link
            TrialState.OwnerOnly, TrialState.Denied -> Style.Outlined
            else -> Style.Primary
        }
    Action(R.string.affiliation_refresh, style, submit = true) { send(TrialAction.Refresh) }
}

@Composable
private fun TrialStatus(state: TrialState) {
    when (state) {
        is TrialState.Review -> {
            Heading(R.string.trial_review)
            state.reason?.let { Notice(trialReason(it), Tone.Warning) }
        }

        is TrialState.Active -> {
            Notice(R.string.sub_state_active, Tone.Success)
            Detail(R.string.sub_valid_until, date(state.deadline))
        }

        TrialState.Pending -> {
            Heading(R.string.trial_pending)
            Text(stringResource(R.string.trial_check_hint), style = MaterialTheme.typography.bodyLarge, color = LocalBrand.current.ink2)
        }

        TrialState.Loading -> {
            Heading(R.string.loading)
        }

        TrialState.Unknown -> {
            if (LocalBusy.current) {
                Heading(R.string.trial_pending)
            } else {
                Blocked(R.string.trial_unconfirmed)
            }
        }

        TrialState.Denied -> {
            Blocked(R.string.access_denied)
        }

        TrialState.OwnerOnly -> {
            Blocked(R.string.trial_owner)
        }

        TrialState.Unavailable -> {
            Blocked(R.string.trial_unavailable)
        }

        TrialState.Retry, is TrialState.Offer -> {}
    }
}

@Composable
private fun Blocked(
    @StringRes reason: Int,
) {
    Heading(R.string.trial_status)
    Notice(reason, Tone.Warning)
}

@Composable
private fun Offer(
    offer: TrialState.Offer,
    send: (TrialAction) -> Unit,
) {
    val preview = offer.preview
    val policy = preview.policy
    if (preview.eligible && policy != null) {
        Heading(R.string.trial_title)
        Text(
            stringResource(R.string.trial_capabilities),
            style = MaterialTheme.typography.bodyLarge,
            color = LocalBrand.current.ink2,
        )
    } else {
        Blocked(trialReason(preview.reason))
    }
    if (policy == null) return
    if (policy.developmentFixture) Notice(R.string.trial_fixture, Tone.Warning)
    if (preview.eligible) {
        AdaptiveColumns(
            firstWeight = 0.56f,
            secondWeight = 0.44f,
            first = { PolicyDetails(preview, policy) },
            second = { TrialConsent(offer.checked, send) },
        )
    } else {
        PolicyDetails(preview, policy)
    }
}

@Composable
private fun PolicyDetails(
    preview: Preview,
    policy: TrialPolicy,
) {
    val format = NumberFormat.getIntegerInstance(LocalConfiguration.current.locales[0])
    val colors = LocalBrand.current
    SectionCard {
        if (preview.eligible) {
            Row(
                modifier = Modifier.semantics(mergeDescendants = true) {},
                horizontalArrangement = Arrangement.spacedBy(Scale.field),
                verticalAlignment = Alignment.CenterVertically,
            ) {
                Icon(painterResource(R.drawable.ic_clock), null, Modifier.size(Scale.iconLg), colors.primaryInk)
                Column(verticalArrangement = Arrangement.spacedBy(Scale.xs)) {
                    Text(stringResource(R.string.trial_end), color = colors.muted, style = MaterialTheme.typography.bodySmall)
                    Text(date(preview.prospectiveEnd.instant()), color = colors.ink, style = MaterialTheme.typography.titleMedium)
                }
            }
            HorizontalDivider(color = colors.border)
        }
        FactList(
            listOf(
                R.string.trial_member_cap to "${format.format(preview.activeMembers)} / ${format.format(policy.memberCap)}",
                R.string.trial_account_cap to format.format(policy.accountTrialCap),
                R.string.trial_terms to "${policy.termsVersion} (${format.format(policy.policyRevision)})",
            ),
        )
    }
}

@Composable
private fun TrialConsent(
    checked: Boolean,
    send: (TrialAction) -> Unit,
) {
    val enabled = !LocalBusy.current
    Text(stringResource(R.string.trial_no_charge), style = MaterialTheme.typography.bodyMedium, color = LocalBrand.current.ink2)
    Row(
        modifier =
            Modifier
                .fillMaxWidth()
                .toggleable(checked, enabled, Role.Checkbox) { send(TrialAction.Toggle) }
                .heightIn(min = Scale.target),
        horizontalArrangement = Arrangement.spacedBy(Scale.field),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Checkbox(checked = checked, onCheckedChange = null, enabled = enabled)
        Text(stringResource(R.string.trial_accept), style = MaterialTheme.typography.bodyLarge, color = LocalBrand.current.ink)
    }
    Action(R.string.trial_start, enabled = checked, tag = "start-trial", submit = true) { send(TrialAction.Accept) }
}

@Composable
private fun date(instant: Instant): String =
    DateTimeFormatterBuilder()
        .appendLocalized(FormatStyle.MEDIUM, FormatStyle.SHORT)
        .appendLiteral(' ')
        .appendZoneText(TextStyle.SHORT)
        .toFormatter(LocalConfiguration.current.locales[0])
        .withZone(ZoneId.of("Asia/Kolkata"))
        .format(instant)
