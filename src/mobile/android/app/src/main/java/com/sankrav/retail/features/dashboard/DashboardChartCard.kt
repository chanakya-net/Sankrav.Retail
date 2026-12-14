package com.sankrav.retail.features.dashboard

import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.rememberScrollState
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.text.style.TextOverflow
import com.sankrav.retail.R
import com.sankrav.retail.theme.DashboardType
import com.sankrav.retail.theme.LocalBrand
import com.sankrav.retail.theme.LocalChartExpense
import com.sankrav.retail.theme.Scale
import java.math.BigDecimal
import java.math.RoundingMode

private const val MAX_INLINE_BARS = 10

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
            Row(
                modifier = Modifier.fillMaxWidth(),
                verticalAlignment = Alignment.CenterVertically,
                horizontalArrangement = Arrangement.spacedBy(Scale.sm),
            ) {
                Text(
                    text = stringResource(titleRes),
                    style = DashboardType.sectionTitle,
                    color = colors.ink,
                    modifier = Modifier.weight(1f),
                    maxLines = 1,
                    overflow = TextOverflow.Ellipsis,
                )
                CompactPillToggle(
                    options =
                        listOf(
                            stringResource(R.string.dashboard_chart_tab_compare),
                            stringResource(R.string.dashboard_chart_tab_trend),
                        ),
                    selectedIndex = if (mode == DashboardChartMode.Compare) 0 else 1,
                    onSelect = { idx ->
                        onModeChange(if (idx == 0) DashboardChartMode.Compare else DashboardChartMode.Sales)
                    },
                    modifier = Modifier.weight(1f),
                )
            }
            if (points.isEmpty()) {
                Text(
                    text = stringResource(R.string.dashboard_sales_empty_body),
                    style = DashboardType.body,
                    color = colors.muted,
                )
            } else {
                val activeIndex = (selectedIndex ?: points.lastIndex).coerceIn(0, points.lastIndex)
                ChartReadoutStrip(points[activeIndex], mode)
                ChartBarsRow(points, activeIndex, onSelectBar)
                ChartLegendRow(mode)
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
                primary = point.revenue.max(BigDecimal.ZERO),
                secondary = point.expenses.max(BigDecimal.ZERO),
            )
        }
    } else {
        overview.salesTrendSeries.orEmpty().map { point ->
            ChartPoint(
                dayLabel = formatShortDay(point.date),
                primary = point.amount.max(BigDecimal.ZERO),
                secondary = null,
            )
        }
    }

@Composable
private fun ChartReadoutStrip(
    point: ChartPoint,
    mode: DashboardChartMode,
) {
    val colors = LocalBrand.current
    val summary =
        if (mode == DashboardChartMode.Compare) {
            "${stringResource(R.string.dashboard_chart_revenue)} ${formatInr(point.primary)} · " +
                "${stringResource(R.string.dashboard_action_expenses)} ${formatInr(point.secondary)}"
        } else {
            "${stringResource(R.string.dashboard_chart_gross)} ${formatInr(point.primary)}"
        }
    Surface(
        modifier = Modifier.fillMaxWidth(),
        shape = Scale.chip,
        color = colors.surface2,
    ) {
        Row(
            modifier = Modifier.fillMaxWidth().padding(horizontal = Scale.tilePad, vertical = Scale.sm),
            verticalAlignment = Alignment.CenterVertically,
            horizontalArrangement = Arrangement.SpaceBetween,
        ) {
            Text(point.dayLabel, style = DashboardType.bodyStrong, color = colors.ink)
            Text(
                text = summary,
                style = DashboardType.microStrong,
                color = colors.ink2,
                maxLines = 1,
                overflow = TextOverflow.Ellipsis,
            )
        }
    }
}

