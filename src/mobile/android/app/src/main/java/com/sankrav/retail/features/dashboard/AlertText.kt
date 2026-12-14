package com.sankrav.retail.features.dashboard

import com.sankrav.retail.R
import java.time.LocalDate
import java.time.format.DateTimeFormatter
import java.time.format.DateTimeParseException
import java.util.Locale

// The API supplies one English sentence. Translate only recognized shapes, keeping
// merchant text verbatim. No authorization, routing or calculations depend on it.
internal fun DashboardAlertDto.displayMessage(label: (Int) -> String): String =
    when (alertType) {
        "LowStock" -> stockDetail(message, label)
        "ExpiringBatch" -> expiryDetail(message, label)
        "PendingPurchaseOrder" -> orderDetail(message, label)
        else -> message
    }

private fun stockDetail(
    text: String,
    label: (Int) -> String,
): String {
    val parts = STOCK.matchEntire(text)?.groupValues ?: return text
    return "${parts[1]} · ${label(R.string.alert_stock)} ${parts[2]} · ${label(R.string.alert_reorder)} ${parts[3]}"
}

private fun expiryDetail(
    text: String,
    label: (Int) -> String,
): String {
    val parts = BATCH.matchEntire(text)?.groupValues ?: return text
    val expiry =
        if (parts[3] == "today") {
            label(R.string.alert_expires_today)
        } else {
            val day =
                try {
                    LocalDate.parse(parts[4], DateTimeFormatter.ofPattern("d MMM yyyy", Locale.ENGLISH))
                } catch (_: DateTimeParseException) {
                    return text
                }
            "${label(R.string.alert_expiry)} ${formatLocalDate(day)}"
        }
    return "${parts[1]} · ${label(R.string.alert_batch)} ${parts[2]} · $expiry"
}

private fun orderDetail(
    text: String,
    label: (Int) -> String,
): String {
    val parts = ORDER.matchEntire(text)?.groupValues ?: return text
    val key = if (parts[3].startsWith("has")) R.string.alert_part_received else R.string.alert_pending_order
    val supplier = if (parts[2].isBlank()) "" else " · ${label(R.string.alert_supplier)} ${parts[2]}"
    return "${parts[1]}$supplier · ${label(key)}"
}

private val STOCK = Regex("""(.+) is running low \(([-\d.,]+) remaining, reorder at ([-\d.,]+)\)\.""")
private val BATCH = Regex("""(.+) batch (.+) expires (today|on (.+))\.""")
private val ORDER = Regex("""(.+?)(?: from (.+))? (has been partially received|is waiting for goods receipt)\.""")
