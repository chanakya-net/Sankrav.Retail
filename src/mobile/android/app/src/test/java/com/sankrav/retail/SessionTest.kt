package com.sankrav.retail

import com.sankrav.retail.core.api.ApiFailure
import com.sankrav.retail.core.api.ProtocolFailure
import com.sankrav.retail.core.api.merchantJson
import com.sankrav.retail.core.session.ScopeChanged
import com.sankrav.retail.core.session.SessionExpired
import com.sankrav.retail.core.session.Sessions
import com.sankrav.retail.core.storage.StorageFailure
import com.sankrav.retail.core.ui.Problem
import com.sankrav.retail.features.auth.AuthStep
import com.sankrav.retail.features.auth.Challenge
import kotlinx.coroutines.CompletableDeferred
import kotlinx.coroutines.async
import kotlinx.coroutines.awaitAll
import kotlinx.coroutines.runBlocking
import mockwebserver3.MockResponse
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test
import java.time.Instant

internal class SessionTest {
    private fun setup() = MerchantHarness()

    @Test
    fun concurrentReadersRotateOnlyOnceAndPublishAfterDurableSave() =
        runBlocking {
            setup().use { test ->
                val expired = test.login.copy(accessTokenExpiresAt = "2030-02-10T00:00:10Z")
                val account = test.sessions.signIn(expired)
                val successor = test.login.copy(refreshToken = "successor", accessToken = "updated")
                test.enqueue(merchantJson.encodeToString(successor))
                val observed =
                    List(8) {
                        async {
                            test.sessions.read(account) { token -> token == "updated" && test.secrets.contains("successor") }
                        }
                    }.awaitAll()
                assertTrue(observed.all { it })
                val request = test.expect("POST", "auth/token/refresh")
                assertEquals(SHOP_ID, request.json().field("activeShopId"))
                assertEquals(1, test.server.requestCount)
                assertFalse(test.secrets.contains("fixture-refresh"))
            }
        }

    @Test
    fun interruptedSuccessorSaveCanNeverReplayEvenOnRestart() =
        runBlocking {
            setup().use { test ->
                test.owner()
                test.secrets.failWrite = { it.contains("successor") }
                test.enqueue(merchantJson.encodeToString(test.login.copy(refreshToken = "successor")))
                val restarted = Sessions(test.api, test.secrets, test.clock)
                expectFailure<StorageFailure> { restarted.restore() }
                assertFalse(restarted.hasSession())
                assertFalse(test.secrets.contains("fixture-refresh"))
                expectFailure<SessionExpired> { Sessions(test.api, test.secrets, test.clock).restore() }
                assertEquals(1, test.server.requestCount)
            }
        }

    @Test
    fun malformedAuthorityAndUnchangedOrWrongSessionCredentialsAreRejected() =
        runBlocking {
            setup().use { test ->
                listOf(
                    test.login.copy(sessionId = null),
                    test.login.copy(sessionId = "00000000-0000-0000-0000-000000000000"),
                    test.login.copy(accessToken = "value\r\nbad"),
                    test.login.copy(activeShopId = OTHER_ID),
                    test.login.copy(shops = null),
                    test.login.copy(refreshTokenExpiresAt = ACTIVATED),
                ).forEach { invalid ->
                    expectFailure<ProtocolFailure> { test.sessions.signIn(invalid) }
                    assertNull(test.sessions.restore())
                }
                listOf(test.login, test.login.copy(refreshToken = "changed", sessionId = OTHER_ID)).forEach { invalid ->
                    test.owner()
                    test.enqueue(merchantJson.encodeToString(invalid))
                    val restored = Sessions(test.api, test.secrets, test.clock)
                    expectFailure<SessionExpired> { restored.restore() }
                    assertFalse(restored.hasSession())
                }
            }
        }

    @Test
    fun signOutDiscardsLateResponsesAndNeverRestoresAfterLostRevocation() =
        runBlocking {
            setup().use { test ->
                val owner = test.owner()
                val started = CompletableDeferred<Unit>()
                val release = CompletableDeferred<Unit>()
                val earlier =
                    async {
                        expectFailure<ScopeChanged> {
                            test.sessions.read(owner) {
                                started.complete(Unit)
                                release.await()
                            }
                        }
                    }
                started.await()
                test.drop()
                test.sessions.logout()
                assertNull(Sessions(test.api, test.secrets, test.clock).restore())
                test.sessions.signIn(test.login.copy(sessionId = OTHER_ID))
                release.complete(Unit)
                earlier.await()
                assertEquals(1, test.server.requestCount)
            }
        }

    @Test
    fun revokeStillRunsOnceWhenStorageCannotForgetTheCredential() =
        runBlocking {
            setup().use { test ->
                test.owner()
                test.secrets.failWrite = { true }
                test.drop()
                expectFailure<StorageFailure> { test.sessions.logout() }
                test.expect("POST", "auth/token/revoke")
                assertNull(test.sessions.restore())
                assertEquals(1, test.server.requestCount)
            }
        }

