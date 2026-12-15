package com.sankrav.retail.features.dashboard

import androidx.annotation.StringRes
import androidx.compose.animation.AnimatedVisibility
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.material3.Card
import androidx.compose.material3.CardDefaults
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.rotate
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.semantics
import com.sankrav.retail.R
import com.sankrav.retail.theme.LocalBrand
import com.sankrav.retail.theme.Scale
import java.math.BigDecimal

@Composable
internal fun HeroEarningsCard(
    overview: DashboardOverviewDto,
    detailsExpanded: Boolean,
    onToggleDetails: () -> Unit,
) {
    val colors = LocalBrand.current
    Card(
        modifier = Modifier.fillMaxWidth().testTag("dashboard-hero"),
        shape = Scale.card,
        colors = CardDefaults.cardColors(containerColor = colors.primarySoft, contentColor = colors.ink),
    ) {
        Column(
            modifier = Modifier.padding(horizontal = Scale.gap, vertical = Scale.field),
            verticalArrangement = Arrangement.spacedBy(Scale.field),
        ) {
            BoxWithConstraints(Modifier.fillMaxWidth()) {
                val stacked = maxWidth < Scale.factsThreeColMin * LocalDensity.current.fontScale
                if (stacked) {
                    Column(verticalArrangement = Arrangement.spacedBy(Scale.sm)) {
                        SalesRevenue(overview)
                        MetricRow(R.string.dashboard_invoices, formatCount(overview.salesCount))
                    }
                } else {
                    Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(Scale.sm)) {
                        SalesRevenue(overview, Modifier.weight(2f))
                        Column(Modifier.weight(1f).semantics(mergeDescendants = true) {}, horizontalAlignment = Alignment.End) {
                            Text(stringResource(R.string.dashboard_invoices), style = MaterialTheme.typography.bodySmall)
                            Text(formatCount(overview.salesCount), style = MaterialTheme.typography.headlineSmall)
                        }
                    }
                }
            }
            HorizontalDivider(color = colors.primaryBorder)
            ProfitSummary(overview)
            MetricRow(
                R.string.dashboard_cancellations,
                "${formatInr(overview.cancellationAmount)} · ${formatCount(overview.cancellationCount)}",
            )
            EconomicsDisclosure(overview, detailsExpanded, onToggleDetails)
        }
    }
}

@Composable
private fun SalesRevenue(
    overview: DashboardOverviewDto,
    modifier: Modifier = Modifier,
) {
    Column(modifier.testTag("sales-revenue-card").semantics(mergeDescendants = true) {}) {
        Text(stringResource(R.string.dashboard_sales_revenue), style = MaterialTheme.typography.bodySmall)
        Text(
            formatInr(overview.salesRevenue),
            style = MaterialTheme.typography.headlineLarge,
            color = LocalBrand.current.primaryInk,
        )
    }
}

@Composable
private fun ProfitSummary(overview: DashboardOverviewDto) {
    val colors = LocalBrand.current
    val delta = overview.profitChangePercent
    val deltaColor =
        when {
            delta == null -> colors.ink2
            delta > BigDecimal.ZERO -> colors.successFg
            delta < BigDecimal.ZERO -> colors.dangerFg
            else -> colors.ink2
        }
    Column(Modifier.testTag("gross-profit-card").semantics(mergeDescendants = true) {}) {
        MetricRow(R.string.dashboard_gross_profit, formatInr(overview.tradingProfit))
        if (delta != null) {
            val comparison = "${formatSignedPercent(delta)} ${stringResource(R.string.dashboard_vs_previous)}"
            Text(comparison, style = MaterialTheme.typography.bodySmall, color = deltaColor)
        }
    }
    val economics = overview.economics
    economics?.operatingProfit?.let { profit ->
        Column(Modifier.semantics(mergeDescendants = true) {}) {
            MetricRow(R.string.dashboard_operating_profit, formatInr(profit, decimals = 2))
            operatingStatusRes(economics.operatingProfitStatus)?.let {
                Text(stringResource(it), style = MaterialTheme.typography.bodySmall, color = colors.ink2)
            }
        }
    }
}

