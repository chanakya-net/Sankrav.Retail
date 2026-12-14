package com.sankrav.retail.features.dashboard

import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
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
import com.sankrav.retail.theme.Scale

@Composable
internal fun NeedsAttentionCard(
    alerts: List<DashboardAlertDto>,
    page: Int,
    onPageChange: (Int) -> Unit,
    onOpenDestination: (Int) -> Unit,
) {
    val colors = LocalBrand.current
    val ordered = prioritizedAlerts(alerts)
    val totalPages = ((ordered.size + ALERTS_PAGE_SIZE - 1) / ALERTS_PAGE_SIZE).coerceAtLeast(1)
    val currentPage = page.coerceIn(1, totalPages)
    val startIndex = (currentPage - 1) * ALERTS_PAGE_SIZE
    val visible = ordered.drop(startIndex).take(ALERTS_PAGE_SIZE)
    Surface(
        modifier = Modifier.fillMaxWidth().testTag("dashboard-alerts-card"),
        shape = Scale.card,
        color = colors.surface,
        border = BorderStroke(Scale.stroke, colors.border),
    ) {
        Column(
            modifier = Modifier.fillMaxWidth().padding(Scale.cardPad),
            verticalArrangement = Arrangement.spacedBy(Scale.sm),
        ) {
            Row(
                modifier = Modifier.fillMaxWidth(),
                verticalAlignment = Alignment.CenterVertically,
                horizontalArrangement = Arrangement.SpaceBetween,
            ) {
                Text(stringResource(R.string.dashboard_attention), style = DashboardType.sectionTitle, color = colors.ink)
                if (ordered.isNotEmpty()) {
                    StatusPill(formatCount(ordered.size), colors.warnBg, colors.warnBorder, colors.warnFg)
                }
            }
            if (ordered.isEmpty()) {
                Text(stringResource(R.string.dashboard_alerts_empty), style = DashboardType.body, color = colors.muted)
            } else {
                visible.forEachIndexed { index, alert ->
                    if (index > 0) HorizontalDivider(color = colors.border)
                    AlertItemRow(alert) { onOpenDestination(alertDestination(alert.actionRoute)) }
                }
                if (ordered.size > ALERTS_PAGE_SIZE) {
                    HorizontalDivider(color = colors.border)
                    AlertsPagerRow(
                        start = startIndex + 1,
                        end = (startIndex + visible.size).coerceAtMost(ordered.size),
                        total = ordered.size,
                        currentPage = currentPage,
                        totalPages = totalPages,
                        onPageChange = onPageChange,
                    )
                }
            }
        }
    }
}

@Composable
private fun AlertItemRow(
    alert: DashboardAlertDto,
    onOpen: () -> Unit,
) {
    val colors = LocalBrand.current
    val (bg, border, fg) =
        when (alert.alertType) {
            "ExpiringBatch" -> Triple(colors.dangerBg, colors.dangerBorder, colors.dangerFg)
            "PendingPurchaseOrder" -> Triple(colors.infoBg, colors.infoBorder, colors.infoFg)
            else -> Triple(colors.warnBg, colors.warnBorder, colors.warnFg)
        }
    Column(verticalArrangement = Arrangement.spacedBy(Scale.xs)) {
        Row(
            modifier = Modifier.fillMaxWidth(),
            verticalAlignment = Alignment.CenterVertically,
            horizontalArrangement = Arrangement.SpaceBetween,
        ) {
            StatusPill(alert.title, bg, border, fg)
            Text(
                text = stringResource(R.string.dashboard_alert_view),
                style = DashboardType.bodyStrong,
                color = colors.primaryInk,
                modifier =
                    Modifier
                        .clip(Scale.chip)
                        .clickable(role = Role.Button, onClick = onOpen)
                        .padding(horizontal = Scale.sm, vertical = Scale.xs),
            )
        }
        Text(alert.message, style = DashboardType.body, color = colors.ink2)
    }
}

@Composable
private fun AlertsPagerRow(
    start: Int,
    end: Int,
    total: Int,
    currentPage: Int,
    totalPages: Int,
    onPageChange: (Int) -> Unit,
) {
    val colors = LocalBrand.current
    val summary = "$start–$end / $total"
    Row(
        modifier = Modifier.fillMaxWidth(),
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.SpaceBetween,
    ) {
        Text(summary, style = DashboardType.micro, color = colors.muted)
        Row(horizontalArrangement = Arrangement.spacedBy(Scale.sm)) {
            OutlinedButton(
                onClick = { onPageChange(currentPage - 1) },
                enabled = currentPage > 1,
                modifier = Modifier.heightIn(min = Scale.segmentHeight),
                shape = Scale.chip,
            ) {
                Text(stringResource(R.string.dashboard_prev), style = DashboardType.microStrong)
            }
            OutlinedButton(
                onClick = { onPageChange(currentPage + 1) },
                enabled = currentPage < totalPages,
                modifier = Modifier.heightIn(min = Scale.segmentHeight),
                shape = Scale.chip,
            ) {
                Text(stringResource(R.string.dashboard_next), style = DashboardType.microStrong)
            }
        }
    }
}

