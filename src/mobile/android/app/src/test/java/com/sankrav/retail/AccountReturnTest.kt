package com.sankrav.retail

import com.sankrav.retail.core.api.ApiFailure
import com.sankrav.retail.core.api.ProtocolFailure
import com.sankrav.retail.core.session.SessionExpired
import com.sankrav.retail.core.session.Sessions
import com.sankrav.retail.core.ui.Problem
import com.sankrav.retail.core.ui.safeProblem
import com.sankrav.retail.features.auth.Arrival
import com.sankrav.retail.features.auth.AuthenticationFlow
import com.sankrav.retail.features.auth.OwnerAction
import kotlinx.coroutines.runBlocking
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test
import java.net.URI
import java.security.MessageDigest
import java.util.Base64

internal class AccountReturnTest {
    private val attempt = "A".repeat(43)
    private val origin = BuildConfig.MERCHANT_API.removeSuffix("/api/")
    private val code = "B".repeat(43)
    private val link = "$origin/app-return/android#$code"
    private val start = "$origin/app-sign-in?attempt=$attempt"

    private fun started(url: String = start) = """{"attempt":"$attempt","signInUrl":"$url","expiresAt":"2030-02-10T00:05:00Z"}"""

    private fun setup(url: String = start) =
        MerchantHarness().apply {
            enqueue(started(url))
        }

    @Test
    fun returnRequiresTheRegisteredHttpsOriginWithoutAPort() {
        assertEquals("https://${URI(origin).host}", origin)
        assertTrue(AuthenticationFlow.isReturn(link))
        assertFalse(AuthenticationFlow.isReturn("$origin:8443/app-return/android#$code"))
    }

    @Test
    fun restoredVerifierAndInstallationAreBoundAndReturnIsSpentExactlyOnce() =
        runBlocking {
            setup().use { test ->
                assertNull(test.auth.finish(link))
                assertEquals(start, test.auth.begin(OwnerAction()))
                val request = test.expect("POST", "identity/app/start").json()
                assertEquals("true", request.field("requireMfa"))
                val sessions = Sessions(test.api, test.secrets, test.clock)
                val cold = AuthenticationFlow(test.api, sessions, test.clock, test.secrets)
                assertNull(cold.finish(link.replace("android", "ios")))
                assertNull(cold.finish(link.replace(origin, "$origin.evil")))
                test.enqueue("""{"outcome":"signed-in","session":${test.fixture.getValue("login")}}""")
                assertEquals(SHOP_ID, (cold.finish(link) as Arrival).account.activeShopId)
                val body = test.expect("POST", "identity/app/complete").json()
                assertEquals(code, body.field("returnCode"))
                assertEquals(request.field("installationId"), body.field("installationId"))
                val digest = MessageDigest.getInstance("SHA-256").digest(body.field("verifier").encodeToByteArray())
                assertEquals(request.field("challenge"), Base64.getUrlEncoder().withoutPadding().encodeToString(digest))
                assertFalse(test.secrets.contains(body.field("verifier")))
                assertNull(cold.finish(link))
                assertEquals(2, test.server.requestCount)
            }
        }

    @Test
    fun rejectUntrustedNavigationAndCanceledReturns() =
        runBlocking {
            setup("https://unexpected.test").use { test ->
                expectFailure<ProtocolFailure> { test.auth.begin() }
                assertNull(test.auth.finish(link))
            }
            setup().use { test ->
                test.auth.begin()
                test.auth.cancel()
                assertNull(test.auth.finish(link))
                assertEquals(1, test.server.requestCount)
            }
        }

    @Test
    fun mismatchedOwnerQueuesOnlyTheRejectedSessionForRevocation() =
        runBlocking {
            setup().use { test ->
                val prior =
                    test.sessions.signIn(
                        test.login.copy(
                            user =
                                com.sankrav.retail.core.session
                                    .UserIdentity(OTHER_ID),
                            sessionId = OTHER_ID,
                            refreshToken = "prior",
                        ),
                    )
                test.auth.begin(OwnerAction(prior.userId, SHOP_ID))
                test.enqueue("""{"outcome":"signed-in","session":${test.fixture.getValue("login")}}""")
                test.drop()
                assertEquals(R.string.access_denied, expectFailure<Problem> { test.auth.finish(link) }.messageId)
                assertEquals(prior, test.sessions.restore())
                assertFalse(test.secrets.contains(test.login.refreshToken))
                test.expect("POST", "identity/app/start")
                test.expect("POST", "identity/app/complete")
                val expected = MessageDigest.getInstance("SHA-256").digest(test.login.refreshToken.encodeToByteArray())
                val rejected = test.expect("POST", "auth/token/revoke").json()
                assertTrue(rejected.field("refreshTokenHash") == Base64.getUrlEncoder().withoutPadding().encodeToString(expected))
                test.enqueue("", 204)
                test.sessions.flush()
                assertTrue(test.expect("POST", "auth/token/revoke").json() == rejected)
            }
        }

