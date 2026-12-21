package com.sankrav.retail

import com.sankrav.retail.core.api.merchantJson
import com.sankrav.retail.core.session.Authentication
import com.sankrav.retail.core.session.Sessions
import com.sankrav.retail.core.session.UserIdentity
import com.sankrav.retail.core.ui.Problem
import com.sankrav.retail.features.auth.Arrival
import com.sankrav.retail.features.auth.AuthenticationFlow
import com.sankrav.retail.features.auth.GuideFirstShop
import kotlinx.coroutines.runBlocking
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test

internal class FirstShopLoginTest {
    private val origin = BuildConfig.MERCHANT_API.removeSuffix("/api/")
    private val first = "$origin/app-return/android#" + "B".repeat(43)
    private val second = "$origin/app-return/android#" + "C".repeat(43)

    private fun setup() = MerchantHarness().apply { start("A") }

    private fun MerchantHarness.start(seed: String): String {
        val handle = seed.repeat(43)
        val url = "$origin/app-sign-in?attempt=$handle"
        enqueue("""{"attempt":"$handle","signInUrl":"$url","expiresAt":"2030-02-10T00:05:00Z"}""")
        return url
    }

    private fun MerchantHarness.complete(result: Authentication) {
        enqueue("""{"outcome":"signed-in","session":${merchantJson.encodeToString(result)}}""")
    }

    private suspend fun MerchantHarness.guide() {
        auth.begin()
        val initial = expect("POST", "identity/app/start").json()
        assertEquals("false", initial.field("requireMfa"))
        complete(login.copy(shops = emptyList(), activeShopId = null))
        val next = start("D")
        val guide = auth.finish(first) as GuideFirstShop
        assertEquals(next, guide.url)
        expect("POST", "identity/app/complete")
        val guided = expect("POST", "identity/app/start").json()
        assertEquals("true", guided.field("requireMfa"))
        assertEquals("false", guided.field("forceFresh"))
        assertEquals(initial.field("installationId"), guided.field("installationId"))
        assertNull(auth.finish(first))
        assertNull(sessions.restore())
        assertFalse(secrets.contains(login.refreshToken))
    }

    @Test
    fun freshShoplessAccountGetsExactlyOneGuidedAttemptBeforeWizard() =
        runBlocking {
            setup().use { test ->
                test.guide()
                val cold = Sessions(test.api, test.secrets, test.clock)
                assertNull(cold.restore())
                val flow = AuthenticationFlow(test.api, cold, test.clock, test.secrets)
                test.complete(
                    test.login.copy(
                        shops = emptyList(),
                        activeShopId = null,
                        ownerVerified = true,
                        sessionId = OTHER_ID,
                        refreshToken = "strong",
                    ),
                )
                test.enqueue("", 204)
                val arrived = flow.finish(second) as Arrival
                assertNull(arrived.owner)
                assertEquals(OTHER_ID, arrived.account.sessionId)
                assertTrue(arrived.account.shops.isEmpty())
                test.expect("POST", "identity/app/complete")
                val revoke = test.expect("POST", "auth/token/revoke").json()
                assertEquals(OTHER_ID, revoke.field("replacedBySessionId"))
                assertNull(flow.finish(second))
            }
        }

    @Test
    fun mismatchedOrWeakReturnCannotRestartSetupOrOpenTheWizard() =
        runBlocking {
            for (wrongUser in listOf(true, false)) {
                setup().use { test ->
                    test.guide()
                    test.complete(
                        test.login.copy(
                            shops = emptyList(),
                            activeShopId = null,
                            ownerVerified = wrongUser,
                            user = if (wrongUser) UserIdentity(OTHER_ID) else test.login.user,
                            refreshToken = "other",
                        ),
                    )
                    test.enqueue("", 204)
                    test.enqueue("", 204)
                    assertEquals(R.string.access_denied, expectFailure<Problem> { test.auth.finish(second) }.messageId)
                    assertNull(test.sessions.restore())
                    test.expect("POST", "identity/app/complete")
                    repeat(2) { test.expect("POST", "auth/token/revoke") }
                    assertEquals(6, test.server.requestCount)
                }
            }
        }

    @Test
    fun existingStaffAndVerifiedShoplessAccountsGoStraightThrough() =
        runBlocking {
            for (isStaff in listOf(true, false)) {
                setup().use { test ->
                    test.auth.begin()
                    val login =
                        if (isStaff) {
                            test.login.copy(shops = test.login.shops?.map { it.copy(role = "Staff") })
                        } else {
                            test.login.copy(activeShopId = null, shops = emptyList(), ownerVerified = true)
                        }
                    test.complete(login)
                    assertTrue(test.auth.finish(first) is Arrival)
                    assertEquals(2, test.server.requestCount)
                }
            }
        }
}
