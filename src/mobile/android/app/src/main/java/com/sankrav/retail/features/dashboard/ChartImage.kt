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

// This is a read-only illustration. The Material slider owns all day selection and accessibility actions.
internal fun chartImage(
    points: List<ChartPoint>,
    range: ChartRange,
    active: Int,
    width: Dp,
    colors: PlotColors,
): ImageVector {
    val size = width.coerceAtLeast(Scale.stroke)
    val image =
        ImageVector.Builder(
            defaultWidth = size,
            defaultHeight = Scale.barHeight,
            viewportWidth = size.value,
            viewportHeight = Scale.barHeight.value,
        )
    val slot = size.value / points.size
    val guide = (active + 0.5f) * slot
    val zero = range.y(BigDecimal.ZERO)
    image.path(fill = SolidColor(colors.highlight)) {
        val band = min(slot, Scale.target.value)
        rectangle(guide - band / 2, top, band, bottom)
    }
    image.path(stroke = SolidColor(colors.grid), strokeLineWidth = Scale.stroke.value) {
        for (row in 0..4) {
            val y = top + (bottom - top) * row / 4
            moveTo(0f, y)
            lineTo(size.value, y)
        }
    }
    image.path(stroke = SolidColor(colors.baseline), strokeLineWidth = Scale.stroke.value) {
        moveTo(0f, zero)
        lineTo(size.value, zero)
    }
    if (points.first().secondary == null && points.size > 1) {
        image.trend(points, range, slot, active, colors.revenue)
    } else {
        val breadth = min(Scale.barWidth.value, slot * 0.36f)
        image.path(fill = SolidColor(colors.revenue)) {
            points.forEachIndexed { index, point ->
                val center = slot * (index + 0.5f) - if (point.secondary != null) breadth * 0.6f else 0f
                bar(center, breadth, zero, range.y(point.primary))
            }
        }
        image.path(fill = SolidColor(colors.expenses)) {
            points.forEachIndexed { index, point ->
                val center = slot * (index + 0.5f) + breadth * 0.6f
                point.secondary?.let { bar(center, breadth, zero, range.y(it)) }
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
    active: Int,
    color: Color,
) {
    path(
        stroke = SolidColor(color),
        strokeLineWidth = Scale.indicatorWidth.value,
        strokeLineJoin = StrokeJoin.Round,
        strokeLineCap = StrokeCap.Round,
    ) {
        moveTo(slot / 2, range.y(points.first().primary))
        for (index in 1..points.lastIndex) {
            lineTo(slot * (index + 0.5f), range.y(points[index].primary))
        }
    }
    path(stroke = SolidColor(color), strokeLineWidth = Scale.sm.value, strokeLineCap = StrokeCap.Round) {
        val x = slot * (active + 0.5f)
        val y = range.y(points[active].primary)
        moveTo(x, y)
        lineTo(x + 0.01f, y)
    }
}
