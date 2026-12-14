package com.sankrav.retail.features.dashboard

import androidx.annotation.DrawableRes
import androidx.annotation.StringRes
import androidx.compose.animation.AnimatedVisibility
import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.clickable
import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.rememberScrollState
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.text.style.TextOverflow
import com.sankrav.retail.R
import com.sankrav.retail.theme.DashboardType
import com.sankrav.retail.theme.LocalBrand
import com.sankrav.retail.theme.Scale
import java.math.BigDecimal

private const val COMPACT_GRID_MAX_FONT_SCALE = 1.35f

internal data class QuickActionItem(
    @param:StringRes val label: Int,
    @param:DrawableRes val icon: Int,
    @param:StringRes val destination: Int,
    val tag: String,
)

internal val dashboardQuickActions =
    listOf(
        QuickActionItem(R.string.dashboard_action_add_stock, R.drawable.ic_add, R.string.nav_stock_batches, "quick-add-stock"),
        QuickActionItem(R.string.dashboard_action_expenses, R.drawable.ic_finance, R.string.nav_expenses, "quick-expenses"),
        QuickActionItem(R.string.dashboard_action_po, R.drawable.ic_purchasing, R.string.nav_purchase_orders, "quick-po"),
        QuickActionItem(R.string.dashboard_action_pnl, R.drawable.ic_trending_up, R.string.nav_profit_loss, "quick-pnl"),
    )

@Composable
internal fun HeroEarningsCard(
    shopName: String,
    overview: DashboardOverviewDto,
    detailsExpanded: Boolean,
    onToggleDetails: () -> Unit,
) {
    val colors = LocalBrand.current
    val rangeText =
        if (overview.startDate.isNotBlank() && overview.endDate.isNotBlank()) {
            formatDateRangeLabel(overview.startDate, overview.endDate)
        } else {
            stringResource(R.string.dashboard_subtitle)
        }
    val stacked = LocalDensity.current.fontScale > COMPACT_GRID_MAX_FONT_SCALE
    Surface(
        modifier = Modifier.fillMaxWidth().testTag("dashboard-hero"),
        shape = Scale.card,
        color = colors.primarySoft,
        contentColor = colors.primaryInk,
        border = BorderStroke(Scale.stroke, colors.primaryBorder),
    ) {
        Column(
            modifier = Modifier.fillMaxWidth().padding(Scale.cardPad),
            verticalArrangement = Arrangement.spacedBy(Scale.tilePad),
        ) {
            Text(
                text = shopName,
                style = DashboardType.sectionTitle,
                color = colors.primaryInk,
                maxLines = 1,
                overflow = TextOverflow.Ellipsis,
            )
            HeroMetricsBlock(overview, rangeText, stacked)
            HorizontalDivider(color = colors.primaryBorder)
            EconomicsSummaryBlock(overview, stacked)
            EconomicsDisclosure(overview, detailsExpanded, onToggleDetails)
        }
    }
}

@Composable
private fun HeroMetricsBlock(
    overview: DashboardOverviewDto,
    rangeText: String,
    stacked: Boolean,
) {
    val colors = LocalBrand.current
    val delta = overview.profitChangePercent
    val revenueTile = @Composable { modifier: Modifier ->
        HeroStatSurface(
            label = R.string.dashboard_sales_revenue,
            value = formatInr(overview.salesRevenue),
            valueColor = colors.primary,
            subtitle = rangeText,
            subtitleColor = colors.muted,
            modifier = modifier.testTag("sales-revenue-card"),
        )
    }
    val profitTile = @Composable { modifier: Modifier ->
        val deltaText = delta?.let { "${formatSignedPercent(it)} ${stringResource(R.string.dashboard_vs_previous)}" }
        val deltaColor =
            when {
                delta == null -> colors.muted
                delta > BigDecimal.ZERO -> colors.successFg
                delta < BigDecimal.ZERO -> colors.dangerFg
                else -> colors.muted
            }
        HeroStatSurface(
            label = R.string.dashboard_gross_profit,
            value = formatInr(overview.tradingProfit),
            valueColor = colors.successFg,
            subtitle = deltaText,
            subtitleColor = deltaColor,
            modifier = modifier.testTag("gross-profit-card"),
        )
    }
    if (stacked) {
        Column(verticalArrangement = Arrangement.spacedBy(Scale.sm)) {
            revenueTile(Modifier.fillMaxWidth())
            profitTile(Modifier.fillMaxWidth())
        }
    } else {
        Row(
            modifier = Modifier.fillMaxWidth(),
            horizontalArrangement = Arrangement.spacedBy(Scale.sm),
        ) {
            revenueTile(Modifier.weight(1f))
            profitTile(Modifier.weight(1f))
        }
    }
}