    @Test
    fun terminalUnauthorizedOnWriteClearsAuthorityWithoutReposting() =
        runBlocking {
            setup().use { test ->
                val owner = test.owner()
                test.fail("Auth.SessionInvalidated", 401)
                expectFailure<ApiFailure> { test.auth.requestDeletion(owner) }
                val deletion = test.expect("POST", "auth/account-deletion-requests")
                assertEquals("true", deletion.json().field("confirmed"))
                assertFalse(test.sessions.hasSession())
                assertNull(Sessions(test.api, test.secrets, test.clock).restore())
                assertEquals(1, test.server.requestCount)
            }
        }

    @Test
    fun blockedPhoneOrExpiredCodeNeverSendsAPasswordOrChallenge() =
        runBlocking {
            setup().use { test ->
                val state = test.credentials.open(AuthStep.PhoneLogin).copy(phone = "9876543210")
                test.enqueue("""{"enabled":false}""")
                expectFailure<Problem> { test.auth.requestCode(state, test.auth.phoneAvailable()) }
                test.expect("GET", "auth/phone/availability")
                test.enqueue(
                    """{"challengeId":"$OTHER_ID","maskedDestination":"***10","resendAllowedAt":"$ENDS","expiresAt":"$ACTIVATED"}""",
                    202,
                )
                val receipt = test.auth.requestCode(state, true)
                val request = test.expect("POST", "auth/phone/login/request")
                assertEquals(setOf("phoneNumber"), request.json().keys)
                assertEquals("+919876543210", request.json().field("phoneNumber"))
                expectFailure<Problem> { test.auth.requestCode(receipt, true) }
                expectFailure<Problem> { test.auth.verifyPhone(receipt.copy(code = "123456"), true) }
                assertEquals(2, test.server.requestCount)
            }
        }

    @Test
    fun browserHandoffAndResetResendOnlyEmailAndNeverStartASession() =
        runBlocking {
            setup().use { test ->
                test.enqueue("{}", 202)
                test.enqueue("{}", 202)
                test.enqueue("{}")
                val inbox = test.auth.email(test.credentials.open(AuthStep.Register))
                assertEquals(AuthStep.VerifyEmail, inbox.step)
                test.auth.email(inbox)
                assertEquals(AuthStep.ResetSent, test.auth.email(inbox.open(AuthStep.Forgot)).step)
                repeat(2) {
                    assertEquals(setOf("email"), test.expect("POST", "auth/enrollment/email/request").json().keys)
                }
                assertEquals(setOf("email"), test.expect("POST", "auth/password-reset/request").json().keys)
                assertNull(test.sessions.restore())
            }
        }

    @Test
    fun sharedAddressThrottleHonorsServerRetryTimeWithoutFollowingRedirect() =
        runBlocking {
            setup().use { test ->
                test.server.enqueue(
                    MockResponse
                        .Builder()
                        .code(429)
                        .addHeader("Retry-After", "60")
                        .build(),
                )
                val failure = expectFailure<ApiFailure> { test.auth.password(test.credentials) }
                assertEquals(429, failure.status)
                assertTrue(
                    checkNotNull(failure.retryAt).isAfter(
                        java.time.Instant
                            .now()
                            .plusSeconds(50),
                    ),
                )
                test.server.enqueue(
                    MockResponse
                        .Builder()
                        .code(307)
                        .addHeader("Location", "/escaped")
                        .build(),
                )
                assertEquals(307, expectFailure<ApiFailure> { test.auth.password(test.credentials) }.status)
                assertEquals(2, test.server.requestCount)
            }
        }

    @Test
    fun phoneCodesAcceptSixToTenAsciiDigitsWithoutTrimmingOrLosingZeros() =
        runBlocking {
            setup().use { test ->
                val challenge = Challenge(OTHER_ID, "***10", Instant.parse(ACTIVATED), Instant.parse(ENDS))
                val verification = test.credentials.open(AuthStep.VerifyLogin).copy(challenge = challenge)
                for (code in listOf("12345", "01234567890", "۱۲۳۴۵۶", "012345 ", " 012345", "abc123")) {
                    expectFailure<Problem> { test.auth.verifyPhone(verification.copy(code = code), true) }
                }
                assertEquals(0, test.server.requestCount)
                for (length in 6..10) {
                    val code = "0123456789".take(length)
                    test.enqueue(test.fixture.getValue("login").toString())
                    val result = test.auth.verifyPhone(verification.copy(code = code), true)
                    assertEquals(SHOP_ID, result.activeShopId)
                    assertEquals(code, test.expect("POST", "auth/phone/login/confirm").json().field("code"))
                }
            }
        }
}
