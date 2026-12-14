package com.sankrav.retail.features.dashboard

import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.Image
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.material3.Slider
import androidx.compose.material3.SliderDefaults
import androidx.compose.material3.SliderState
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.remember
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.semantics.stateDescription
import com.sankrav.retail.R
import com.sankrav.retail.core.ui.SegmentedChoice
import com.sankrav.retail.theme.DashboardType
import com.sankrav.retail.theme.LocalBrand
import com.sankrav.retail.theme.LocalChartExpense
import com.sankrav.retail.theme.Scale
import java.math.BigDecimal
import kotlin.math.roundToInt

internal data class ChartPoint(
    val dayLabel: String,
    val primary: BigDecimal,
    val secondary: BigDecimal?,
)

@Composable
internal fun DashboardChartCard(
    overview: DashboardOverviewDto,
    mode: DashboardChartMode,
    selectedIndex: Int?,
    onModeChange: (DashboardChartMode) -> Unit,
    onSelectBar: (Int) -> Unit,
) {
    val colors = LocalBrand.current
    val titleRes =
        if (mode == DashboardChartMode.Compare) {
            R.string.dashboard_chart_compare
        } else {
            R.string.dashboard_chart_sales
        }
    val points = remember(overview, mode) { buildChartPoints(overview, mode) }
    Surface(
        modifier = Modifier.fillMaxWidth().testTag("dashboard-chart-card"),
        shape = Scale.card,
        color = colors.surface,
        border = BorderStroke(Scale.stroke, colors.border),
    ) {
        Column(
            modifier = Modifier.fillMaxWidth().padding(Scale.cardPad),
            verticalArrangement = Arrangement.spacedBy(Scale.tilePad),
        ) {
            Text(stringResource(titleRes), style = DashboardType.sectionTitle, color = colors.ink)
            SegmentedChoice(
                listOf(stringResource(R.string.dashboard_chart_tab_compare), stringResource(R.string.dashboard_chart_tab_trend)),
                DashboardChartMode.entries.indexOf(mode),
            ) { onModeChange(DashboardChartMode.entries[it]) }
            if (points.isEmpty()) {
                Text(
                    text = stringResource(R.string.dashboard_sales_empty_body),
                    style = DashboardType.body,
                    color = colors.muted,
                )
            } else {
                val activeIndex = (selectedIndex ?: points.lastIndex).coerceIn(0, points.lastIndex)
                ChartSummary(points[activeIndex])
                ChartPlot(points, activeIndex, onSelectBar)
            }
        }
    }
}

private fun buildChartPoints(
    overview: DashboardOverviewDto,
    mode: DashboardChartMode,
): List<ChartPoint> =
    if (mode == DashboardChartMode.Compare) {
        overview.revenueVsExpenses.orEmpty().map { point ->
            ChartPoint(
                dayLabel = formatShortDay(point.date),
                primary = point.revenue,
                secondary = point.expenses,
            )
        }
    } else {
        overview.salesTrendSeries.orEmpty().map { point ->
            ChartPoint(
                dayLabel = formatShortDay(point.date),
                primary = point.amount,
                secondary = null,
            )
        }
    }

@Composable
private fun ChartSummary(point: ChartPoint) {
    val heading = if (point.secondary == null) R.string.dashboard_chart_gross else R.string.dashboard_chart_revenue
    FlowRow(
        modifier = Modifier.fillMaxWidth().testTag("dashboard-chart-summary"),
        horizontalArrangement = Arrangement.spacedBy(Scale.field),
        verticalArrangement = Arrangement.spacedBy(Scale.xs),
    ) {
        Text(point.dayLabel, style = DashboardType.sectionTitle, color = LocalBrand.current.ink)
        SeriesAmount(stringResource(heading), point.primary, LocalBrand.current.primary)
        point.secondary?.let { SeriesAmount(stringResource(R.string.dashboard_action_expenses), it, LocalChartExpense.current) }
    }
}