@Composable
private fun HeroStatSurface(
    @StringRes label: Int,
    value: String,
    valueColor: Color,
    subtitle: String?,
    subtitleColor: Color,
    modifier: Modifier,
) {
    val colors = LocalBrand.current
    Surface(
        modifier = modifier,
        shape = Scale.tile,
        color = colors.surface,
        border = BorderStroke(Scale.stroke, colors.primaryBorder),
    ) {
        Column(
            modifier = Modifier.fillMaxWidth().padding(Scale.tilePad),
            verticalArrangement = Arrangement.spacedBy(Scale.pillPad),
        ) {
            Text(
                text = stringResource(label),
                style = DashboardType.micro,
                color = colors.muted,
                maxLines = 1,
                overflow = TextOverflow.Ellipsis,
            )
            Text(
                text = value,
                style = DashboardType.heroValue,
                color = valueColor,
                maxLines = 1,
                softWrap = false,
                overflow = TextOverflow.Ellipsis,
            )
            if (subtitle != null) {
                Text(
                    text = subtitle,
                    style = DashboardType.microStrong,
                    color = subtitleColor,
                    maxLines = 2,
                    overflow = TextOverflow.Ellipsis,
                )
            }
        }
    }
}

@Composable
private fun EconomicsSummaryBlock(
    overview: DashboardOverviewDto,
    stacked: Boolean,
) {
    val colors = LocalBrand.current
    val economics = overview.economics
    val operating = economics?.operatingProfit
    val statusRes = operatingStatusRes(economics?.operatingProfitStatus)
    val operatingBlock = @Composable { modifier: Modifier ->
        if (operating != null) {
            Column(modifier = modifier, verticalArrangement = Arrangement.spacedBy(Scale.pillPad)) {
                Text(stringResource(R.string.dashboard_operating_profit), style = DashboardType.micro, color = colors.muted)
                Text(formatInr(operating, decimals = 2), style = DashboardType.econValue, color = colors.ink, maxLines = 1)
                if (statusRes != null) {
                    Text(
                        text = stringResource(statusRes),
                        style = DashboardType.micro,
                        color = colors.ink2,
                        maxLines = 2,
                        overflow = TextOverflow.Ellipsis,
                    )
                }
            }
        }
    }
    val cancelBlock = @Composable { modifier: Modifier ->
        val summary = "${formatInr(overview.cancellationAmount)} · ${formatCount(overview.cancellationCount)}"
        Column(modifier = modifier, verticalArrangement = Arrangement.spacedBy(Scale.pillPad)) {
            Text(
                text = stringResource(R.string.dashboard_cancellations),
                style = DashboardType.micro,
                color = colors.muted,
                maxLines = 2,
                overflow = TextOverflow.Ellipsis,
            )
            Text(summary, style = DashboardType.econValue, color = colors.ink, maxLines = 1)
        }
    }
    if (stacked || operating == null) {
        Column(verticalArrangement = Arrangement.spacedBy(Scale.sm)) {
            operatingBlock(Modifier.fillMaxWidth())
            cancelBlock(Modifier.fillMaxWidth())
        }
    } else {
        Row(
            modifier = Modifier.fillMaxWidth(),
            horizontalArrangement = Arrangement.spacedBy(Scale.field),
        ) {
            operatingBlock(Modifier.weight(1f))
            cancelBlock(Modifier.weight(1f))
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
    val headerText =
        if (limitations.isNotEmpty()) {
            "${stringResource(R.string.dashboard_cost_basis)} · ${stringResource(R.string.dashboard_calc_details)}"
        } else {
            stringResource(R.string.dashboard_cost_basis)
        }
    Column(verticalArrangement = Arrangement.spacedBy(Scale.xs)) {
        HorizontalDivider(color = colors.primaryBorder)
        if (limitations.isNotEmpty()) {
            Row(
                modifier =
                    Modifier
                        .fillMaxWidth()
                        .heightIn(min = Scale.segmentHeight)
                        .clickable(role = Role.Button, onClick = onToggle)
                        .testTag("dashboard-calc-details"),
                verticalAlignment = Alignment.CenterVertically,
                horizontalArrangement = Arrangement.SpaceBetween,
            ) {
                Text(
                    text = headerText,
                    style = DashboardType.microStrong,
                    color = colors.primaryInk,
                    modifier = Modifier.weight(1f),
                    maxLines = 1,
                    overflow = TextOverflow.Ellipsis,
                )
                Icon(
                    painter = painterResource(R.drawable.ic_chevron_right),
                    contentDescription = null,
                    modifier = Modifier.size(Scale.iconSm),
                    tint = colors.primaryInk,
                )
            }
            AnimatedVisibility(expanded) {
                Column(verticalArrangement = Arrangement.spacedBy(Scale.xs)) {
                    limitations.forEach { resId ->
                        Text(stringResource(resId), style = DashboardType.micro, color = colors.ink2)
                    }
                }
            }
        } else {
            Text(headerText, style = DashboardType.micro, color = colors.ink2)
        }
    }
}

@Composable
internal fun QuickActionsStrip(
    gridLayout: Boolean,
    onSelect: (Int) -> Unit,
) {
    val stacked = LocalDensity.current.fontScale > COMPACT_GRID_MAX_FONT_SCALE
    if (gridLayout && !stacked) {
        Column(verticalArrangement = Arrangement.spacedBy(Scale.sm)) {
            dashboardQuickActions.chunked(2).forEach { pair ->
                Row(
                    modifier = Modifier.fillMaxWidth(),
                    horizontalArrangement = Arrangement.spacedBy(Scale.sm),
                ) {
                    pair.forEach { item ->
                        QuickActionChip(item, Modifier.weight(1f)) { onSelect(item.destination) }
                    }
                }
            }
        }
    } else {
        Row(
            modifier = Modifier.fillMaxWidth().horizontalScroll(rememberScrollState()),
            horizontalArrangement = Arrangement.spacedBy(Scale.sm),
        ) {
            dashboardQuickActions.forEach { item ->
                QuickActionChip(item, Modifier) { onSelect(item.destination) }
            }
        }
    }
}

@Composable
private fun QuickActionChip(
    item: QuickActionItem,
    modifier: Modifier,
    onClick: () -> Unit,
) {
    val colors = LocalBrand.current
    Surface(
        modifier = modifier.heightIn(min = Scale.target).testTag(item.tag),
        shape = Scale.tile,
        color = colors.surface,
        contentColor = colors.ink,
        border = BorderStroke(Scale.stroke, colors.border),
        onClick = onClick,
    ) {
        Row(
            modifier = Modifier.padding(horizontal = Scale.tilePad, vertical = Scale.sm),
            verticalAlignment = Alignment.CenterVertically,
            horizontalArrangement = Arrangement.spacedBy(Scale.sm),
        ) {
            Icon(
                painter = painterResource(item.icon),
                contentDescription = null,
                modifier = Modifier.size(Scale.iconSm),
                tint = colors.primaryInk,
            )
            Text(
                text = stringResource(item.label),
                style = DashboardType.bodyStrong,
                color = colors.ink,
                maxLines = 1,
                overflow = TextOverflow.Ellipsis,
            )
        }
    }
}

@Composable
internal fun SecondaryKpiGrid(overview: DashboardOverviewDto) {
    val colors = LocalBrand.current
    val items =
        listOf(
            Triple(R.string.dashboard_invoices, formatCount(overview.salesCount), colors.ink),
            Triple(R.string.dashboard_low_stock, formatCount(overview.lowStockItemCount), colors.dangerFg),
            Triple(R.string.dashboard_stock_value, formatInr(overview.stockValue), colors.ink),
            Triple(R.string.dashboard_customer_due, formatInr(overview.customerCreditDue), colors.warnFg),
            Triple(R.string.dashboard_supplier_payables, formatInr(overview.supplierPayables), colors.ink),
            Triple(R.string.dashboard_expenses, formatInr(overview.netExpense), colors.dangerFg),
        )
    val singleColumn = LocalDensity.current.fontScale > COMPACT_GRID_MAX_FONT_SCALE
    Column(verticalArrangement = Arrangement.spacedBy(Scale.sm)) {
        val rows = if (singleColumn) items.map { listOf(it) } else items.chunked(2)
        rows.forEach { rowItems ->
            Row(
                modifier = Modifier.fillMaxWidth(),
                horizontalArrangement = Arrangement.spacedBy(Scale.sm),
            ) {
                rowItems.forEach { (label, value, tint) ->
                    KpiTile(label, value, tint, Modifier.weight(1f))
                }
            }
        }
    }
}

@Composable
private fun KpiTile(
    @StringRes label: Int,
    value: String,
    valueColor: Color,
    modifier: Modifier,
) {
    val colors = LocalBrand.current
    Surface(
        modifier = modifier,
        shape = Scale.tile,
        color = colors.surface,
        border = BorderStroke(Scale.stroke, colors.border),
    ) {
        Column(
            modifier = Modifier.fillMaxWidth().padding(Scale.tilePad),
            verticalArrangement = Arrangement.spacedBy(Scale.pillPad),
        ) {
            Text(
                text = stringResource(label),
                style = DashboardType.micro,
                color = colors.muted,
                maxLines = 1,
                overflow = TextOverflow.Ellipsis,
            )
            Text(
                text = value,
                style = DashboardType.kpiValue,
                color = valueColor,
                maxLines = 1,
                softWrap = false,
                overflow = TextOverflow.Ellipsis,
            )
        }
    }
}
