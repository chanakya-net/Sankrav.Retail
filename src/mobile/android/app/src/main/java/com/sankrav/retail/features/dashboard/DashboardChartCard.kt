package com.sankrav.retail.features.dashboard

import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.lazy.LazyRow
import androidx.compose.foundation.lazy.itemsIndexed
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.material3.FilterChip
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.material3.ListItem
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.selected
import androidx.compose.ui.semantics.semantics
import com.sankrav.retail.R
import com.sankrav.retail.core.ui.SegmentedChoice
import com.sankrav.retail.theme.DashboardType
import com.sankrav.retail.theme.LocalBrand
import com.sankrav.retail.theme.Scale
import java.math.BigDecimal
import java.math.RoundingMode

private data class ChartPoint(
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
    val points = buildChartPoints(overview, mode)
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
                val days = rememberLazyListState()
                LaunchedEffect(activeIndex, points.size) { days.scrollToItem(activeIndex) }
                LazyRow(state = days, horizontalArrangement = Arrangement.spacedBy(Scale.sm)) {
                    itemsIndexed(points) { index, point ->
                        val spokenAmount = point.spokenAmount()
                        FilterChip(
                            selected = index == activeIndex,
                            onClick = { onSelectBar(index) },
                            label = { Text(point.dayLabel) },
                            modifier =
                                Modifier
                                    .heightIn(min = Scale.target)
                                    .widthIn(min = Scale.target)
                                    .semantics { contentDescription = spokenAmount },
                        )
                    }
                }
                ChartReadoutStrip(points, activeIndex)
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
private fun ChartReadoutStrip(
    points: List<ChartPoint>,
    activeIndex: Int,
) {
    val point = points[activeIndex]
    val limit = points.flatMap { listOfNotNull(it.primary, it.secondary) }.maxOf { it.abs() }.max(BigDecimal.ONE)
    val primary = if (point.secondary == null) R.string.dashboard_chart_gross else R.string.dashboard_chart_revenue
    val amounts = listOfNotNull(primary to point.primary, point.secondary?.let { R.string.dashboard_action_expenses to it })
    for ((label, value) in amounts) {
        val ratio = value.abs().divide(limit, 5, RoundingMode.HALF_UP).toFloat()
        ListItem(supportingContent = { Text(formatInr(value, 2), style = DashboardType.bodyStrong) }) {
            Text(stringResource(label))
        }
        LinearProgressIndicator(
            progress = { ratio },
            modifier = Modifier.fillMaxWidth().clearAndSetSemantics { },
            color = if (value.signum() < 0) LocalBrand.current.danger else LocalBrand.current.primary,
        )
    }
}

@Composable
private fun ChartPoint.spokenAmount(): String {
    val heading = if (secondary == null) R.string.dashboard_chart_gross else R.string.dashboard_chart_revenue
    val first = stringResource(heading) + " " + formatInr(primary, 2)
    val second = secondary?.let { ", " + stringResource(R.string.dashboard_action_expenses) + " " + formatInr(it, 2) }.orEmpty()
    return "$dayLabel, $first$second"
}
