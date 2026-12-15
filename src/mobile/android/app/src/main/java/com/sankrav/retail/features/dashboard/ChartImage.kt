package com.sankrav.retail.features.dashboard

import androidx.compose.ui.graphics.Color
import androidx.compose.ui.graphics.SolidColor
import androidx.compose.ui.graphics.StrokeCap
import androidx.compose.ui.graphics.StrokeJoin
import androidx.compose.ui.graphics.vector.ImageVector
import androidx.compose.ui.graphics.vector.PathBuilder
import androidx.compose.ui.graphics.vector.path
import androidx.compose.ui.unit.Dp
import com.sankrav.retail.theme.Scale
import java.math.BigDecimal
import java.math.RoundingMode
import kotlin.math.abs
import kotlin.math.min

internal data class PlotColors(
    val revenue: Color,
    val expenses: Color,
    val grid: Color,
    val baseline: Color,
    val highlight: Color,
)

internal data class ChartRange(
    val low: BigDecimal,
    val high: BigDecimal,
) {
    // Only normalized drawing coordinates are floats. Labels retain the exact money amounts.
    fun y(value: BigDecimal): Float {
        val span = high - low
        if (span.signum() == 0) return bottom
        val position = (high - value).divide(span, 8, RoundingMode.HALF_UP)
        return top + position.toFloat() * (bottom - top)
    }
}

internal fun chartRange(points: List<ChartPoint>): ChartRange {
    val values = points.flatMap { listOfNotNull(it.primary, it.secondary) } + BigDecimal.ZERO
    return ChartRange(values.min(), values.max())
}

private val top = Scale.xs.value
private val bottom = Scale.barHeight.value - top

// One vector per visible date keeps even the longest custom range within the device's texture limit.
internal fun chartDayImage(
    points: List<ChartPoint>,
    range: ChartRange,
    index: Int,
    selected: Boolean,
    width: Dp,
    colors: PlotColors,
): ImageVector {
    val slot = width.value
    val image =
        ImageVector.Builder(
            defaultWidth = width,
            defaultHeight = Scale.barHeight,
            viewportWidth = slot,
            viewportHeight = Scale.barHeight.value,
        )
    val center = slot / 2
    val zero = range.y(BigDecimal.ZERO)
    if (selected) {
        image.path(fill = SolidColor(colors.highlight)) { rectangle(0f, top, slot, bottom) }
    }
    image.path(stroke = SolidColor(colors.grid), strokeLineWidth = Scale.stroke.value) {
        for (row in 0..4) {
            val y = top + (bottom - top) * row / 4
            moveTo(0f, y)
            lineTo(slot, y)
        }
    }
    image.path(stroke = SolidColor(colors.baseline), strokeLineWidth = Scale.stroke.value) {
        moveTo(0f, zero)
        lineTo(slot, zero)
    }
    val point = points[index]
    if (point.secondary == null && points.size > 1) {
        image.trend(points, range, slot, index, selected, colors.revenue)
    } else {
        val breadth = min(Scale.barWidth.value, slot * 0.36f)
        val offset = if (point.secondary == null) 0f else breadth * 0.6f
        image.path(fill = SolidColor(colors.revenue)) {
            bar(center - offset, breadth, zero, range.y(point.primary))
        }
        point.secondary?.let { expenses ->
            image.path(fill = SolidColor(colors.expenses)) {
                bar(center + offset, breadth, zero, range.y(expenses))
            }
        }
    }
    return image.build()
}

private fun PathBuilder.rectangle(
    left: Float,
    upper: Float,
    width: Float,
    lower: Float,
) {
    moveTo(left, lower)
    lineTo(left, upper)
    lineTo(left + width, upper)
    lineTo(left + width, lower)
    close()
}

private fun PathBuilder.bar(
    center: Float,
    width: Float,
    base: Float,
    end: Float,
) {
    if (base == end) return
    val left = center - width / 2
    val right = center + width / 2
    val radius = minOf(Scale.pillPad.value, width / 2, abs(base - end) / 2)
    val shoulder = if (end < base) end + radius else end - radius
    moveTo(left, base)
    lineTo(left, shoulder)
    quadTo(left, end, left + radius, end)
    lineTo(right - radius, end)
    quadTo(right, end, right, shoulder)
    lineTo(right, base)
    close()
}

private fun ImageVector.Builder.trend(
    points: List<ChartPoint>,
    range: ChartRange,
    slot: Float,
    index: Int,
    selected: Boolean,
    color: Color,
) {
    val center = slot / 2
    val y = range.y(points[index].primary)
    // Adjacent cells share the midpoint of the line joining their values.
    path(
        stroke = SolidColor(color),
        strokeLineWidth = Scale.indicatorWidth.value,
        strokeLineJoin = StrokeJoin.Round,
        strokeLineCap = StrokeCap.Round,
    ) {
        val previous = points.getOrNull(index - 1)
        if (previous != null) {
            moveTo(0f, (range.y(previous.primary) + y) / 2)
            lineTo(center, y)
        } else {
            moveTo(center, y)
        }
        points.getOrNull(index + 1)?.let { next ->
            lineTo(slot, (y + range.y(next.primary)) / 2)
        }
    }
    if (selected) {
        path(stroke = SolidColor(color), strokeLineWidth = Scale.sm.value, strokeLineCap = StrokeCap.Round) {
            moveTo(center, y)
            lineTo(center + 0.01f, y)
        }
    }
}
