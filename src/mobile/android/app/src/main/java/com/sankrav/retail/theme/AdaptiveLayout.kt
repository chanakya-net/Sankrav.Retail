package com.sankrav.retail.theme

import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.DpRect
import androidx.compose.ui.unit.DpSize
import androidx.window.core.layout.WindowSizeClass
import androidx.window.core.layout.computeWindowSizeClass

internal data class Fold(
    val bounds: DpRect,
    val vertical: Boolean,
)

internal data class PaneLayout(
    val form: DpRect,
    val companion: DpRect? = null,
)

internal fun arrange(
    size: DpSize,
    fold: Fold?,
    fontScale: Float,
): PaneLayout {
    val width = size.width
    val height = size.height
    val all = DpRect(Scale.none, Scale.none, width, height)
    if (fold != null) return separate(all, fold)
    val sizeClass = WindowSizeClass.BREAKPOINTS_V2.computeWindowSizeClass(width.value, height.value)
    val expanded = sizeClass.isWidthAtLeastBreakpoint(WindowSizeClass.WIDTH_DP_EXPANDED_LOWER_BOUND)
    if (!expanded || height < Scale.short || fontScale > 1.65f) return PaneLayout(all)
    val split = minOf(width * 0.24f, Scale.railWidth)
    val first = DpRect(Scale.none, Scale.none, split, height)
    val second = DpRect(split, Scale.none, width, height)
    return PaneLayout(second, first)
}

private fun separate(
    all: DpRect,
    fold: Fold,
): PaneLayout {
    val bounds = fold.bounds
    if (fold.vertical) {
        val start = (bounds.left - Scale.sm).coerceIn(all.left, all.right)
        val end = (bounds.right + Scale.sm).coerceIn(all.left, all.right)
        val left = DpRect(all.left, all.top, start, all.bottom)
        val right = DpRect(end, all.top, all.right, all.bottom)
        return selectPanels(left, right, start, all.right - end)
    }
    val top = (bounds.top - Scale.sm).coerceIn(all.top, all.bottom)
    val bottom = (bounds.bottom + Scale.sm).coerceIn(all.top, all.bottom)
    val above = DpRect(all.left, all.top, all.right, top)
    val below = DpRect(all.left, bottom, all.right, all.bottom)
    return selectPanels(above, below, top, all.bottom - bottom)
}

private fun selectPanels(
    first: DpRect,
    second: DpRect,
    a: Dp,
    b: Dp,
): PaneLayout =
    when {
        b < Scale.compact && b < a -> PaneLayout(first)
        a < Scale.compact -> PaneLayout(second)
        else -> PaneLayout(second, first)
    }

internal fun dashboardPanels(
    size: DpSize,
    fold: Fold?,
    fontScale: Float = 1f,
    slimRail: Boolean = false,
): PaneLayout {
    val all = DpRect(Scale.none, Scale.none, size.width, size.height)
    if (fold != null) {
        val panes = separate(all, fold)
        return if (fold.vertical) panes else PaneLayout(panes.form)
    }
    val minWidth = if (slimRail) Scale.mediumBreakpoint else Scale.form + Scale.railWidth
    if (size.width < minWidth || size.height < Scale.short) return PaneLayout(all)
    val width =
        when {
            slimRail && fontScale <= 1.5f -> if (fontScale > 1.15f) Scale.railSlimWide else Scale.railSlim
            fontScale <= 1.35f && size.width >= Scale.twoColumnMin + Scale.railWidth -> Scale.railWidth
            else -> Scale.railWide
        }
    return PaneLayout(
        form = DpRect(width, Scale.none, size.width, size.height),
        companion = DpRect(Scale.none, Scale.none, width, size.height),
    )
}
