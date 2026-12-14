package com.sankrav.retail.features.dashboard

import androidx.annotation.StringRes
import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.DatePicker
import androidx.compose.material3.DatePickerDialog
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.material3.rememberDatePickerState
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.selected
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.style.TextOverflow
import com.sankrav.retail.R
import com.sankrav.retail.core.ui.Notice
import com.sankrav.retail.core.ui.Tone
import com.sankrav.retail.theme.DashboardType
import com.sankrav.retail.theme.LocalBrand
import com.sankrav.retail.theme.Scale
import java.time.Instant
import java.time.LocalDate
import java.time.ZoneOffset

@Composable
internal fun CompactPillToggle(
    options: List<String>,
    selectedIndex: Int,
    onSelect: (Int) -> Unit,
    modifier: Modifier = Modifier,
) {
    val colors = LocalBrand.current
    Row(
        modifier =
            modifier
                .clip(Scale.corner)
                .background(colors.surface2)
                .border(Scale.stroke, colors.border, Scale.corner)
                .padding(Scale.pillPad),
        horizontalArrangement = Arrangement.spacedBy(Scale.pillPad),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        options.forEachIndexed { index, label ->
            val isSelected = index == selectedIndex
            Box(
                modifier =
                    Modifier
                        .weight(1f)
                        .heightIn(min = Scale.segmentHeight)
                        .clip(Scale.chip)
                        .background(if (isSelected) colors.surface else colors.surface2)
                        .semantics { selected = isSelected }
                        .clickable(role = Role.Tab) { onSelect(index) }
                        .padding(horizontal = Scale.xs, vertical = Scale.xs),
                contentAlignment = Alignment.Center,
            ) {
                Text(
                    text = label,
                    style = if (isSelected) DashboardType.bodyStrong else DashboardType.label,
                    color = if (isSelected) colors.ink else colors.ink2,
                    maxLines = 1,
                    softWrap = false,
                    overflow = TextOverflow.Ellipsis,
                )
            }
        }
    }
}

@Composable
internal fun PeriodTogglePill(
    period: DashboardPeriod,
    onSelect: (DashboardPeriod) -> Unit,
    modifier: Modifier = Modifier,
) {
    val options =
        listOf(
            stringResource(R.string.dashboard_range_last7),
            stringResource(R.string.dashboard_range_last30),
            stringResource(R.string.dashboard_range_custom),
        )
    val selected =
        when (period) {
            DashboardPeriod.Last7 -> 0
            DashboardPeriod.Last30 -> 1
            DashboardPeriod.Custom -> 2
        }
    CompactPillToggle(
        options = options,
        selectedIndex = selected,
        onSelect = { index ->
            val next =
                when (index) {
                    0 -> DashboardPeriod.Last7
                    1 -> DashboardPeriod.Last30
                    else -> DashboardPeriod.Custom
                }
            onSelect(next)
        },
        modifier = modifier,
    )
}

@Composable
internal fun PeriodFilterBar(
    dashboard: DashboardState,
    showPeriodToggle: Boolean,
    onAction: (DashboardAction) -> Unit,
) {
    Column(verticalArrangement = Arrangement.spacedBy(Scale.sm)) {
        if (showPeriodToggle) {
            PeriodTogglePill(
                period = dashboard.period,
                onSelect = { onAction(DashboardAction.SelectPeriod(it)) },
                modifier = Modifier.fillMaxWidth(),
            )
        }
        if (dashboard.period == DashboardPeriod.Custom) {
            CustomDateRangeRow(dashboard, onAction)
        }
    }
}

@Composable
private fun CustomDateRangeRow(
    dashboard: DashboardState,
    onAction: (DashboardAction) -> Unit,
) {
    var pickingFrom by remember { mutableStateOf(false) }
    var pickingTo by remember { mutableStateOf(false) }
    val colors = LocalBrand.current
    Surface(
        modifier = Modifier.fillMaxWidth(),
        shape = Scale.tile,
        color = colors.surface,
        border = BorderStroke(Scale.stroke, colors.border),
    ) {
        Column(
            modifier = Modifier.fillMaxWidth().padding(Scale.tilePad),
            verticalArrangement = Arrangement.spacedBy(Scale.sm),
        ) {
            Row(
                modifier = Modifier.fillMaxWidth(),
                horizontalArrangement = Arrangement.spacedBy(Scale.sm),
            ) {
                DateFieldButton(
                    label = R.string.dashboard_range_from,
                    value = formatLocalDate(dashboard.customFrom),
                    modifier = Modifier.weight(1f).testTag("dashboard-from-date"),
                    onClick = { pickingFrom = true },
                )
                DateFieldButton(
                    label = R.string.dashboard_range_to,
                    value = formatLocalDate(dashboard.customTo),
                    modifier = Modifier.weight(1f).testTag("dashboard-to-date"),
                    onClick = { pickingTo = true },
                )
            }
            if (dashboard.customRangeTooLong) {
                Notice(R.string.dashboard_range_too_long, Tone.Warning)
            }
        }
    }
    if (pickingFrom) {
        DashboardDateDialog(
            initial = dashboard.customFrom,
            onDismiss = { pickingFrom = false },
            onConfirm = { picked ->
                pickingFrom = false
                onAction(DashboardAction.SelectCustomDates(picked, dashboard.customTo))
            },
        )
    }
    if (pickingTo) {
        DashboardDateDialog(
            initial = dashboard.customTo,
            onDismiss = { pickingTo = false },
            onConfirm = { picked ->
                pickingTo = false
                onAction(DashboardAction.SelectCustomDates(dashboard.customFrom, picked))
            },
        )
    }
}

@Composable
private fun DateFieldButton(
    @StringRes label: Int,
    value: String,
    modifier: Modifier,
    onClick: () -> Unit,
) {
    val colors = LocalBrand.current
    OutlinedButton(
        onClick = onClick,
        modifier = modifier.heightIn(min = Scale.target),
        shape = Scale.corner,
        border = BorderStroke(Scale.stroke, colors.borderStrong),
    ) {
        Column(
            modifier = Modifier.fillMaxWidth(),
            verticalArrangement = Arrangement.spacedBy(Scale.pillPad),
        ) {
            Text(stringResource(label), style = DashboardType.micro, color = colors.muted)
            Text(value, style = DashboardType.bodyStrong, color = colors.ink, maxLines = 1, overflow = TextOverflow.Ellipsis)
        }
    }
}

@OptIn(ExperimentalMaterial3Api::class)
@Composable
private fun DashboardDateDialog(
    initial: LocalDate?,
    onDismiss: () -> Unit,
    onConfirm: (LocalDate) -> Unit,
) {
    val initialMillis = initial?.atStartOfDay(ZoneOffset.UTC)?.toInstant()?.toEpochMilli()
    val pickerState = rememberDatePickerState(initialSelectedDateMillis = initialMillis)
    DatePickerDialog(
        onDismissRequest = onDismiss,
        confirmButton = {
            TextButton(
                onClick = {
                    val millis = pickerState.selectedDateMillis
                    if (millis != null) {
                        val date = Instant.ofEpochMilli(millis).atZone(ZoneOffset.UTC).toLocalDate()
                        onConfirm(date)
                    } else {
                        onDismiss()
                    }
                },
            ) {
                Text(stringResource(R.string.done))
            }
        },
        dismissButton = {
            TextButton(onClick = onDismiss) {
                Text(stringResource(R.string.cancel))
            }
        },
    ) {
        DatePicker(state = pickerState)
    }
}
