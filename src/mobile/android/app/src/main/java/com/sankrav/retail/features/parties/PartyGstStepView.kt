package com.sankrav.retail.features.parties

import androidx.annotation.DrawableRes
import androidx.annotation.StringRes
import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.selection.selectableGroup
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.Role
import com.sankrav.retail.R
import com.sankrav.retail.core.ui.Action
import com.sankrav.retail.core.ui.Heading
import com.sankrav.retail.core.ui.Input
import com.sankrav.retail.core.ui.LocalBusy
import com.sankrav.retail.core.ui.Notice
import com.sankrav.retail.core.ui.Style
import com.sankrav.retail.core.ui.Tone
import com.sankrav.retail.theme.DashboardType
import com.sankrav.retail.theme.LocalBrand
import com.sankrav.retail.theme.Scale
import com.sankrav.retail.theme.SectionCard

internal data class PartyGstStepProps(
    val step: PartyGstStep,
    val registeredChoice: Boolean?,
    val lookupGstin: String,
    val lookupExpired: Boolean,
    val submitting: Boolean,
)

internal data class PartyGstCallbacks(
    val onSelectChoice: (Boolean) -> Unit,
    val onContinueChoice: () -> Unit,
    val onBackToChoice: () -> Unit,
    val onEditGstin: (String) -> Unit,
    val onLookup: () -> Unit,
    val onSkipManual: () -> Unit,
    val onCancel: () -> Unit,
)

@Composable
internal fun PartyGstStartSection(
    props: PartyGstStepProps,
    errorRes: Int?,
    wideBody: Boolean,
    callbacks: PartyGstCallbacks,
) {
    val isChoice = props.step == PartyGstStep.Choice
    Column(Modifier.fillMaxSize()) {
        Column(
            modifier = Modifier.weight(1f).verticalScroll(rememberScrollState()).padding(Scale.field),
            verticalArrangement = Arrangement.spacedBy(Scale.field),
        ) {
            errorRes?.let { Notice(it, Tone.Error) }
            if (wideBody) {
                Row(
                    modifier = Modifier.fillMaxWidth(),
                    horizontalArrangement = Arrangement.spacedBy(Scale.hingeGap),
                    verticalAlignment = Alignment.Top,
                ) {
                    Column(Modifier.weight(1f)) {
                        if (isChoice) PartyGstChoiceCard(props, callbacks) else PartyGstLookupCard(props, callbacks)
                    }
                    Column(Modifier.weight(1f)) { PartyGstGuideCard(isChoice) }
                }
            } else {
                if (isChoice) PartyGstChoiceCard(props, callbacks) else PartyGstLookupCard(props, callbacks)
            }
        }
        PartyStepFooterBar(isChoice, props, callbacks)
    }
}

@Composable
private fun PartyGstChoiceCard(
    props: PartyGstStepProps,
    callbacks: PartyGstCallbacks,
) {
    SectionCard {
        Heading(R.string.party_gst_title)
        Text(stringResource(R.string.party_gst_hint), style = MaterialTheme.typography.bodyMedium, color = LocalBrand.current.muted)
        Column(Modifier.selectableGroup(), verticalArrangement = Arrangement.spacedBy(Scale.sm)) {
            GstChoiceTile(
                icon = R.drawable.ic_file_text,
                title = R.string.party_gst_registered,
                hint = R.string.party_gst_registered_hint,
                selected = props.registeredChoice == true,
            ) { callbacks.onSelectChoice(true) }
            GstChoiceTile(
                icon = R.drawable.ic_shop_settings,
                title = R.string.party_gst_unregistered,
                hint = R.string.party_gst_unregistered_hint,
                selected = props.registeredChoice == false,
            ) { callbacks.onSelectChoice(false) }
        }
    }
}

