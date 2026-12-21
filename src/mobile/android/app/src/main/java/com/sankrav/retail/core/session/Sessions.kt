package com.sankrav.retail.core.session

import com.sankrav.retail.core.api.ApiFailure
import com.sankrav.retail.core.api.MerchantApi
import com.sankrav.retail.core.api.ProtocolFailure
import com.sankrav.retail.core.storage.SecretStore
import com.sankrav.retail.core.storage.StorageFailure
import com.sankrav.retail.core.storage.load
import com.sankrav.retail.core.storage.save
import kotlinx.coroutines.NonCancellable
import kotlinx.coroutines.currentCoroutineContext
import kotlinx.coroutines.ensureActive
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import kotlinx.coroutines.withContext
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.buildJsonObject
import kotlinx.serialization.json.put
import java.io.IOException
import java.security.MessageDigest
import java.time.Clock
import java.time.Instant
import java.util.Base64

@Serializable
private data class Revocation(
    val digest: String,
    val expiresAt: String,
    val replacedBySessionId: String? = null,
) {
    override fun toString() = "Revocation"
}

internal class Sessions(
    private val api: MerchantApi,
    private val store: SecretStore,
    private val clock: Clock,
) {
    private class Live(
        val account: Account,
        val token: String,
        val expiresAt: Instant,
        val credential: Credential,
    )

    private val rotation = Mutex()
    private val revocations = Mutex()
    private var current: Live? = null
    private var epoch = 0L
    private var detached = false

    suspend fun hasSession() = rotation.withLock { current != null }

    suspend fun restore(): Account? =
        rotation.withLock {
            if (requiresMfa()) throw SessionExpired(requireMfa = true)
            if (detached || !store.read(SIGNED_OUT).isNullOrEmpty()) return null
            current?.let { return it.account }
            val saved = store.load<Credential>(KEY) ?: return null
            rotate(saved, null).account
        }

    suspend fun signIn(result: Authentication): Account {
        val (installed, replacing) =
            rotation.withLock {
                val replacing = current != null
                publish(result, null).account to replacing
            }
        if (replacing) {
            retrySignOut()
            rotation.withLock { verify(installed) }
        }
        return installed
    }

    suspend fun requiresMfa(): Boolean = store.read(SIGNED_OUT) == MFA

    // Never install the weak session. Keep only what is needed to retire it after the browser
    // proves the same user. Ending it before the return would terminate the central login.
    suspend fun holdForSetup(result: Authentication) =
        rotation.withLock {
            result.user.id.requireId()
            result.sessionId?.requireId() ?: throw ProtocolFailure()
            if (result.refreshToken.isBlank() || result.refreshTokenExpiresAt.instant() <= clock.instant()) throw ProtocolFailure()
            store.save(HELD, Revocation(hash(result.refreshToken), result.refreshTokenExpiresAt))
        }

    suspend fun releaseSetup(replacement: String? = null) {
        val held =
            rotation.withLock {
                val pending = store.load<Revocation>(HELD) ?: return@withLock false
                enqueue(pending.copy(replacedBySessionId = replacement))
                store.write(HELD, "")
                true
            }
        if (held) retrySignOut()
    }

    suspend fun discard(result: Authentication) {
        val digest = hash(result.refreshToken)
        try {
            rotation.withLock { enqueue(Revocation(digest, result.refreshTokenExpiresAt)) }
        } catch (failure: StorageFailure) {
            if (!revoke(digest)) throw failure
            return
        }
        flush()
    }

    private suspend fun enqueue(item: Revocation) {
        val queue = store.load<List<Revocation>>(QUEUE).orEmpty()
        store.save(QUEUE, queue + item)
    }

    suspend fun logout() {
        var localFailure: StorageFailure? = null
        val old =
            rotation.withLock {
                val departing = current
                current = null
                detached = true
                epoch++
                try {
                    if (departing != null) {
                        departing.credential.refreshToken?.let { token ->
                            enqueue(Revocation(hash(token), departing.credential.expiresAt))
                        }
                    }
                    store.write(SIGNED_OUT, "1")
                    store.write(KEY, "")
                } catch (failure: StorageFailure) {
                    localFailure = failure
                    // A separate marker prevents a surviving credential from restoring on restart.
                    try {
                        store.write(SIGNED_OUT, "1")
                    } catch (_: StorageFailure) {
                        // The UI stays locked until cleanup succeeds, even if storage is entirely unavailable.
                        detached = true
                    }
                }
                departing
            }
        // A local storage failure must not prevent revocation of a known, unconsumed credential.
        if (localFailure == null) flush() else old?.credential?.refreshToken?.let { revoke(hash(it)) }
        localFailure?.let { throw it }
    }

    suspend fun retrySignOut() {
        try {
            flush()
        } catch (_: StorageFailure) {
            // Retry the encrypted queue on the next resume.
            return
        }
    }

    suspend fun beforeLogin(): Boolean {
        flush()
        return !store.read(SIGNED_OUT).isNullOrEmpty() || store.load<List<Revocation>>(QUEUE).orEmpty().isNotEmpty()
    }

    suspend fun flush() =
        revocations.withLock {
            val queue = rotation.withLock { store.load<List<Revocation>>(QUEUE) } ?: return@withLock
            val delivered =
                queue.filter {
                    !it.expiresAt.instant().isAfter(clock.instant()) || revoke(it.digest, it.replacedBySessionId)
                }
            if (delivered.isNotEmpty()) {
                rotation.withLock { removeDelivered(delivered.toSet()) }
            }
        }

    private suspend fun removeDelivered(delivered: Set<Revocation>) {
        val remaining = store.load<List<Revocation>>(QUEUE).orEmpty() - delivered
        if (remaining.isEmpty()) store.write(QUEUE, "") else store.save(QUEUE, remaining)
    }

    private fun hash(token: String): String =
        Base64.getUrlEncoder().withoutPadding().encodeToString(MessageDigest.getInstance("SHA-256").digest(token.encodeToByteArray()))

    private suspend fun revoke(
        digest: String,
        replacement: String? = null,
    ): Boolean {
        val body =
            buildJsonObject {
                put("refreshTokenHash", digest)
                replacement?.let { put("replacedBySessionId", it) }
            }
        return try {
            api.exchange("auth/token/revoke", null, body.toString())
            true
        } catch (failure: ApiFailure) {
            failure.status in setOf(400, 401, 404)
        } catch (_: IOException) {
            false
        }
    }

    private suspend fun <T> authoritative(
        account: Account,
        action: suspend () -> T,
    ): T {
        val result =
            try {
                action()
            } catch (failure: ApiFailure) {
                if (failure.status == 401) {
                    rotation.withLock {
                        verify(account)
                        current = null
                        detached = true
                        epoch++
                        store.write(KEY, "")
                    }
                }
                throw failure
            }
        rotation.withLock { verify(account) }
        return result
    }

    suspend fun <T> read(
        account: Account,
        query: suspend (String) -> T,
    ): T {
        val original = ticket(account)
        currentCoroutineContext().ensureActive()
        return authoritative(account) {
            try {
                query(original.token)
            } catch (failure: ApiFailure) {
                if (failure.status != 401) throw failure
                val successor =
                    rotation.withLock {
                        val live = verify(account)
                        if (live === original) rotate(live.credential, account) else live
                    }
                currentCoroutineContext().ensureActive()
                query(successor.token)
            }
        }
    }

    suspend fun <T> send(
        account: Account,
        command: suspend (String) -> T,
    ): T {
        val original = ticket(account)
        currentCoroutineContext().ensureActive()
        return authoritative(account) { command(original.token) }
    }

    suspend fun select(
        account: Account,
        shopId: String,
    ): Account {
        val body = buildJsonObject { put("shopId", shopId.requireId()) }
        val response = send(account) { api.post<ChangedScope>("shops/switch", body, it) }
        if (response.activeShopId != shopId) throw ProtocolFailure()
        return replace(account, response)
    }

    suspend fun replace(
        account: Account,
        scope: ChangedScope,
    ): Account =
        rotation.withLock {
            val live = verify(account)
            val selected = scope.activeShopId?.requireId() ?: throw ProtocolFailure()
            val shops = scope.shops.validate(selected)
            val expiresAt = scope.accessTokenExpiresAt.instant()
            if (!scope.accessToken.headerSafe() || !expiresAt.isAfter(clock.instant())) throw ProtocolFailure()
            val credential = live.credential.copy(activeShopId = selected)
            val changed = account.copy(activeShopId = selected, shops = shops, epoch = ++epoch)
            store.save(KEY, credential)
            current = Live(changed, scope.accessToken, expiresAt, credential)
            changed
        }

    private suspend fun ticket(account: Account): Live =
        rotation.withLock {
            val live = verify(account)
            if (live.expiresAt.isAfter(clock.instant().plusSeconds(30))) live else rotate(live.credential, account)
        }

    private fun verify(account: Account): Live {
        val live = current ?: throw SessionExpired()
        if (live.account.epoch != account.epoch || live.account.userId != account.userId) throw ScopeChanged()
        return live
    }

    private suspend fun rotate(
        old: Credential,
        scope: Account?,
    ): Live {
        // The mutex belongs to the session. Cancelling a screen must not interrupt the bounded
        // one-use exchange between writing the pending marker and committing the successor.
        currentCoroutineContext().ensureActive()
        return withContext(NonCancellable) { exchange(old, scope) }
    }

    private suspend fun exchange(
        old: Credential,
        scope: Account?,
    ): Live {
        val token = old.refreshToken
        if (token.isNullOrBlank() || !old.expiresAt.instant().isAfter(clock.instant())) {
            current = null
            throw SessionExpired()
        }
        // The marker replaces the one-use token before the request. Death at any later point requires online login.
        val prior = current
        store.save(KEY, old.copy(refreshToken = null))
        current = null
        val body =
            buildJsonObject {
                put("refreshToken", token)
                old.activeShopId?.let { put("activeShopId", it) }
            }
        val result =
            try {
                api.post<Authentication>("auth/token/refresh", body)
            } catch (_: IOException) {
                throw SessionExpired()
            } catch (_: ProtocolFailure) {
                throw SessionExpired()
            } catch (failure: ApiFailure) {
                refused(failure, old, prior, token)
            }
        if (!old.accepts(result)) {
            throw SessionExpired()
        }
        if (scope != null) {
            val next = result.shops?.singleOrNull { it.shopId == result.activeShopId }
            if (result.activeShopId != scope.activeShopId || next?.role != scope.activeShop?.role) throw SessionExpired()
        }
        return publish(result, scope)
    }

    private suspend fun refused(
        failure: ApiFailure,
        old: Credential,
        prior: Live?,
        token: String,
    ): Nothing {
        if (failure.paused()) {
            store.save(KEY, old)
            current = prior
            throw failure
        }
        if (failure.status == 403 && failure.code == "Account.SecondFactorNeeded") {
            detached = true
            val item = Revocation(hash(token), old.expiresAt)
            enqueue(item)
            store.write(SIGNED_OUT, MFA)
            store.write(KEY, "")
            if (revoke(item.digest)) removeDelivered(setOf(item))
            throw SessionExpired(requireMfa = true)
        }
        throw SessionExpired()
    }

    private suspend fun publish(
        response: Authentication,
        previous: Account?,
    ): Live {
        val userId = response.user.id.requireId()
        val sessionId = response.sessionId?.requireId() ?: throw ProtocolFailure()
        val shops = response.shops?.validate(response.activeShopId) ?: throw ProtocolFailure()
        val now = clock.instant()
        val accessEnd = response.accessTokenExpiresAt.instant()
        if (!response.accessToken.headerSafe() || response.refreshToken.isBlank() ||
            !accessEnd.isAfter(now) || !response.refreshTokenExpiresAt.instant().isAfter(now)
        ) {
            throw ProtocolFailure()
        }
        val credential = Credential(userId, sessionId, response.activeShopId, response.refreshTokenExpiresAt, response.refreshToken)
        val account = Account(userId, sessionId, response.activeShopId, shops, previous?.epoch ?: ++epoch)
        retirePrevious(credential)
        store.save(KEY, credential)
        if (previous == null && !store.read(SIGNED_OUT).isNullOrEmpty()) store.write(SIGNED_OUT, "")
        detached = false
        return Live(account, response.accessToken, accessEnd, credential).also { current = it }
    }

    private suspend fun retirePrevious(replacement: Credential) {
        val prior = current?.credential ?: return
        val token = prior.refreshToken ?: return
        if (prior.sessionId != replacement.sessionId && token != replacement.refreshToken) {
            enqueue(Revocation(hash(token), prior.expiresAt, replacement.sessionId))
        }
    }

    private fun Credential.accepts(result: Authentication) =
        result.user.id == userId && sessionId != null && sessionId == result.sessionId && result.refreshToken != refreshToken

    private fun ApiFailure.paused() = status == 503 && code == "Account.AccessUnavailable"

    private fun String.headerSafe() = isNotEmpty() && all { it.code in 33..126 }

    private companion object {
        const val HELD = "account-first-shop"
        const val QUEUE = "session-revoke-v1"
        const val MFA = "mfa"
        const val KEY = "session-v1"
        const val SIGNED_OUT = "session-logout-v1"
    }
}
