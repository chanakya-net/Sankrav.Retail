package com.sankrav.retail.theme

import androidx.annotation.StringRes
import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ColumnScope
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.sizeIn
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.layout.Layout
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.Dp
import com.sankrav.retail.R

private const val MULTI_COLUMN_MAX_FONT_SCALE = 1.35f

@Composable
internal fun SectionCard(
    modifier: Modifier = Modifier,
    @StringRes title: Int? = null,
    tonal: Boolean = false,
    content: @Composable ColumnScope.() -> Unit,
) {
    val colors = LocalBrand.current
    Surface(
        modifier = modifier.fillMaxWidth(),
        shape = Scale.card,
        color = if (tonal) colors.surface2 else colors.surface,
        contentColor = colors.ink,
        border = BorderStroke(Scale.stroke, colors.border),
    ) {
        Column(
            modifier = Modifier.fillMaxWidth().padding(Scale.gutter),
            verticalArrangement = Arrangement.spacedBy(Scale.field),
        ) {
            if (title != null) {
                Text(
                    text = stringResource(title),
                    style = MaterialTheme.typography.titleSmall,
                    color = colors.ink2,
                )
            }
            content()
        }
    }
}

@Composable
internal fun HeroCard(
    modifier: Modifier = Modifier,
    content: @Composable ColumnScope.() -> Unit,
) {
    val colors = LocalBrand.current
    Surface(
        modifier = modifier.fillMaxWidth(),
        shape = Scale.card,
        color = colors.primarySoft,
        contentColor = colors.primaryInk,
        border = BorderStroke(Scale.stroke, colors.primaryBorder),
    ) {
        Column(
            modifier = Modifier.fillMaxWidth().padding(Scale.gutter),
            verticalArrangement = Arrangement.spacedBy(Scale.field),
            content = content,
        )
    }
}

@Composable
internal fun DialogCard(
    modifier: Modifier = Modifier,
    content: @Composable ColumnScope.() -> Unit,
) {
    val colors = LocalBrand.current
    Surface(
        modifier = modifier.fillMaxWidth(),
        shape = Scale.dialog,
        color = colors.surface,
        contentColor = colors.ink,
        border = BorderStroke(Scale.stroke, colors.borderStrong),
    ) {
        Column(
            modifier = Modifier.fillMaxWidth().padding(Scale.section),
            verticalArrangement = Arrangement.spacedBy(Scale.gap),
            content = content,
        )
    }
}

@Composable
internal fun AdaptiveColumns(
    modifier: Modifier = Modifier,
    firstWeight: Float = 1f,
    secondWeight: Float = 1f,
    gap: Dp = Scale.gap,
    first: @Composable ColumnScope.() -> Unit,
    second: @Composable ColumnScope.() -> Unit,
) {
    val fontScale = LocalDensity.current.fontScale
    Layout(
        modifier = modifier.fillMaxWidth(),
        content = {
            Column(verticalArrangement = Arrangement.spacedBy(Scale.field), content = first)
            Column(verticalArrangement = Arrangement.spacedBy(Scale.field), content = second)
        },
    ) { measurables, constraints ->
        val maxWidth = constraints.maxWidth
        val wide = maxWidth >= Scale.twoColumnMin.roundToPx() && fontScale <= MULTI_COLUMN_MAX_FONT_SCALE
        if (wide && measurables.size == 2) {
            val gapPx = gap.roundToPx()
            val available = (maxWidth - gapPx).coerceAtLeast(0)
            val total = firstWeight + secondWeight
            val firstWidth = (available * (firstWeight / total)).toInt()
            val secondWidth = (available - firstWidth).coerceAtLeast(0)
            val left = measurables[0].measure(constraints.copy(minWidth = firstWidth, maxWidth = firstWidth))
            val right = measurables[1].measure(constraints.copy(minWidth = secondWidth, maxWidth = secondWidth))
            val height = maxOf(left.height, right.height)
            layout(maxWidth, height) {
                left.placeRelative(0, 0)
                right.placeRelative(firstWidth + gapPx, 0)
            }
        } else {
            val gapPx = Scale.field.roundToPx()
            val childConstraints = constraints.copy(minWidth = maxWidth, maxWidth = maxWidth)
            val placeables = measurables.map { it.measure(childConstraints) }
            val height = placeables.sumOf { it.height } + gapPx * (placeables.size - 1).coerceAtLeast(0)
            layout(maxWidth, height) {
                var y = 0
                placeables.forEach { placeable ->
                    placeable.placeRelative(0, y)
                    y += placeable.height + gapPx
                }
            }
        }
    }
}