@Composable
private fun GstChoiceTile(
    @DrawableRes icon: Int,
    @StringRes title: Int,
    @StringRes hint: Int,
    selected: Boolean,
    onClick: () -> Unit,
) {
    val colors = LocalBrand.current
    Surface(
        modifier = Modifier.fillMaxWidth(),
        shape = Scale.corner,
        color = if (selected) colors.primarySoft else colors.surface,
        border = BorderStroke(if (selected) Scale.strokeStrong else Scale.stroke, if (selected) colors.primary else colors.border),
    ) {
        Row(
            modifier =
                Modifier
                    .fillMaxWidth()
                    .selectable(selected, !LocalBusy.current, Role.RadioButton, onClick = onClick)
                    .heightIn(min = Scale.control)
                    .padding(Scale.field),
            verticalAlignment = Alignment.CenterVertically,
            horizontalArrangement = Arrangement.spacedBy(Scale.field),
        ) {
            Box(
                modifier = Modifier.size(Scale.badge).clip(Scale.tile).background(if (selected) colors.primary else colors.primarySoft),
                contentAlignment = Alignment.Center,
            ) {
                Icon(painterResource(icon), null, Modifier.size(Scale.icon), if (selected) colors.primaryFg else colors.primaryInk)
            }
            Column(Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(Scale.xs)) {
                Text(stringResource(title), style = DashboardType.bodyStrong, color = if (selected) colors.primaryInk else colors.ink)
                Text(stringResource(hint), style = DashboardType.micro, color = colors.muted)
            }
            if (selected) {
                Icon(painterResource(R.drawable.ic_check_circle), null, Modifier.size(Scale.icon), colors.primaryInk)
            }
        }
    }
}

@Composable
private fun PartyGstLookupCard(
    props: PartyGstStepProps,
    callbacks: PartyGstCallbacks,
) {
    SectionCard {
        Heading(R.string.party_gst_lookup_title)
        Text(stringResource(R.string.party_gst_lookup_hint), style = MaterialTheme.typography.bodyMedium, color = LocalBrand.current.muted)
        if (props.lookupExpired) Notice(R.string.gst_expired, Tone.Warning)
        Input(R.string.gstin, props.lookupGstin, tag = "party-lookup-gstin") { value ->
            callbacks.onEditGstin(value.trim().uppercase())
        }
        Action(
            label = if (props.lookupExpired) R.string.gst_keep_manual else R.string.gst_manual,
            style = Style.Link,
            enabled = !props.submitting,
            tag = "party-gst-manual",
        ) { callbacks.onSkipManual() }
    }
}

@Composable
private fun PartyGstGuideCard(isChoice: Boolean) {
    val colors = LocalBrand.current
    SectionCard(tonal = true) {
        Text(
            text = stringResource(if (isChoice) R.string.party_gst_registered else R.string.supplier_gst_title),
            style = MaterialTheme.typography.titleSmall,
            color = colors.ink,
        )
        Text(stringResource(R.string.party_gst_lookup_hint), style = MaterialTheme.typography.bodyMedium, color = colors.ink2)
        Text(stringResource(R.string.party_gst_unregistered_hint), style = DashboardType.body, color = colors.muted)
    }
}

@Composable
private fun PartyStepFooterBar(
    isChoice: Boolean,
    props: PartyGstStepProps,
    callbacks: PartyGstCallbacks,
) {
    val colors = LocalBrand.current
    val secondaryLabel = if (isChoice) R.string.cancel else R.string.back
    val primaryLabel = if (isChoice) R.string.next else R.string.party_gst_find
    val primaryTag = if (isChoice) "party-gst-next" else "party-gst-find"
    val primaryEnabled = !props.submitting && !LocalBusy.current && (!isChoice || props.registeredChoice != null)
    Column {
        HorizontalDivider(color = colors.border)
        Surface(color = colors.surface) {
            Row(
                modifier = Modifier.fillMaxWidth().padding(horizontal = Scale.field, vertical = Scale.sm),
                horizontalArrangement = Arrangement.SpaceBetween,
                verticalAlignment = Alignment.CenterVertically,
            ) {
                OutlinedButton(
                    onClick = if (isChoice) callbacks.onCancel else callbacks.onBackToChoice,
                    enabled = !props.submitting && !LocalBusy.current,
                    shape = Scale.corner,
                    border = BorderStroke(Scale.stroke, colors.borderStrong),
                    colors = ButtonDefaults.outlinedButtonColors(contentColor = colors.ink),
                    modifier = Modifier.heightIn(min = Scale.target),
                ) { Text(stringResource(secondaryLabel), style = DashboardType.bodyStrong) }
                Button(
                    onClick = if (isChoice) callbacks.onContinueChoice else callbacks.onLookup,
                    enabled = primaryEnabled,
                    shape = Scale.corner,
                    colors = ButtonDefaults.buttonColors(containerColor = colors.primary, contentColor = colors.primaryFg),
                    modifier = Modifier.heightIn(min = Scale.target).testTag(primaryTag),
                ) { Text(stringResource(primaryLabel), style = DashboardType.bodyStrong) }
            }
        }
    }
}
