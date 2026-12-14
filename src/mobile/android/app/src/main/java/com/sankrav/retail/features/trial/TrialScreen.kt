package com.sankrav.retail.features.trial

import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.platform.LocalConfiguration
import androidx.compose.ui.res.stringResource
import com.sankrav.retail.R
import com.sankrav.retail.core.session.instant
import com.sankrav.retail.core.ui.Action
import com.sankrav.retail.core.ui.Confirm
import com.sankrav.retail.core.ui.Detail
import com.sankrav.retail.core.ui.FactList
import com.sankrav.retail.core.ui.Heading
import com.sankrav.retail.core.ui.Notice
import com.sankrav.retail.core.ui.Style
import com.sankrav.retail.core.ui.Tone
import com.sankrav.retail.theme.AdaptiveColumns
import com.sankrav.retail.theme.HeroCard
import com.sankrav.retail.theme.LocalBrand
import com.sankrav.retail.theme.SectionCard
import java.text.NumberFormat
import java.time.Instant
import java.time.ZoneId
import java.time.format.DateTimeFormatter
import java.time.format.FormatStyle

@Composable
internal fun TrialScreen(
    state: TrialState,
    send: (TrialAction) -> Unit,
) {
    when (state) {
        is TrialState.Offer -> Offer(state, send)
        else -> StatusCard(state, send)
    }
    val refresh = if (state == TrialState.Unknown) R.string.retry else R.string.affiliation_refresh
    Action(refresh, Style.Outlined, submit = true) { send(TrialAction.Refresh) }
}

@Composable
private fun StatusCard(
    state: TrialState,
    send: (TrialAction) -> Unit,
) {
    SectionCard {
        when (state) {
            is TrialState.Active -> {
                Notice(R.string.sub_state_active, Tone.Success)
                Detail(R.string.sub_valid_until, date(state.deadline))
            }

            TrialState.Unknown -> {
                Notice(R.string.trial_unknown, Tone.Warning)
            }

            TrialState.Pending -> {
                Notice(R.string.trial_pending)
            }

            TrialState.Retry -> {
                Notice(R.string.trial_unknown, Tone.Warning)
                Action(R.string.trial_retry, submit = true) { send(TrialAction.Retry) }
            }

            TrialState.Denied -> {
                Notice(R.string.access_denied, Tone.Warning)
            }

            TrialState.OwnerOnly -> {
                Notice(R.string.trial_owner, Tone.Warning)
            }

            TrialState.Unavailable -> {
                Notice(R.string.trial_unavailable, Tone.Warning)
            }

            is TrialState.Review -> {
                Heading(R.string.trial_review)
                if (state.reason != null) Notice(trialReason(state.reason), Tone.Warning)
            }

            TrialState.Loading -> {
                Text(stringResource(R.string.loading), style = MaterialTheme.typography.bodyLarge)
            }

            is TrialState.Offer -> {}
        }
    }
}

@Composable
private fun Offer(
    offer: TrialState.Offer,
    send: (TrialAction) -> Unit,
) {
    val preview = offer.preview
    val colors = LocalBrand.current
    val policy = preview.policy
    HeroCard {
        Heading(R.string.trial_title)
        if (policy != null) {
            Text(
                text = stringResource(R.string.trial_capabilities),
                style = MaterialTheme.typography.bodyLarge,
                color = colors.primaryInk,
            )
            Notice(R.string.trial_no_charge, Tone.Success)
        }
    }
    if (!preview.eligible) Notice(trialReason(preview.reason), Tone.Warning)
    if (policy == null) return
    if (policy.developmentFixture) Notice(R.string.trial_fixture, Tone.Warning)
    val format = NumberFormat.getIntegerInstance(LocalConfiguration.current.locales[0])
    val facts =
        buildList {
            add(R.string.trial_terms to "${policy.termsVersion} (${format.format(policy.policyRevision)})")
            add(R.string.trial_member_cap to "${format.format(preview.activeMembers)} / ${format.format(policy.memberCap)}")
            add(R.string.trial_account_cap to format.format(policy.accountTrialCap))
            if (preview.eligible) add(R.string.trial_end to date(preview.prospectiveEnd.instant()))
        }
    if (preview.eligible) {
        AdaptiveColumns(
            firstWeight = 0.56f,
            secondWeight = 0.44f,
            first = { SectionCard { FactList(facts) } },
            second = {
                SectionCard {
                    Confirm(R.string.trial_accept, offer.checked) { send(TrialAction.Toggle) }
                    Action(R.string.trial_start, enabled = offer.checked, tag = "start-trial", submit = true) {
                        send(TrialAction.Accept)
                    }
                }
            },
        )
    } else {
        SectionCard { FactList(facts) }
    }
}

@Composable
private fun date(instant: Instant): String =
    DateTimeFormatter
        .ofLocalizedDateTime(FormatStyle.MEDIUM)
        .withLocale(LocalConfiguration.current.locales[0])
        .withZone(ZoneId.of("Asia/Kolkata"))
        .format(instant)
