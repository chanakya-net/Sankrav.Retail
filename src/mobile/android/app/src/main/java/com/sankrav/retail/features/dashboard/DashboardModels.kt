package com.sankrav.retail.features.dashboard

import com.sankrav.retail.R
import com.sankrav.retail.core.MoneyDecimal
import com.sankrav.retail.core.ui.Problem
import kotlinx.serialization.Required
import kotlinx.serialization.Serializable
import java.math.BigDecimal
import java.math.RoundingMode
import java.time.LocalDate
import java.time.OffsetDateTime
import java.time.ZoneId
import java.time.format.DateTimeFormatter
import java.time.format.DateTimeParseException
import java.time.temporal.ChronoUnit
import java.util.Locale

private val indianLocale: Locale get() = Locale.getDefault()
private val shortDateFormat: DateTimeFormatter get() = DateTimeFormatter.ofPattern("d MMM", indianLocale)
private val fullDateFormat: DateTimeFormatter get() = DateTimeFormatter.ofPattern("d MMM yyyy", indianLocale)
private val saleTimeFormat: DateTimeFormatter get() = DateTimeFormatter.ofPattern("dd MMM, h:mm a", indianLocale)
internal const val MAX_RANGE_DAYS = 90L
internal const val ALERTS_PAGE_SIZE = 5

@Serializable
internal data class DashboardEconomicsDto(
    val grossTradingProfit: MoneyDecimal? = null,
    val operatingProfit: MoneyDecimal? = null,
    val operatingProfitStatus: String? = null,
    val limitations: List<String> = emptyList(),
)

@Serializable
internal data class DashboardAlertDto(
    @Required val alertType: String = "",
    @Required val priority: Int = 0,
    val title: String = "",
    @Required val message: String = "",
    val actionLabel: String = "",
    val actionRoute: String = "",
)

@Serializable
internal data class SalesTrendPointDto(
    @Required val date: String = "",
    @Required val amount: MoneyDecimal = BigDecimal.ZERO,
    @Required val netAmount: MoneyDecimal = BigDecimal.ZERO,
    @Required val cancellationAmount: MoneyDecimal = BigDecimal.ZERO,
)

@Serializable
internal data class RevenueVsExpensesPointDto(
    @Required val date: String = "",
    @Required val revenue: MoneyDecimal = BigDecimal.ZERO,
    @Required val expenses: MoneyDecimal = BigDecimal.ZERO,
)

@Serializable
internal data class DashboardLatestSaleDto(
    @Required val saleId: String = "",
    @Required val invoiceNumber: String = "",
    @Required val customerDisplayName: String = "",
    @Required val soldAt: String = "",
    @Required val totalAmount: MoneyDecimal = BigDecimal.ZERO,
    val status: String? = null,
    val cancellationReference: String? = null,
    val cancelledAt: String? = null,
)

@Serializable
internal data class DashboardOverviewDto(
    @kotlinx.serialization.Transient val zone: ZoneId = ZoneId.of("Asia/Kolkata"),
    val generatedAt: String = "",
    @Required val startDate: String = "",
    @Required val endDate: String = "",
    @Required val salesCount: Int = 0,
    val salesRevenue: MoneyDecimal? = null,
    val hasNoSalesActivity: Boolean = false,
    @Required val customerCreditDue: MoneyDecimal = BigDecimal.ZERO,
    val netSalesBooked: MoneyDecimal? = null,
    val netProfit: MoneyDecimal? = null,
    val netProfitChangePercent: MoneyDecimal? = null,
    val netExpense: MoneyDecimal? = null,
    @Required val supplierPayables: MoneyDecimal = BigDecimal.ZERO,
    @Required val lowStockItemCount: Int = 0,
    @Required val alerts: List<DashboardAlertDto> = emptyList(),
    val salesTrendSeries: List<SalesTrendPointDto>? = null,
    val revenueVsExpenses: List<RevenueVsExpensesPointDto>? = null,
    @Required val latestSales: List<DashboardLatestSaleDto> = emptyList(),
    val stockValue: MoneyDecimal? = null,
    val economics: DashboardEconomicsDto? = null,
    val grossTradingProfitChangePercent: MoneyDecimal? = null,
    @Required val cancellationAmount: MoneyDecimal = BigDecimal.ZERO,
    @Required val cancellationCount: Int = 0,
) {
    val tradingProfit: BigDecimal?
        get() = economics?.grossTradingProfit

    val profitChangePercent: BigDecimal?
        get() = if (tradingProfit != null) grossTradingProfitChangePercent else null
}