    @Test
    fun strongerLoginRevokesTheOldSessionAndBindsTheSuccessorEvenOnRetry() =
        runBlocking {
            MerchantHarness().use { test ->
                test.sessions.signIn(test.login)
                test.drop()
                val replacement = test.sessions.signIn(test.login.copy(sessionId = OTHER_ID, refreshToken = "successor"))
                assertEquals(replacement, test.sessions.restore())
                val body = test.expect("POST", "auth/token/revoke").json()
                assertEquals(OTHER_ID, body.field("replacedBySessionId"))
                assertEquals(setOf("refreshTokenHash", "replacedBySessionId"), body.keys)
                assertFalse(test.secrets.contains(test.login.refreshToken))
                test.enqueue("", 204)
                Sessions(test.api, test.secrets, test.clock).flush()
                assertTrue(test.expect("POST", "auth/token/revoke").json() == body)
            }
        }

    @Test
    fun promotionOnRefreshRevokesTheWeakSessionAndGuidesTheNextLogin() =
        runBlocking {
            MerchantHarness().use { test ->
                test.sessions.signIn(test.login)
                val cold = Sessions(test.api, test.secrets, test.clock)
                test.fail("Account.SecondFactorNeeded", 403)
                test.enqueue("", 204)
                assertEquals(R.string.account_mfa, expectFailure<SessionExpired> { cold.restore() }.problem.messageId)
                test.expect("POST", "auth/token/refresh")
                assertEquals(setOf("refreshTokenHash"), test.expect("POST", "auth/token/revoke").json().keys)
                assertFalse(cold.hasSession())
                assertFalse(test.secrets.contains(test.login.refreshToken))
                test.enqueue(started())
                AuthenticationFlow(test.api, cold, test.clock, test.secrets).begin()
                assertEquals("true", test.expect("POST", "identity/app/start").json().field("requireMfa"))
            }
        }

    @Test
    fun unavailableRegistrationLeavesNoAttemptAndRetryCanRequestEmailVerification() =
        runBlocking {
            MerchantHarness().use { test ->
                test.fail("Account.AccessUnavailable", 503)
                val failure = expectFailure<ApiFailure> { test.auth.begin() }
                assertEquals(R.string.account_unavailable, failure.safeProblem().messageId)
                assertNull(test.auth.finish(link))
                assertNull(test.sessions.restore())
                test.enqueue(started())
                assertEquals(start, test.auth.begin())
                test.enqueue("""{"outcome":"email-needed"}""")
                assertEquals(R.string.account_email, expectFailure<Problem> { test.auth.finish(link) }.messageId)
                test.expect("POST", "identity/app/start")
                test.expect("POST", "identity/app/start")
                test.expect("POST", "identity/app/complete")
                assertNull(test.sessions.restore())
            }
        }

    @Test
    fun outcomesNeverPublishCredentials() =
        runBlocking {
            val outcomes =
                mapOf(
                    "restart" to R.string.account_restart,
                    "second-factor-needed" to R.string.account_mfa,
                    "access-denied" to R.string.access_denied,
                    "email-needed" to R.string.account_email,
                    "unavailable" to R.string.account_unavailable,
                )
            for ((outcome, message) in outcomes) {
                setup().use { test ->
                    test.auth.begin()
                    test.enqueue("""{"outcome":"$outcome"}""")
                    assertEquals(message, expectFailure<Problem> { test.auth.finish(link) }.messageId)
                    assertNull(test.sessions.restore())
                }
            }
        }

    @Test
    fun pausedRotationKeepsCredentialAndOfflineSignOutIsRetried() =
        runBlocking {
            setup().use { test ->
                test.auth.begin()
                test.owner()
                test.fail("Account.AccessUnavailable", 503)
                val cold = Sessions(test.api, test.secrets, test.clock)
                expectFailure<ApiFailure> { cold.restore() }
                assertTrue(test.secrets.contains(test.login.refreshToken))
                test.drop()
                test.sessions.logout()
                assertFalse(test.secrets.contains(test.login.refreshToken))
                assertNull(cold.restore())
                test.enqueue("", 204)
                assertTrue(cold.beforeLogin())
                assertFalse(test.secrets.contains(test.login.refreshToken))
            }
        }
}