@Composable
private fun EconomicsDisclosure(
    overview: DashboardOverviewDto,
    expanded: Boolean,
    onToggle: () -> Unit,
) {
    val colors = LocalBrand.current
    val limitations =
        overview.economics
            ?.limitations
            ?.mapNotNull(::limitationRes)
            .orEmpty()
    Column {
        HorizontalDivider(color = colors.primaryBorder)
        if (limitations.isEmpty()) {
            Text(
                stringResource(R.string.dashboard_cost_basis),
                modifier = Modifier.padding(top = Scale.sm),
                style = MaterialTheme.typography.bodySmall,
                color = colors.ink2,
            )
        } else {
            TextButton(
                onClick = onToggle,
                modifier = Modifier.fillMaxWidth().heightIn(min = Scale.target).testTag("dashboard-calc-details"),
            ) {
                Column(Modifier.weight(1f)) {
                    Text(stringResource(R.string.dashboard_calc_details), color = colors.primaryInk)
                    Text(
                        stringResource(R.string.dashboard_cost_basis),
                        style = MaterialTheme.typography.bodySmall,
                        color = colors.ink2,
                    )
                }
                Icon(
                    painterResource(R.drawable.ic_chevron_right),
                    contentDescription = null,
                    modifier = Modifier.size(Scale.icon).rotate(if (expanded) -90f else 90f),
                    tint = colors.primaryInk,
                )
            }
            AnimatedVisibility(expanded) {
                Column(verticalArrangement = Arrangement.spacedBy(Scale.xs)) {
                    limitations.forEach { key ->
                        Text(stringResource(key), style = MaterialTheme.typography.bodySmall, color = colors.ink2)
                    }
                }
            }
        }
    }
}

@Composable
internal fun SecondaryKpiGrid(overview: DashboardOverviewDto) {
    val colors = LocalBrand.current
    val stockTint = if (overview.lowStockItemCount > 0) colors.dangerFg else colors.ink
    val items =
        listOf(
            Triple(R.string.dashboard_low_stock, formatCount(overview.lowStockItemCount), stockTint),
            Triple(R.string.dashboard_stock_value, formatInr(overview.stockValue), colors.ink),
            Triple(R.string.dashboard_customer_due, formatInr(overview.customerCreditDue), colors.ink),
            Triple(R.string.dashboard_supplier_payables, formatInr(overview.supplierPayables), colors.ink),
            Triple(R.string.dashboard_expenses, formatInr(overview.netExpense), colors.ink),
        )
    Card(
        shape = Scale.card,
        colors = CardDefaults.cardColors(containerColor = colors.surface, contentColor = colors.ink),
    ) {
        Column(Modifier.padding(horizontal = Scale.gap, vertical = Scale.xs)) {
            items.forEachIndexed { index, (label, value, tint) ->
                if (index > 0) HorizontalDivider(color = colors.border)
                MetricRow(label, value, Modifier.padding(vertical = Scale.sm), tint)
            }
        }
    }
}

@Composable
private fun MetricRow(
    @StringRes label: Int,
    value: String,
    modifier: Modifier = Modifier,
    tint: Color = LocalBrand.current.ink,
) {
    val type = MaterialTheme.typography
    BoxWithConstraints(modifier.fillMaxWidth().semantics(mergeDescendants = true) {}) {
        if (maxWidth < Scale.factsThreeColMin * LocalDensity.current.fontScale) {
            Column {
                Text(stringResource(label), style = type.bodySmall, color = LocalBrand.current.ink2)
                Text(value, style = type.titleSmall, color = tint)
            }
        } else {
            Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(Scale.sm)) {
                Text(stringResource(label), Modifier.weight(1f), style = type.bodySmall, color = LocalBrand.current.ink2)
                Text(value, style = type.titleSmall, color = tint)
            }
        }
    }
}
