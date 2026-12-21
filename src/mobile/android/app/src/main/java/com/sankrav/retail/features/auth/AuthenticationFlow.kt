package com.sankrav.retail.features.auth

import com.sankrav.retail.BuildConfig
import com.sankrav.retail.R
import com.sankrav.retail.core.api.MerchantApi
import com.sankrav.retail.core.api.ProtocolFailure
import com.sankrav.retail.core.session.Account
import com.sankrav.retail.core.session.Authentication
import com.sankrav.retail.core.session.Sessions
import com.sankrav.retail.core.session.instant
import com.sankrav.retail.core.storage.SecretStore
import com.sankrav.retail.core.storage.load
import com.sankrav.retail.core.storage.save
import com.sankrav.retail.core.ui.Problem
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.buildJsonObject
import kotlinx.serialization.json.put
import java.security.MessageDigest
import java.security.SecureRandom
import java.time.Clock
import java.util.Base64
import java.util.UUID

@Serializable
private class Pending(
    val attempt: String,
    val verifier: String,
    val installation: String,
    val deadline: Long,
    val owner: OwnerAction?,
)

@Serializable
internal class OwnerAction(
    val user: String? = null,
    val shop: String? = null,
    val firstShop: Boolean = false,
)

@Serializable
private class Started(
    val attempt: String,
    val signInUrl: String,
    val expiresAt: String,
)

@Serializable
private class Result(
    val outcome: String,
    val session: Authentication? = null,
)

@Serializable
private class Bootstrap(
    val accountPortal: String,
)

internal sealed interface LoginReturn

internal class GuideFirstShop(
    val url: String,
) : LoginReturn

internal class Arrival(
    val account: Account,
    val owner: OwnerAction?,
) : LoginReturn

internal class AuthenticationFlow(
    private val api: MerchantApi,
    private val sessions: Sessions,
    private val clock: Clock,
    private val store: SecretStore,
) {
    private val lock = Mutex()
    private val origin = BuildConfig.MERCHANT_API.removeSuffix("/api/")

    suspend fun launch(
        action: AuthAction,
        guidance: Int?,
    ): String =
        when (action) {
            AuthAction.OpenPortal -> portal()
            AuthAction.Submit -> begin(if (guidance == R.string.account_mfa) OwnerAction() else null)
        }

    suspend fun portal(): String {
        val url = api.get<Bootstrap>("identity/bootstrap").accountPortal
        if (!url.matches(Regex("https://[A-Za-z0-9.-]+(:[0-9]+)?/?"))) throw ProtocolFailure()
        return url
    }

    suspend fun begin(owner: OwnerAction? = null): String =
        lock.withLock {
            sessions.releaseSetup()
            startLocked(owner)
        }

    private suspend fun startLocked(owner: OwnerAction?): String {
        store.write(PENDING, "")
        val id = store.read(INSTALLATION) ?: UUID.randomUUID().toString().also { store.write(INSTALLATION, it) }
        val verifier = encode(ByteArray(32).also { SecureRandom().nextBytes(it) })
        val fresh = owner?.firstShop != true && sessions.beforeLogin()
        val body =
            buildJsonObject {
                put("channel", "android")
                put("challenge", digest(verifier))
                put("installationId", id)
                put("requireMfa", owner != null || sessions.requiresMfa())
                put("forceFresh", fresh || owner?.firstShop == false)
            }
        val now = clock.instant()
        val reply = api.post<Started>("identity/app/start", body)
        if (!reply.attempt.matches(TOKEN) || reply.signInUrl != "$origin/app-sign-in?attempt=${reply.attempt}") {
            throw ProtocolFailure()
        }
        val deadline = minOf(now.plusSeconds(300), reply.expiresAt.instant())
        if (deadline <= now) throw ProtocolFailure()
        store.save(PENDING, Pending(reply.attempt, verifier, id, deadline.toEpochMilli(), owner))
        return reply.signInUrl
    }

    suspend fun cancel() =
        lock.withLock {
            store.write(PENDING, "")
            sessions.releaseSetup()
        }

    suspend fun finish(link: String): LoginReturn? =
        lock.withLock {
            val prefix = "$origin/app-return/android#"
            if (!link.startsWith(prefix)) return null
            val code = link.removePrefix(prefix)
            if (!code.matches(TOKEN) || store.read(LAST_RETURN) == digest(code)) return null
            val pending = store.load<Pending>(PENDING) ?: return null
            // Spend locally before the one-shot POST. A duplicate must not consume a later MFA attempt.
            store.write(LAST_RETURN, digest(code))
            store.write(PENDING, "")
            if (pending.deadline <= clock.millis() || pending.installation != store.read(INSTALLATION)) {
                sessions.releaseSetup()
                throw Problem(R.string.account_restart)
            }
            try {
                complete(code, pending)
            } finally {
                if (pending.owner?.firstShop == true) sessions.releaseSetup()
            }
        }

    private suspend fun complete(
        code: String,
        pending: Pending,
    ): LoginReturn {
        val body =
            buildJsonObject {
                put("attempt", pending.attempt)
                put("returnCode", code)
                put("verifier", pending.verifier)
                put("installationId", pending.installation)
            }
        val result = api.post<Result>("identity/app/complete", body)
        if (pending.deadline <= clock.millis()) {
            result.session?.let { sessions.discard(it) }
            throw Problem(R.string.account_restart)
        }
        return when (result.outcome) {
            "signed-in" -> accept(result, pending.owner)
            "second-factor-needed" -> throw Problem(R.string.account_mfa)
            "email-needed" -> throw Problem(R.string.account_email)
            "access-denied" -> throw Problem(R.string.access_denied)
            "unavailable" -> throw Problem(R.string.account_unavailable)
            "restart" -> throw Problem(R.string.account_restart)
            else -> throw ProtocolFailure()
        }
    }

    private suspend fun accept(
        result: Result,
        owner: OwnerAction?,
    ): LoginReturn {
        val response = result.session ?: throw ProtocolFailure()
        if (owner?.user != null && owner.user != response.user.id) {
            sessions.discard(response)
            throw Problem(R.string.access_denied)
        }
        if (owner?.firstShop == true) {
            if (!response.ownerVerified) {
                sessions.discard(response)
                throw Problem(R.string.access_denied)
            }
            val account = sessions.signIn(response)
            sessions.releaseSetup(account.sessionId)
            return Arrival(account, null)
        }
        if (response.activeShopId == null && response.shops?.isEmpty() == true && !response.ownerVerified) {
            if (owner != null) {
                sessions.discard(response)
                throw Problem(R.string.access_denied)
            }
            sessions.holdForSetup(response)
            var staged = false
            try {
                val url = startLocked(OwnerAction(response.user.id, firstShop = true))
                staged = true
                return GuideFirstShop(url)
            } finally {
                if (!staged) sessions.releaseSetup()
            }
        }
        return Arrival(sessions.signIn(response), owner)
    }

    private fun encode(bytes: ByteArray) = Base64.getUrlEncoder().withoutPadding().encodeToString(bytes)

    private fun digest(value: String) = encode(MessageDigest.getInstance("SHA-256").digest(value.encodeToByteArray()))

    companion object {
        fun isReturn(link: String): Boolean {
            val prefix = BuildConfig.MERCHANT_API.removeSuffix("/api/") + "/app-return/android#"
            return link.startsWith(prefix) && link.removePrefix(prefix).matches(TOKEN)
        }

        private const val INSTALLATION = "account-device"
        private const val PENDING = "account-pending"
        private const val LAST_RETURN = "account-spent"
        private val TOKEN = Regex("[A-Za-z0-9_-]{43}")
    }
}