@Composable
private fun ChartBarsRow(
    points: List<ChartPoint>,
    activeIndex: Int,
    onSelect: (Int) -> Unit,
) {
    val maxAmount =
        points
            .flatMap { listOfNotNull(it.primary, it.secondary) }
            .fold(BigDecimal.ONE) { acc, value -> acc.max(value) }
    val colors = LocalBrand.current
    val expenseColor = LocalChartExpense.current
    val inlineFit = points.size <= MAX_INLINE_BARS
    val scroll = rememberScrollState()
    LaunchedEffect(points.size) {
        if (!inlineFit) {
            scroll.scrollTo(scroll.maxValue)
        }
    }
    Column(verticalArrangement = Arrangement.spacedBy(Scale.xs)) {
        Box(modifier = Modifier.fillMaxWidth()) {
            ChartGridBackdrop(colors.border)
            if (inlineFit) {
                Row(
                    modifier = Modifier.fillMaxWidth(),
                    horizontalArrangement = Arrangement.spacedBy(Scale.pillPad),
                    verticalAlignment = Alignment.Bottom,
                ) {
                    points.forEachIndexed { index, point ->
                        ChartBarColumn(
                            point = point,
                            maxAmount = maxAmount,
                            selected = index == activeIndex,
                            expenseColor = expenseColor,
                            modifier = Modifier.weight(1f),
                            onClick = { onSelect(index) },
                        )
                    }
                }
            } else {
                Row(
                    modifier = Modifier.fillMaxWidth().horizontalScroll(scroll),
                    horizontalArrangement = Arrangement.spacedBy(Scale.xs),
                    verticalAlignment = Alignment.Bottom,
                ) {
                    points.forEachIndexed { index, point ->
                        ChartBarColumn(
                            point = point,
                            maxAmount = maxAmount,
                            selected = index == activeIndex,
                            expenseColor = expenseColor,
                            modifier = Modifier.widthIn(min = Scale.target),
                            onClick = { onSelect(index) },
                        )
                    }
                }
            }
        }
        HorizontalDivider(color = colors.border)
    }
}

@Composable
private fun ChartGridBackdrop(lineColor: Color) {
    Column(
        modifier = Modifier.fillMaxWidth().height(Scale.barHeight),
        verticalArrangement = Arrangement.SpaceEvenly,
    ) {
        HorizontalDivider(color = lineColor)
        HorizontalDivider(color = lineColor)
    }
}

@Composable
private fun ChartBarColumn(
    point: ChartPoint,
    maxAmount: BigDecimal,
    selected: Boolean,
    expenseColor: Color,
    modifier: Modifier,
    onClick: () -> Unit,
) {
    val colors = LocalBrand.current
    val primaryRatio = barRatio(point.primary, maxAmount)
    val secondaryRatio = point.secondary?.let { barRatio(it, maxAmount) }
    Column(
        modifier =
            modifier
                .clip(Scale.chip)
                .background(if (selected) colors.primarySoft else colors.surface)
                .clickable(role = Role.Button, onClick = onClick)
                .padding(horizontal = Scale.pillPad, vertical = Scale.xs),
        horizontalAlignment = Alignment.CenterHorizontally,
        verticalArrangement = Arrangement.spacedBy(Scale.xs),
    ) {
        Row(
            modifier = Modifier.height(Scale.barHeight),
            horizontalArrangement = Arrangement.spacedBy(Scale.pillPad),
            verticalAlignment = Alignment.Bottom,
        ) {
            Box(
                modifier =
                    Modifier
                        .width(Scale.barWidth)
                        .height((Scale.barHeight * primaryRatio).coerceAtLeast(Scale.barMin))
                        .clip(Scale.barShape)
                        .background(colors.primary),
            )
            if (secondaryRatio != null) {
                Box(
                    modifier =
                        Modifier
                            .width(Scale.barWidth)
                            .height((Scale.barHeight * secondaryRatio).coerceAtLeast(Scale.barMin))
                            .clip(Scale.barShape)
                            .background(expenseColor),
                )
            }
        }
        Text(
            text = point.dayLabel,
            style = if (selected) DashboardType.microStrong else DashboardType.micro,
            color = if (selected) colors.primaryInk else colors.muted,
            maxLines = 1,
            overflow = TextOverflow.Clip,
        )
    }
}

private fun barRatio(
    value: BigDecimal,
    maxAmount: BigDecimal,
): Float {
    if (value <= BigDecimal.ZERO || maxAmount <= BigDecimal.ZERO) return 0f
    return value
        .divide(maxAmount, 4, RoundingMode.HALF_UP)
        .toFloat()
        .coerceIn(0f, 1f)
}

@Composable
private fun ChartLegendRow(mode: DashboardChartMode) {
    val colors = LocalBrand.current
    val expenseColor = LocalChartExpense.current
    Row(
        modifier = Modifier.fillMaxWidth(),
        horizontalArrangement = Arrangement.spacedBy(Scale.gap, Alignment.CenterHorizontally),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        if (mode == DashboardChartMode.Compare) {
            LegendItem(colors.primary, stringResource(R.string.dashboard_chart_revenue))
            LegendItem(expenseColor, stringResource(R.string.dashboard_action_expenses))
        } else {
            LegendItem(colors.primary, stringResource(R.string.dashboard_chart_gross))
        }
    }
}

@Composable
private fun LegendItem(
    swatch: Color,
    label: String,
) {
    Row(
        horizontalArrangement = Arrangement.spacedBy(Scale.xs),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Box(modifier = Modifier.size(Scale.chartSwatch).clip(Scale.chip).background(swatch))
        Text(label, style = DashboardType.micro, color = LocalBrand.current.ink2)
    }
}
