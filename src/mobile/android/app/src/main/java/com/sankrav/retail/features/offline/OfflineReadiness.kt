package com.sankrav.retail.features.offline

import com.sankrav.retail.R
import com.sankrav.retail.core.session.Account
import java.math.BigDecimal

internal data class ReservationScope(
    val userId: String,
    val shopId: String,
    val sessionId: String,
)

// Role and identity are necessary, never sufficient. This release cannot provision a signed permit or issue.
internal fun offlineRestriction(
    account: Account,
    reservation: ReservationScope? = null,
): Int {
    if (account.activeShop?.role !in setOf("Owner", "Manager")) return R.string.offline_role
    if (account.sessionId.isNullOrBlank()) return R.string.offline_session
    if (reservation != null && (
            reservation.userId != account.userId ||
                reservation.shopId != account.activeShopId || reservation.sessionId != account.sessionId
        )
    ) {
        return R.string.offline_session
    }
    return R.string.offline_not_ready
}

internal object InvoiceUnits {
    const val GRANT_TYPE = "sankrav-retail-offline-grant+v1"
    const val PERMIT_TYPE = "sankrav-retail-offline-permit+v1"

    fun exact(
        decimal: String,
        scale: Int,
    ): Long? {
        if (scale !in 0..3 || decimal.length > 48 || !decimal.matches(Regex("-?[0-9]+(?:[.][0-9]+)?"))) return null
        return try {
            BigDecimal(decimal).movePointRight(scale).longValueExact()
        } catch (_: ArithmeticException) {
            null
        }
    }

    fun wire(
        units: Long,
        scale: Int,
    ): String {
        require(scale in 0..3) { "Unsupported invoice scale" }
        return BigDecimal.valueOf(units, scale).toPlainString()
    }
}
