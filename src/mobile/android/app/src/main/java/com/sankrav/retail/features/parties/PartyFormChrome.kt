package com.sankrav.retail.features.parties

import androidx.annotation.StringRes
import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.selection.toggleable
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.Checkbox
import androidx.compose.material3.CheckboxDefaults
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.ListItem
import androidx.compose.material3.ListItemDefaults
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.ModalBottomSheet
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Surface
import androidx.compose.material3.Switch
import androidx.compose.material3.SwitchDefaults
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.text.style.TextOverflow
import com.sankrav.retail.R
import com.sankrav.retail.core.GstStates
import com.sankrav.retail.core.ui.Heading
import com.sankrav.retail.core.ui.LocalBusy
import com.sankrav.retail.theme.DashboardType
import com.sankrav.retail.theme.LocalBrand
import com.sankrav.retail.theme.Scale

@Composable
internal fun PartyStepStrip(
    onStepTwo: Boolean,
    @StringRes stepTwoLabel: Int,
) {
    val colors = LocalBrand.current
    Column {
        Surface(color = colors.surface) {
            Row(
                modifier = Modifier.fillMaxWidth().padding(horizontal = Scale.field, vertical = Scale.sm),
                verticalAlignment = Alignment.CenterVertically,
                horizontalArrangement = Arrangement.spacedBy(Scale.sm),
            ) {
                StepPillItem(
                    done = onStepTwo,
                    active = !onStepTwo,
                    label = R.string.supplier_gst_title,
                    number = 1,
                )
                Box(Modifier.width(Scale.section).height(Scale.stroke).background(colors.borderStrong))
                StepPillItem(
                    done = false,
                    active = onStepTwo,
                    label = stepTwoLabel,
                    number = 2,
                )
            }
        }
        HorizontalDivider(color = colors.border)
    }
}

@Composable
private fun StepPillItem(
    done: Boolean,
    active: Boolean,
    @StringRes label: Int,
    number: Int,
) {
    val colors = LocalBrand.current
    val badgeBg =
        when {
            done -> colors.success
            active -> colors.primary
            else -> colors.surface2
        }
    val textColor =
        when {
            done -> colors.successFg
            active -> colors.primaryInk
            else -> colors.muted
        }
    Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(Scale.xs)) {
        Box(
            modifier = Modifier.size(Scale.icon).clip(Scale.pill).background(badgeBg),
            contentAlignment = Alignment.Center,
        ) {
            if (done) {
                Icon(painterResource(R.drawable.ic_check_circle), null, Modifier.size(Scale.swatch), colors.primaryFg)
            } else {
                Text(
                    text = number.toString(),
                    style = DashboardType.microStrong,
                    color = if (active) colors.primaryFg else colors.muted,
                )
            }
        }
        Text(
            text = stringResource(label),
            style = if (active || done) DashboardType.bodyStrong else DashboardType.body,
            color = textColor,
        )
    }
}

@Composable
internal fun PartyCardHeader(
    @StringRes title: Int,
    @StringRes actionLabel: Int? = null,
    onAction: (() -> Unit)? = null,
) {
    val colors = LocalBrand.current
    Row(
        modifier = Modifier.fillMaxWidth(),
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.spacedBy(Scale.sm),
    ) {
        Text(
            text = stringResource(title),
            modifier = Modifier.weight(1f),
            style = MaterialTheme.typography.titleSmall,
            color = colors.ink,
            maxLines = 1,
            overflow = TextOverflow.Ellipsis,
        )
        if (actionLabel != null && onAction != null) {
            TextButton(
                onClick = onAction,
                enabled = !LocalBusy.current,
                colors = ButtonDefaults.textButtonColors(contentColor = colors.primaryInk),
            ) {
                Text(stringResource(actionLabel), style = DashboardType.bodyStrong, maxLines = 1)
            }
        }
    }
}