@Composable
internal fun LatestSalesCard(
    sales: List<DashboardLatestSaleDto>,
    onViewAll: () -> Unit,
) {
    val colors = LocalBrand.current
    Surface(
        modifier = Modifier.fillMaxWidth().testTag("dashboard-sales-card"),
        shape = Scale.card,
        color = colors.surface,
        border = BorderStroke(Scale.stroke, colors.border),
    ) {
        Column(
            modifier = Modifier.fillMaxWidth().padding(Scale.cardPad),
            verticalArrangement = Arrangement.spacedBy(Scale.sm),
        ) {
            Row(
                modifier = Modifier.fillMaxWidth(),
                verticalAlignment = Alignment.CenterVertically,
                horizontalArrangement = Arrangement.SpaceBetween,
            ) {
                Text(stringResource(R.string.dashboard_latest_sales), style = DashboardType.sectionTitle, color = colors.ink)
                Text(
                    text = stringResource(R.string.dashboard_view_sales),
                    style = DashboardType.bodyStrong,
                    color = colors.primaryInk,
                    modifier =
                        Modifier
                            .clip(Scale.chip)
                            .clickable(role = Role.Button, onClick = onViewAll)
                            .padding(horizontal = Scale.sm, vertical = Scale.xs)
                            .testTag("dashboard-view-all-sales"),
                )
            }
            if (sales.isEmpty()) {
                Column(verticalArrangement = Arrangement.spacedBy(Scale.xs)) {
                    Text(stringResource(R.string.dashboard_sales_empty_title), style = DashboardType.bodyStrong, color = colors.ink)
                    Text(stringResource(R.string.dashboard_sales_empty_body), style = DashboardType.body, color = colors.muted)
                }
            } else {
                sales.forEachIndexed { index, sale ->
                    if (index > 0) HorizontalDivider(color = colors.border)
                    LatestSaleRow(sale)
                }
            }
        }
    }
}

@Composable
private fun LatestSaleRow(sale: DashboardLatestSaleDto) {
    val colors = LocalBrand.current
    Column(
        modifier = Modifier.fillMaxWidth(),
        verticalArrangement = Arrangement.spacedBy(Scale.pillPad),
    ) {
        Row(
            modifier = Modifier.fillMaxWidth(),
            verticalAlignment = Alignment.CenterVertically,
            horizontalArrangement = Arrangement.SpaceBetween,
        ) {
            Text(
                text = sale.invoiceNumber,
                style = DashboardType.bodyStrong,
                color = colors.ink,
                modifier = Modifier.weight(1f),
                maxLines = 1,
                overflow = TextOverflow.Ellipsis,
            )
            Text(formatInr(sale.totalAmount), style = DashboardType.econValue, color = colors.ink, maxLines = 1)
        }
        Row(
            modifier = Modifier.fillMaxWidth(),
            verticalAlignment = Alignment.CenterVertically,
            horizontalArrangement = Arrangement.SpaceBetween,
        ) {
            Text(
                text = sale.customerDisplayName,
                style = DashboardType.micro,
                color = colors.muted,
                modifier = Modifier.weight(1f),
                maxLines = 1,
                overflow = TextOverflow.Ellipsis,
            )
            Text(formatSaleTimestamp(sale.soldAt), style = DashboardType.micro, color = colors.muted, maxLines = 1)
        }
        if (sale.status == "Cancelled") {
            val parts =
                listOfNotNull(
                    stringResource(R.string.dashboard_cancelled),
                    sale.cancellationReference?.takeIf { it.isNotBlank() },
                    formatIsoDate(sale.cancelledAt).takeIf { it.isNotBlank() },
                )
            StatusPill(parts.joinToString(" · "), colors.dangerBg, colors.dangerBorder, colors.dangerFg)
        }
    }
}

@Composable
private fun StatusPill(
    label: String,
    background: Color,
    border: Color,
    foreground: Color,
) {
    Surface(
        shape = Scale.chip,
        color = background,
        border = BorderStroke(Scale.stroke, border),
    ) {
        Text(
            text = label,
            modifier = Modifier.padding(horizontal = Scale.sm, vertical = Scale.pillPad),
            style = DashboardType.microStrong,
            color = foreground,
        )
    }
}
