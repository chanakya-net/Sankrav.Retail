package com.sankrav.retail.core.ui

import androidx.annotation.DrawableRes
import androidx.annotation.StringRes
import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.selection.selectableGroup
import androidx.compose.foundation.selection.toggleable
import androidx.compose.material3.Button
import androidx.compose.material3.ButtonDefaults
import androidx.compose.material3.FilledTonalButton
import androidx.compose.material3.FilterChip
import androidx.compose.material3.FilterChipDefaults
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.RadioButton
import androidx.compose.material3.SegmentedButton
import androidx.compose.material3.SegmentedButtonDefaults
import androidx.compose.material3.SingleChoiceSegmentedButtonRow
import androidx.compose.material3.Surface
import androidx.compose.material3.Switch
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.staticCompositionLocalOf
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.rememberTextMeasurer
import com.sankrav.retail.R
import com.sankrav.retail.theme.LocalBrand
import com.sankrav.retail.theme.Scale

internal val LocalBusy = staticCompositionLocalOf { false }
internal val LocalThrottle = staticCompositionLocalOf { false }

internal enum class Style { Primary, Secondary, Outlined, Link }

internal enum class Tone { Error, Success, Warning, Info }

private const val SEGMENTED_MAX_FONT_SCALE = 1.25f

@Composable
internal fun Heading(
    @StringRes label: Int,
) {
    Text(
        text = stringResource(label),
        style = MaterialTheme.typography.headlineMedium,
        color = LocalBrand.current.ink,
        modifier = Modifier.semantics { heading() },
    )
}

@Composable
internal fun Action(
    @StringRes label: Int,
    style: Style = Style.Primary,
    enabled: Boolean = true,
    tag: String? = null,
    submit: Boolean = false,
    onClick: () -> Unit,
) {
    val colors = LocalBrand.current
    val caption = stringResource(label)
    val active = enabled && !LocalBusy.current && (!submit || !LocalThrottle.current)
    val modifier =
        Modifier
            .then(if (tag == null) Modifier else Modifier.testTag(tag))
            .fillMaxWidth()
            .heightIn(min = if (style == Style.Link) Scale.target else Scale.control)
    when (style) {
        Style.Primary -> {
            Button(
                onClick = onClick,
                modifier = modifier,
                enabled = active,
                shape = Scale.pill,
                colors = ButtonDefaults.buttonColors(containerColor = colors.primary, contentColor = colors.primaryFg),
            ) { Text(caption) }
        }

        Style.Secondary -> {
            FilledTonalButton(
                onClick = onClick,
                modifier = modifier,
                enabled = active,
                shape = Scale.pill,
                colors = ButtonDefaults.filledTonalButtonColors(containerColor = colors.primarySoft, contentColor = colors.primaryInk),
            ) { Text(caption) }
        }

        Style.Outlined -> {
            OutlinedButton(
                onClick = onClick,
                modifier = modifier,
                enabled = active,
                shape = Scale.pill,
                border = BorderStroke(Scale.stroke, colors.borderStrong),
                colors = ButtonDefaults.outlinedButtonColors(contentColor = colors.ink),
            ) { Text(caption) }
        }

        Style.Link -> {
            TextButton(
                onClick = onClick,
                modifier = modifier,
                enabled = active,
                shape = Scale.pill,
                colors = ButtonDefaults.textButtonColors(contentColor = colors.primaryInk),
            ) { Text(caption) }
        }
    }
}

@Composable
internal fun Option(
    caption: String,
    selected: Boolean,
    onClick: () -> Unit,
) {
    val colors = LocalBrand.current
    Surface(
        modifier = Modifier.fillMaxWidth(),
        shape = Scale.corner,
        color = if (selected) colors.primarySoft else colors.surface,
        contentColor = if (selected) colors.primaryInk else colors.ink,
        border = BorderStroke(if (selected) Scale.strokeStrong else Scale.stroke, if (selected) colors.primary else colors.border),
    ) {
        Row(
            modifier =
                Modifier
                    .fillMaxWidth()
                    .selectable(selected, !LocalBusy.current, Role.RadioButton, onClick = onClick)
                    .heightIn(min = Scale.control)
                    .padding(horizontal = Scale.field, vertical = Scale.sm),
            verticalAlignment = Alignment.CenterVertically,
            horizontalArrangement = Arrangement.spacedBy(Scale.field),
        ) {
            RadioButton(selected, onClick = null)
            Text(
                text = caption,
                style = MaterialTheme.typography.bodyLarge,
                color = if (selected) colors.primaryInk else colors.ink,
            )
        }
    }
}