internal enum class DashboardPeriod {
    Last7,
    Last30,
    Custom,
}

internal enum class DashboardChartMode {
    Compare,
    Sales,
}

internal data class DashboardRange(
    val from: LocalDate,
    val to: LocalDate,
)

internal data class DashboardState(
    val period: DashboardPeriod = DashboardPeriod.Last7,
    val customFrom: LocalDate? = null,
    val customTo: LocalDate? = null,
    val chartMode: DashboardChartMode = DashboardChartMode.Compare,
    val selectedBarIndex: Int? = null,
    val alertsPage: Int = 1,
    val detailsExpanded: Boolean = false,
    val loading: Boolean = false,
    val restricted: Boolean = false,
    val error: Problem? = null,
    val overview: DashboardOverviewDto? = null,
) {
    val reversedRange: Boolean
        get() = period == DashboardPeriod.Custom && customFrom != null && customTo != null && customFrom > customTo

    val customRangeTooLong: Boolean
        get() =
            period == DashboardPeriod.Custom &&
                customFrom != null &&
                customTo != null &&
                ChronoUnit.DAYS.between(customFrom, customTo) >= MAX_RANGE_DAYS
}

internal sealed interface DashboardAction {
    data object Refresh : DashboardAction

    data class SelectPeriod(
        val period: DashboardPeriod,
    ) : DashboardAction

    data class SelectCustomDates(
        val from: LocalDate?,
        val to: LocalDate?,
    ) : DashboardAction

    data class SelectChartMode(
        val mode: DashboardChartMode,
    ) : DashboardAction

    data class SelectBar(
        val index: Int,
    ) : DashboardAction

    data class AlertsPage(
        val page: Int,
    ) : DashboardAction

    data object ToggleDetails : DashboardAction
}

internal fun isDashboardRoleAllowed(role: String?): Boolean =
    role.equals("Owner", ignoreCase = true) || role.equals("Manager", ignoreCase = true)

internal fun resolveDateRange(
    period: DashboardPeriod,
    today: LocalDate,
    customFrom: LocalDate?,
    customTo: LocalDate?,
): DashboardRange? =
    when (period) {
        DashboardPeriod.Last7 -> {
            DashboardRange(today.minusDays(6), today)
        }

        DashboardPeriod.Last30 -> {
            DashboardRange(today.minusDays(29), today)
        }

        DashboardPeriod.Custom -> {
            if (customFrom == null || customTo == null || customFrom.isAfter(customTo)) {
                null
            } else if (ChronoUnit.DAYS.between(customFrom, customTo) >= MAX_RANGE_DAYS) {
                null
            } else {
                DashboardRange(customFrom, customTo)
            }
        }
    }

internal fun prioritizedAlerts(alerts: List<DashboardAlertDto>): List<DashboardAlertDto> =
    alerts.sortedWith(compareBy({ it.priority }, { it.alertType }, { it.message }))

internal fun DashboardState.overviewFor(range: DashboardRange?): DashboardOverviewDto? =
    overview?.takeIf { range != null && it.startDate == range.from.toString() && it.endDate == range.to.toString() }

private fun DashboardState.withValidatedRange(today: LocalDate): Pair<DashboardState, Boolean> {
    val range = resolveDateRange(period, today, customFrom, customTo)
    return copy(loading = false, overview = overviewFor(range)) to (range != null)
}

internal fun formatInr(
    amount: BigDecimal?,
    decimals: Int = 0,
): String {
    val scaled = (amount ?: return "—").setScale(decimals, RoundingMode.HALF_UP)
    val sign = if (scaled < BigDecimal.ZERO) "-" else ""
    val plain = scaled.abs().toPlainString()
    val parts = plain.split('.')
    val grouped = groupIndianDigits(parts[0])
    val fraction = if (parts.size > 1) ".${parts[1]}" else ""
    return "$sign₹$grouped$fraction"
}

internal fun formatCount(value: Int): String {
    val sign = if (value < 0) "-" else ""
    return sign + groupIndianDigits(kotlin.math.abs(value).toString())
}