@Composable
internal fun AdaptiveGrid(
    modifier: Modifier = Modifier,
    columns: Int = 2,
    content: @Composable () -> Unit,
) {
    val fontScale = LocalDensity.current.fontScale
    Layout(
        modifier = modifier.fillMaxWidth(),
        content = content,
    ) { measurables, constraints ->
        val maxWidth = constraints.maxWidth
        val wide = maxWidth >= Scale.twoColumnMin.roundToPx() && fontScale <= MULTI_COLUMN_MAX_FONT_SCALE
        val count = if (wide) columns.coerceAtLeast(1) else 1
        val hGap = Scale.field.roundToPx()
        val vGap = Scale.sm.roundToPx()
        val colWidth = ((maxWidth - hGap * (count - 1)) / count).coerceAtLeast(0)
        val itemConstraints = constraints.copy(minWidth = colWidth, maxWidth = colWidth)
        val placeables = measurables.map { it.measure(itemConstraints) }
        val rows = placeables.chunked(count)
        val rowHeights = rows.map { row -> row.maxOfOrNull { it.height } ?: 0 }
        val totalHeight = rowHeights.sum() + vGap * (rows.size - 1).coerceAtLeast(0)
        layout(maxWidth, totalHeight) {
            var y = 0
            rows.forEachIndexed { rowIndex, row ->
                row.forEachIndexed { colIndex, placeable ->
                    placeable.placeRelative(colIndex * (colWidth + hGap), y)
                }
                y += rowHeights[rowIndex] + vGap
            }
        }
    }
}

@Composable
internal fun StepProgressBar(
    current: Int,
    total: Int,
    modifier: Modifier = Modifier,
) {
    if (total <= 1) return
    val colors = LocalBrand.current
    Row(
        modifier = modifier.fillMaxWidth(),
        horizontalArrangement = Arrangement.spacedBy(Scale.xs),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        repeat(total) { index ->
            val filled = index <= current
            Box(
                modifier =
                    Modifier
                        .weight(1f)
                        .height(Scale.stepHeight)
                        .background(if (filled) colors.primary else colors.surface3, Scale.pill),
            )
        }
    }
}

@Composable
internal fun MonogramBadge(
    name: String,
    modifier: Modifier = Modifier,
) {
    val colors = LocalBrand.current
    val initials = extractInitials(name)
    val useIcon = initials.isEmpty() || LocalDensity.current.fontScale > MULTI_COLUMN_MAX_FONT_SCALE
    Surface(
        modifier = modifier.sizeIn(minWidth = Scale.badge, minHeight = Scale.badge),
        shape = Scale.pill,
        color = colors.primarySoft,
        contentColor = colors.primaryInk,
        border = BorderStroke(Scale.stroke, colors.primaryBorder),
    ) {
        Box(
            modifier = Modifier.padding(horizontal = Scale.xs),
            contentAlignment = Alignment.Center,
        ) {
            if (useIcon) {
                Icon(
                    painter = painterResource(R.drawable.ic_store),
                    contentDescription = null,
                    modifier = Modifier.size(Scale.icon),
                    tint = colors.primaryInk,
                )
            } else {
                Text(
                    text = initials,
                    style = MaterialTheme.typography.labelLarge,
                    color = colors.primaryInk,
                )
            }
        }
    }
}

private fun extractInitials(name: String): String {
    val words = name.trim().split(Regex("\\s+")).filter { it.isNotEmpty() }
    if (words.isEmpty()) return ""
    if (words.size == 1) return words[0].take(2).uppercase()
    return (words[0].take(1) + words[1].take(1)).uppercase()
}

@Composable
internal fun ColorSwatch(
    primary: Color,
    surface: Color,
    modifier: Modifier = Modifier,
) {
    val colors = LocalBrand.current
    Row(
        modifier = modifier,
        horizontalArrangement = Arrangement.spacedBy(Scale.xs),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Box(
            Modifier
                .size(Scale.swatch)
                .background(primary, Scale.pill)
                .border(Scale.stroke, colors.borderStrong, Scale.pill),
        )
        Box(
            Modifier
                .size(Scale.swatch)
                .background(surface, Scale.pill)
                .border(Scale.stroke, colors.borderStrong, Scale.pill),
        )
    }
}