@Composable
internal fun PartyCrossCheckRow(
    @StringRes label: Int,
    checked: Boolean,
    onToggle: () -> Unit,
) {
    val colors = LocalBrand.current
    Surface(
        modifier = Modifier.fillMaxWidth(),
        shape = Scale.corner,
        color = colors.surface2,
        border = BorderStroke(Scale.stroke, colors.border),
    ) {
        Row(
            modifier =
                Modifier
                    .fillMaxWidth()
                    .toggleable(checked, !LocalBusy.current, Role.Checkbox) { onToggle() }
                    .heightIn(min = Scale.target)
                    .padding(horizontal = Scale.field, vertical = Scale.sm),
            verticalAlignment = Alignment.CenterVertically,
            horizontalArrangement = Arrangement.spacedBy(Scale.sm),
        ) {
            Checkbox(
                checked = checked,
                onCheckedChange = null,
                colors = CheckboxDefaults.colors(checkedColor = colors.primary, checkmarkColor = colors.primaryFg),
            )
            Text(stringResource(label), style = MaterialTheme.typography.labelLarge, color = colors.ink)
        }
    }
}

@Composable
internal fun PartyToggleRow(
    @StringRes label: Int,
    checked: Boolean,
    onToggle: () -> Unit,
) {
    val colors = LocalBrand.current
    HorizontalDivider(color = colors.border)
    Row(
        modifier =
            Modifier
                .fillMaxWidth()
                .toggleable(checked, !LocalBusy.current, Role.Switch) { onToggle() }
                .heightIn(min = Scale.target)
                .padding(vertical = Scale.xs),
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.spacedBy(Scale.field),
    ) {
        Text(stringResource(label), modifier = Modifier.weight(1f), style = MaterialTheme.typography.labelLarge, color = colors.ink)
        Switch(
            checked = checked,
            onCheckedChange = null,
            colors =
                SwitchDefaults.colors(
                    checkedTrackColor = colors.primary,
                    checkedThumbColor = colors.primaryFg,
                ),
        )
    }
}

@Composable
internal fun PartyFooterBar(
    @StringRes submitLabel: Int,
    submitTag: String,
    submitting: Boolean,
    canSubmit: Boolean,
    onCancel: () -> Unit,
    onSubmit: () -> Unit,
) {
    val colors = LocalBrand.current
    val enabled = !submitting && !LocalBusy.current
    Column {
        HorizontalDivider(color = colors.border)
        Surface(color = colors.surface) {
            Row(
                modifier = Modifier.fillMaxWidth().padding(horizontal = Scale.field, vertical = Scale.sm),
                horizontalArrangement = Arrangement.SpaceBetween,
                verticalAlignment = Alignment.CenterVertically,
            ) {
                OutlinedButton(
                    onClick = onCancel,
                    enabled = enabled,
                    shape = Scale.corner,
                    border = BorderStroke(Scale.stroke, colors.borderStrong),
                    colors = ButtonDefaults.outlinedButtonColors(contentColor = colors.ink),
                    modifier = Modifier.heightIn(min = Scale.target),
                ) {
                    Text(stringResource(R.string.cancel), style = DashboardType.bodyStrong)
                }
                Button(
                    onClick = onSubmit,
                    enabled = enabled && canSubmit,
                    shape = Scale.corner,
                    colors = ButtonDefaults.buttonColors(containerColor = colors.primary, contentColor = colors.primaryFg),
                    modifier = Modifier.heightIn(min = Scale.target).testTag(submitTag),
                ) {
                    Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(Scale.sm)) {
                        Icon(painterResource(R.drawable.ic_check_circle), null, Modifier.size(Scale.iconSm))
                        Text(stringResource(submitLabel), style = DashboardType.bodyStrong)
                    }
                }
            }
        }
    }
}

