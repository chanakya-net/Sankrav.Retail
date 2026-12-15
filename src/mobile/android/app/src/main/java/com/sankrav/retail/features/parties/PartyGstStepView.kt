package com.sankrav.retail.features.parties

import androidx.annotation.DrawableRes
import androidx.annotation.StringRes
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Button
import androidx.compose.material3.ElevatedCard
import androidx.compose.material3.FilledTonalButton
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.ListItem
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import com.sankrav.retail.R
import com.sankrav.retail.core.ui.Action
import com.sankrav.retail.core.ui.Heading
import com.sankrav.retail.core.ui.Input
import com.sankrav.retail.core.ui.LocalBusy
import com.sankrav.retail.core.ui.Notice
import com.sankrav.retail.core.ui.Style
import com.sankrav.retail.core.ui.Tone
import com.sankrav.retail.theme.LocalBrand
import com.sankrav.retail.theme.Scale
import com.sankrav.retail.theme.SectionCard

internal data class PartyGstStepProps(
    val step: PartyGstStep,
    val lookupGstin: String,
    val lookupExpired: Boolean,
    val submitting: Boolean,
    val coolingDown: Boolean,
)

internal data class PartyGstCallbacks(
    val onChooseLookup: () -> Unit,
    val onChooseManual: () -> Unit,
    val onBackToChoice: () -> Unit,
    val onEditGstin: (String) -> Unit,
    val onLookup: () -> Unit,
    val onSkipManual: () -> Unit,
    val onCancel: () -> Unit,
)

@Composable
internal fun PartyGstStartSection(
    props: PartyGstStepProps,
    @StringRes errorRes: Int?,
    wideBody: Boolean,
    callbacks: PartyGstCallbacks,
) {
    val choosing = props.step == PartyGstStep.Choice
    val enabled = !props.submitting && !LocalBusy.current
    val limit = if (wideBody && choosing) Scale.expandedForm else Scale.form
    Column(Modifier.fillMaxSize(), horizontalAlignment = Alignment.CenterHorizontally) {
        Column(
            modifier =
                Modifier
                    .weight(1f)
                    .widthIn(max = limit)
                    .fillMaxWidth()
                    .verticalScroll(rememberScrollState())
                    .padding(Scale.gap),
            verticalArrangement = Arrangement.spacedBy(Scale.gap),
        ) {
            errorRes?.let { Notice(it, Tone.Error) }
            if (choosing) {
                Heading(R.string.party_gst_title)
                PartyGstChoices(enabled, callbacks)
            } else {
                PartyGstLookup(props.lookupGstin, props.lookupExpired, enabled, callbacks)
            }
        }
        HorizontalDivider(color = LocalBrand.current.border)
        Surface(color = LocalBrand.current.surface) {
            FlowRow(
                modifier = Modifier.fillMaxWidth().padding(horizontal = Scale.field, vertical = Scale.sm),
                horizontalArrangement = Arrangement.SpaceBetween,
                verticalArrangement = Arrangement.spacedBy(Scale.sm),
            ) {
                FilledTonalButton(
                    onClick = if (choosing) callbacks.onCancel else callbacks.onBackToChoice,
                    enabled = enabled,
                    modifier = Modifier.heightIn(min = Scale.target),
                ) { Text(stringResource(if (choosing) R.string.cancel else R.string.back)) }
                if (!choosing) {
                    Button(
                        onClick = callbacks.onLookup,
                        enabled = enabled && !props.coolingDown,
                        modifier = Modifier.heightIn(min = Scale.target).testTag("party-gst-find"),
                    ) { Text(stringResource(R.string.party_gst_find)) }
                }
            }
        }
    }
}

@Composable
private fun PartyGstChoices(
    enabled: Boolean,
    callbacks: PartyGstCallbacks,
) {
    PartyGstAction(
        R.string.party_gst_registered,
        R.string.party_gst_registered_hint,
        R.drawable.ic_file_check,
        enabled,
        callbacks.onChooseLookup,
    )
    PartyGstAction(
        R.string.party_gst_unregistered,
        R.string.party_gst_unregistered_hint,
        R.drawable.ic_clipboard_list,
        enabled,
        callbacks.onChooseManual,
    )
}

@Composable
private fun PartyGstAction(
    @StringRes title: Int,
    @StringRes hint: Int,
    @DrawableRes icon: Int,
    enabled: Boolean,
    onClick: () -> Unit,
) {
    ElevatedCard(onClick = onClick, enabled = enabled, modifier = Modifier.fillMaxWidth()) {
        ListItem(
            leadingContent = { Icon(painterResource(icon), null, tint = LocalBrand.current.primaryInk) },
            supportingContent = { Text(stringResource(hint)) },
            trailingContent = { Icon(painterResource(R.drawable.ic_chevron_right), null, Modifier.size(Scale.icon)) },
        ) {
            Text(stringResource(title), style = MaterialTheme.typography.titleSmall)
        }
    }
}

@Composable
private fun PartyGstLookup(
    lookupGstin: String,
    lookupExpired: Boolean,
    enabled: Boolean,
    callbacks: PartyGstCallbacks,
) {
    SectionCard {
        Heading(R.string.party_gst_lookup_title)
        Text(stringResource(R.string.party_gst_lookup_hint), style = MaterialTheme.typography.bodyMedium, color = LocalBrand.current.muted)
        if (lookupExpired) Notice(R.string.gst_expired, Tone.Warning)
        Input(R.string.gstin, lookupGstin, tag = "party-lookup-gstin") {
            callbacks.onEditGstin(it.trim().uppercase())
        }
        Action(
            label = if (lookupExpired) R.string.gst_keep_manual else R.string.gst_manual,
            style = Style.Outlined,
            enabled = enabled,
            tag = "party-gst-manual",
        ) { callbacks.onSkipManual() }
    }
}