@Composable
internal fun SegmentedChoice(
    options: List<String>,
    selectedIndex: Int,
    onSelect: (Int) -> Unit,
) {
    val colors = LocalBrand.current
    val density = LocalDensity.current
    val measurer = rememberTextMeasurer()
    val style = MaterialTheme.typography.labelLarge
    val longest = options.maxOfOrNull { measurer.measure(it, style, softWrap = false).size.width } ?: 0
    // Leave room for the selected icon and both insets in every segment, even before it is selected.
    val cell = with(density) { longest.toDp() } + Scale.iconLg + Scale.sm * 2
    BoxWithConstraints(Modifier.fillMaxWidth()) {
        if (options.size in 2..3 && density.fontScale <= SEGMENTED_MAX_FONT_SCALE && maxWidth >= cell * options.size) {
            SingleChoiceSegmentedButtonRow(
                modifier = Modifier.fillMaxWidth(),
                space = Scale.none,
            ) {
                options.forEachIndexed { index, label ->
                    val selected = index == selectedIndex
                    SegmentedButton(
                        selected = selected,
                        onClick = { onSelect(index) },
                        shape = SegmentedButtonDefaults.itemShape(index, options.size),
                        contentPadding = PaddingValues(horizontal = Scale.xs, vertical = Scale.sm),
                        enabled = !LocalBusy.current,
                        modifier = Modifier.heightIn(min = Scale.target),
                        colors =
                            SegmentedButtonDefaults.colors(
                                activeContainerColor = colors.primarySoft,
                                activeContentColor = colors.primaryInk,
                                activeBorderColor = colors.primary,
                                inactiveContainerColor = colors.surface,
                                inactiveContentColor = colors.ink,
                                inactiveBorderColor = colors.border,
                            ),
                    ) {
                        Text(label, style = style)
                    }
                }
            }
        } else {
            ChoiceChips(options, selectedIndex, onSelect)
        }
    }
}

@OptIn(ExperimentalLayoutApi::class)
@Composable
internal fun ChoiceChips(
    options: List<String>,
    selectedIndex: Int,
    onSelect: (Int) -> Unit,
) {
    val colors = LocalBrand.current
    val chipColors =
        FilterChipDefaults.filterChipColors(
            containerColor = colors.surface,
            labelColor = colors.ink,
            selectedContainerColor = colors.primarySoft,
            selectedLabelColor = colors.primaryInk,
            selectedLeadingIconColor = colors.primaryInk,
        )
    FlowRow(
        modifier = Modifier.fillMaxWidth().selectableGroup(),
        horizontalArrangement = Arrangement.spacedBy(Scale.sm),
        verticalArrangement = Arrangement.spacedBy(Scale.sm),
    ) {
        options.forEachIndexed { index, label ->
            val selected = index == selectedIndex
            FilterChip(
                modifier = Modifier.heightIn(min = Scale.target),
                selected = selected,
                onClick = { onSelect(index) },
                enabled = !LocalBusy.current,
                shape = Scale.pill,
                colors = chipColors,
                border =
                    FilterChipDefaults.filterChipBorder(
                        enabled = !LocalBusy.current,
                        selected = selected,
                        borderColor = colors.border,
                        selectedBorderColor = colors.primary,
                        borderWidth = Scale.stroke,
                        selectedBorderWidth = Scale.strokeStrong,
                    ),
                leadingIcon =
                    if (selected) {
                        { Icon(painterResource(R.drawable.ic_check_circle), null, Modifier.size(Scale.iconSm)) }
                    } else {
                        null
                    },
                label = { Text(label, style = MaterialTheme.typography.labelLarge) },
            )
        }
    }
}