@Composable
internal fun PartyFormHeader(
    @StringRes title: Int,
    @StringRes subtitle: Int,
    enabled: Boolean,
    onBack: () -> Unit,
) {
    val colors = LocalBrand.current
    Column {
        Surface(color = colors.surface) {
            Row(
                modifier = Modifier.fillMaxWidth().padding(horizontal = Scale.sm, vertical = Scale.sm),
                verticalAlignment = Alignment.CenterVertically,
                horizontalArrangement = Arrangement.spacedBy(Scale.sm),
            ) {
                IconButton(onClick = onBack, enabled = enabled, modifier = Modifier.size(Scale.target).testTag("party-back")) {
                    Icon(painterResource(R.drawable.ic_arrow_back), stringResource(R.string.back), tint = colors.ink)
                }
                Column(Modifier.weight(1f)) {
                    Heading(title)
                    Text(stringResource(subtitle), style = DashboardType.micro, color = colors.muted)
                }
            }
        }
        HorizontalDivider(color = colors.border)
    }
}

@OptIn(ExperimentalMaterial3Api::class)
@Composable
internal fun PartyStatePicker(
    @StringRes label: Int,
    code: String,
    @StringRes placeholder: Int,
    select: (String) -> Unit,
) {
    val colors = LocalBrand.current
    var open by rememberSaveable { mutableStateOf(false) }
    Text(stringResource(label), style = MaterialTheme.typography.labelLarge, color = colors.ink2)
    OutlinedButton(
        onClick = { open = true },
        modifier = Modifier.fillMaxWidth().heightIn(min = Scale.control).testTag("party-state-picker"),
        enabled = !LocalBusy.current,
        shape = Scale.corner,
        border = BorderStroke(Scale.stroke, colors.borderStrong),
    ) {
        Text(
            text = if (code.isEmpty()) stringResource(placeholder) else stateLabel(code),
            modifier = Modifier.weight(1f),
            color = if (code.isEmpty()) colors.muted else colors.ink,
        )
        Icon(painterResource(R.drawable.ic_chevron_right), null, Modifier.size(Scale.icon), colors.muted)
    }
    if (open) {
        ModalBottomSheet(
            onDismissRequest = { open = false },
            containerColor = colors.surface,
        ) {
            Column(Modifier.fillMaxWidth().padding(bottom = Scale.section)) {
                Text(
                    text = stringResource(label),
                    modifier = Modifier.padding(horizontal = Scale.field, vertical = Scale.sm),
                    style = MaterialTheme.typography.titleMedium,
                    color = colors.ink,
                )
                HorizontalDivider(color = colors.border)
                LazyColumn(Modifier.fillMaxWidth()) {
                    items(GstStates.all.keys.toList()) { stateCode ->
                        val selected = code == stateCode
                        ListItem(
                            onClick = {
                                select(stateCode)
                                open = false
                            },
                            trailingContent =
                                if (selected) {
                                    {
                                        Icon(
                                            painterResource(R.drawable.ic_check_circle),
                                            null,
                                            Modifier.size(Scale.icon),
                                            colors.primaryInk,
                                        )
                                    }
                                } else {
                                    null
                                },
                            colors =
                                ListItemDefaults.colors(
                                    containerColor = if (selected) colors.primarySoft else colors.surface,
                                ),
                        ) {
                            Text(
                                text = stateLabel(stateCode),
                                color = if (selected) colors.primaryInk else colors.ink,
                                style = if (selected) DashboardType.bodyStrong else DashboardType.body,
                            )
                        }
                    }
                }
            }
        }
    }
}

@Composable
internal fun PartyBadge(
    @StringRes label: Int,
    active: Boolean,
    primary: Boolean = false,
) {
    val colors = LocalBrand.current
    val bg =
        when {
            primary -> colors.primarySoft
            active -> colors.successBg
            else -> colors.surface2
        }
    val border =
        when {
            primary -> colors.primaryBorder
            active -> colors.successBorder
            else -> colors.border
        }
    val fg =
        when {
            primary -> colors.primaryInk
            active -> colors.successFg
            else -> colors.muted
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
