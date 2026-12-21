package com.sankrav.retail.core.session

import com.sankrav.retail.R
import com.sankrav.retail.core.api.ProtocolFailure
import com.sankrav.retail.core.ui.Problem
import kotlinx.serialization.Serializable
import java.time.DateTimeException
import java.time.Instant
import java.time.OffsetDateTime
import java.time.ZoneId
import java.time.format.DateTimeParseException

@Serializable
internal data class Shop(
    val shopId: String,
    val shopName: String,
    val role: String,
    val businessTimeZoneId: String = "Asia/Kolkata",
) {
    val zone: ZoneId
        get() =
            try {
                ZoneId.of(businessTimeZoneId)
            } catch (_: DateTimeException) {
                throw ProtocolFailure()
            }
}

internal data class Account(
    val userId: String,
    val sessionId: String?,
    val activeShopId: String?,
    val shops: List<Shop>,
    val epoch: Long,
) {
    val activeShop: Shop? get() = shops.singleOrNull { it.shopId == activeShopId }
}

@Serializable
internal class UserIdentity(
    val id: String,
)

@Serializable
internal data class Authentication(
    val accessToken: String,
    val refreshToken: String,
    val accessTokenExpiresAt: String,
    val refreshTokenExpiresAt: String,
    val user: UserIdentity,
    val activeShopId: String? = null,
    val shops: List<Shop>?,
    val sessionId: String? = null,
    val ownerVerified: Boolean = false,
) {
    override fun toString() = "Authentication"
}

@Serializable
internal class ChangedScope(
    val accessToken: String,
    val accessTokenExpiresAt: String,
    val activeShopId: String?,
    val shops: List<Shop>,
)

@Serializable
internal data class Credential(
    val userId: String,
    val sessionId: String?,
    val activeShopId: String?,
    val expiresAt: String,
    val refreshToken: String?,
) {
    override fun toString() = "Credential"
}

internal class SessionExpired(
    requireMfa: Boolean = false,
) : Exception("Online sign-in required") {
    val problem = Problem(if (requireMfa) R.string.account_mfa else R.string.session_expired)
}

internal class ScopeChanged : Exception("Account scope changed")

internal fun String.instant(): Instant =
    try {
        OffsetDateTime.parse(this).toInstant()
    } catch (_: DateTimeParseException) {
        throw ProtocolFailure()
    }

private val identifier = Regex("[a-fA-F0-9]{8}-(?:[a-fA-F0-9]{4}-){3}[a-fA-F0-9]{12}")

internal fun String.requireId(): String {
    if (!matches(identifier) || all { it == '0' || it == '-' }) throw ProtocolFailure()
    return this
}

internal fun List<Shop>.validate(activeShopId: String?): List<Shop> {
    if (map { it.shopId.requireId() }.distinct().size != size) throw ProtocolFailure()
    if (activeShopId != null && none { it.shopId == activeShopId }) throw ProtocolFailure()
    if (any { it.shopName.isBlank() || it.role !in setOf("Owner", "Manager", "Staff") }) throw ProtocolFailure()
    forEach { it.zone }
    return this
}