@Composable
internal fun Confirm(
    @StringRes caption: Int,
    checked: Boolean,
    onClick: () -> Unit,
) {
    val colors = LocalBrand.current
    Surface(
        modifier = Modifier.fillMaxWidth(),
        shape = Scale.corner,
        color = if (checked) colors.primarySoft else colors.surface,
        contentColor = if (checked) colors.primaryInk else colors.ink,
        border = BorderStroke(if (checked) Scale.strokeStrong else Scale.stroke, if (checked) colors.primary else colors.border),
    ) {
        Row(
            modifier =
                Modifier
                    .fillMaxWidth()
                    .toggleable(checked, !LocalBusy.current, Role.Switch) { onClick() }
                    .heightIn(min = Scale.control)
                    .padding(horizontal = Scale.field, vertical = Scale.sm),
            verticalAlignment = Alignment.CenterVertically,
            horizontalArrangement = Arrangement.spacedBy(Scale.field),
        ) {
            Text(
                text = stringResource(caption),
                modifier = Modifier.weight(1f),
                style = MaterialTheme.typography.labelLarge,
                color = if (checked) colors.primaryInk else colors.ink,
            )
            Switch(checked = checked, onCheckedChange = null)
        }
    }
}

@Composable
internal fun Notice(
    @StringRes message: Int,
    tone: Tone = Tone.Info,
) {
    val colors = LocalBrand.current
    val style = noticeVisuals(tone, colors)
    Surface(
        modifier = Modifier.fillMaxWidth().semantics { liveRegion = LiveRegionMode.Polite },
        shape = Scale.corner,
        color = style.background,
        contentColor = style.ink,
        border = BorderStroke(Scale.stroke, style.border),
    ) {
        Row(
            modifier = Modifier.fillMaxWidth().padding(Scale.field),
            verticalAlignment = Alignment.Top,
            horizontalArrangement = Arrangement.spacedBy(Scale.sm),
        ) {
            Icon(
                painter = painterResource(style.icon),
                contentDescription = null,
                modifier = Modifier.padding(top = Scale.xs).size(Scale.icon),
                tint = style.accent,
            )
            Text(
                text = stringResource(message),
                style = MaterialTheme.typography.bodyMedium,
                color = style.ink,
                modifier = Modifier.weight(1f),
            )
        }
    }
}

private class NoticeVisuals(
    @param:DrawableRes val icon: Int,
    val background: androidx.compose.ui.graphics.Color,
    val border: androidx.compose.ui.graphics.Color,
    val accent: androidx.compose.ui.graphics.Color,
    val ink: androidx.compose.ui.graphics.Color,
)

private fun noticeVisuals(
    tone: Tone,
    colors: com.sankrav.retail.theme.WebColors,
): NoticeVisuals =
    when (tone) {
        Tone.Error -> NoticeVisuals(R.drawable.ic_error, colors.dangerBg, colors.dangerBorder, colors.danger, colors.dangerFg)
        Tone.Success -> NoticeVisuals(R.drawable.ic_check_circle, colors.successBg, colors.successBorder, colors.success, colors.successFg)
        Tone.Warning -> NoticeVisuals(R.drawable.ic_warning, colors.warnBg, colors.warnBorder, colors.warn, colors.warnFg)
        Tone.Info -> NoticeVisuals(R.drawable.ic_info, colors.infoBg, colors.infoBorder, colors.info, colors.infoFg)
    }

@Composable
internal fun Detail(
    @StringRes caption: Int,
    value: String,
) {
    if (value.isBlank()) return
    Column(verticalArrangement = Arrangement.spacedBy(Scale.xs)) {
        Text(stringResource(caption), color = LocalBrand.current.muted, style = MaterialTheme.typography.bodySmall)
        Text(value, color = LocalBrand.current.ink, style = MaterialTheme.typography.labelLarge)
    }
}

@Composable
internal fun FactList(items: List<Pair<Int, String>>) {
    val visible = items.filter { it.second.isNotBlank() }
    if (visible.isEmpty()) return
    val colors = LocalBrand.current
    Column(
        modifier = Modifier.fillMaxWidth(),
        verticalArrangement = Arrangement.spacedBy(Scale.sm),
    ) {
        visible.forEachIndexed { index, (caption, value) ->
            if (index > 0) HorizontalDivider(color = colors.border)
            Detail(caption, value)
        }
    }
}