private fun groupIndianDigits(digits: String): String {
    if (digits.length <= 3) return digits
    val tail = digits.takeLast(3)
    val head = digits.dropLast(3)
    val pairs =
        head
            .reversed()
            .chunked(2)
            .joinToString(",")
            .reversed()
    return "$pairs,$tail"
}

internal fun formatSignedPercent(value: BigDecimal): String {
    val scaled = value.setScale(1, RoundingMode.HALF_UP)
    val prefix = if (scaled > BigDecimal.ZERO) "+" else ""
    return "$prefix${scaled.toPlainString()}%"
}

internal fun formatDateRangeLabel(
    startDate: String,
    endDate: String,
): String {
    val start = parseLocalDate(startDate)
    val end = parseLocalDate(endDate)
    if (start == null || end == null) return "$startDate – $endDate"
    if (start.year == end.year) {
        return "${start.format(shortDateFormat)} – ${end.format(fullDateFormat)}"
    }
    return "${start.format(fullDateFormat)} – ${end.format(fullDateFormat)}"
}

internal fun formatShortDay(date: String): String = parseLocalDate(date)?.format(shortDateFormat) ?: date

internal fun formatLocalDate(date: LocalDate?): String = date?.format(fullDateFormat) ?: "—"

internal fun formatSaleTimestamp(
    iso: String,
    zone: ZoneId,
): String =
    try {
        OffsetDateTime.parse(iso).atZoneSameInstant(zone).format(saleTimeFormat)
    } catch (_: DateTimeParseException) {
        iso
    }

internal fun formatIsoDate(
    iso: String?,
    zone: ZoneId,
): String {
    if (iso.isNullOrBlank()) return ""
    return try {
        OffsetDateTime.parse(iso).atZoneSameInstant(zone).format(fullDateFormat)
    } catch (_: DateTimeParseException) {
        parseLocalDate(iso)?.format(fullDateFormat) ?: iso
    }
}

internal fun parseLocalDate(value: String): LocalDate? =
    try {
        LocalDate.parse(value)
    } catch (_: DateTimeParseException) {
        null
    }

internal fun operatingStatusRes(status: String?): Int? =
    when (status) {
        "Complete" -> R.string.dashboard_status_complete
        "FilteredActivity" -> R.string.dashboard_status_filtered
        "UnclassifiedExpenses" -> R.string.dashboard_status_unclassified
        else -> null
    }

internal fun limitationRes(code: String): Int? =
    when (code) {
        "purchase-tax-recoverability-unmodeled" -> R.string.dashboard_limit_tax
        "historical-cost-snapshots-preserved" -> R.string.dashboard_limit_cost
        "receipt-cost-corrections-not-revalued" -> R.string.dashboard_limit_reval
        "filtered-activity" -> R.string.dashboard_limit_filtered
        "unclassified-expenses" -> R.string.dashboard_limit_unclassified
        else -> null
    }

internal fun reduceDashboard(
    current: DashboardState,
    action: DashboardAction,
    today: LocalDate,
): Pair<DashboardState, Boolean> =
    when (action) {
        DashboardAction.Refresh -> {
            current to true
        }

        is DashboardAction.SelectPeriod -> {
            val from = if (action.period == DashboardPeriod.Custom && current.customFrom == null) today.minusDays(6) else current.customFrom
            val to = if (action.period == DashboardPeriod.Custom && current.customTo == null) today else current.customTo
            val next =
                current.copy(
                    period = action.period,
                    customFrom = from,
                    customTo = to,
                    alertsPage = 1,
                    selectedBarIndex = null,
                    error = null,
                )
            next.withValidatedRange(today)
        }

        is DashboardAction.SelectCustomDates -> {
            val next =
                current.copy(
                    period = DashboardPeriod.Custom,
                    customFrom = action.from,
                    customTo = action.to,
                    alertsPage = 1,
                    selectedBarIndex = null,
                    error = null,
                )
            next.withValidatedRange(today)
        }

        is DashboardAction.SelectChartMode -> {
            current.copy(chartMode = action.mode, selectedBarIndex = null) to false
        }

        is DashboardAction.SelectBar -> {
            current.copy(selectedBarIndex = action.index) to false
        }

        is DashboardAction.AlertsPage -> {
            current.copy(alertsPage = action.page.coerceAtLeast(1)) to false
        }

        DashboardAction.ToggleDetails -> {
            current.copy(detailsExpanded = !current.detailsExpanded) to false
        }
    }