@Composable
private fun SeriesAmount(
    label: String,
    value: BigDecimal,
    color: Color,
) {
    Column {
        Row(horizontalArrangement = Arrangement.spacedBy(Scale.xs), verticalAlignment = Alignment.CenterVertically) {
            Surface(modifier = Modifier.size(Scale.chartSwatch), color = color, shape = Scale.pill) {}
            Text(label, style = DashboardType.label, color = LocalBrand.current.ink2)
        }
        Text(formatInr(value, 2), style = DashboardType.sectionTitle, color = LocalBrand.current.ink)
    }
}

@Composable
private fun ChartPlot(
    points: List<ChartPoint>,
    active: Int,
    select: (Int) -> Unit,
) {
    val colors = LocalBrand.current
    val expense = LocalChartExpense.current
    val range = remember(points) { chartRange(points) }
    Row(horizontalArrangement = Arrangement.spacedBy(Scale.sm)) {
        val spacing = if (range.high == range.low) Arrangement.Bottom else Arrangement.SpaceBetween
        Column(modifier = Modifier.height(Scale.barHeight), verticalArrangement = spacing) {
            if (range.high != range.low) Text(range.high.axisLabel(), style = DashboardType.micro, color = colors.muted)
            Text(range.low.axisLabel(), style = DashboardType.micro, color = colors.muted)
        }
        BoxWithConstraints(Modifier.weight(1f)) {
            val width = maxWidth
            val palette = PlotColors(colors.primary, expense, colors.border, colors.muted, colors.primarySoft)
            val plot =
                remember(points, active, width, palette) {
                    chartImage(points, range, active, width, palette)
                }
            Column {
                Image(
                    imageVector = plot,
                    contentDescription = null,
                    contentScale = ContentScale.FillBounds,
                    modifier = Modifier.fillMaxWidth().height(Scale.barHeight).testTag("dashboard-chart-plot"),
                )
                if (points.size > 1) DaySlider(points, active, select)
            }
        }
    }
}

private fun BigDecimal.axisLabel() = formatInr(this, if (stripTrailingZeros().scale() <= 0) 0 else 2)

@Composable
private fun DaySlider(
    points: List<ChartPoint>,
    active: Int,
    select: (Int) -> Unit,
) {
    val spoken = points[active].spokenAmount()
    val colors = LocalBrand.current
    val slider = remember(points.size) { SliderState(active.toFloat(), points.size - 2, 0f..points.lastIndex.toFloat()) }
    LaunchedEffect(active, slider) { slider.value = active.toFloat() }
    Column {
        Slider(
            state = slider,
            colors =
                SliderDefaults.colors(
                    thumbColor = colors.primary,
                    activeTrackColor = colors.primarySoft,
                    inactiveTrackColor = colors.surface2,
                    activeTickColor = colors.primaryInk,
                    inactiveTickColor = colors.muted,
                ),
            onValueChange = { value ->
                slider.value = value
                select(value.roundToInt().coerceIn(points.indices))
            },
            modifier =
                Modifier
                    .fillMaxWidth()
                    .heightIn(min = Scale.target)
                    .testTag("dashboard-chart-day")
                    .semantics { stateDescription = spoken },
        )
        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween) {
            Text(points.first().dayLabel, style = DashboardType.label, color = LocalBrand.current.muted)
            Text(points.last().dayLabel, style = DashboardType.label, color = LocalBrand.current.muted)
        }
    }
}

@Composable
private fun ChartPoint.spokenAmount(): String {
    val heading = if (secondary == null) R.string.dashboard_chart_gross else R.string.dashboard_chart_revenue
    val first = stringResource(heading) + " " + formatInr(primary, 2)
    val second = secondary?.let { ", " + stringResource(R.string.dashboard_action_expenses) + " " + formatInr(it, 2) }.orEmpty()
    return "$dayLabel, $first$second"
}
