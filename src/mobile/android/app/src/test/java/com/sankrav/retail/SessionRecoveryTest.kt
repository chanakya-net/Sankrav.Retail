package com.sankrav.retail

import com.sankrav.retail.core.api.ApiFailure
import com.sankrav.retail.core.api.merchantJson
import com.sankrav.retail.core.session.SessionExpired
import com.sankrav.retail.core.session.Sessions
import com.sankrav.retail.core.storage.StorageFailure
import com.sankrav.retail.core.ui.Problem
import com.sankrav.retail.features.auth.AuthStep
import com.sankrav.retail.features.shops.Destination
import com.sankrav.retail.features.shops.ShopStep
import com.sankrav.retail.features.trial.BillingDraft
import com.sankrav.retail.features.trial.BillingState
import com.sankrav.retail.features.trial.LinkStep
import com.sankrav.retail.features.trial.TrialState
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.async
import kotlinx.coroutines.runBlocking
import kotlinx.coroutines.withContext
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test

internal class SessionRecoveryTest {
    private fun setup() = MerchantHarness()

    @Test
    fun busyFirstShopRestoresReviewedDraftAfterCheckingMemberships() =
        runBlocking {
            setup().use { test ->
                val account = test.newAccount()
                test.fail("Licence.Busy", 409)
                test.enqueue("[]")
                val result = test.shops.create(account, test.draft) as Destination.Setup
                assertEquals(ShopStep.Review, result.state.step)
                assertEquals(test.draft.draft, result.state.draft)
                assertEquals(ShopStep.Review, (test.shops.open(account) as Destination.Setup).state.step)
                test.expect("POST", "shops")
                test.expect("GET", "shops/me")
                assertEquals(2, test.server.requestCount)
            }
        }

    @Test
    fun committedFirstShopRequiresExplicitLoginWhenRefreshChangesScope() =
        runBlocking {
            setup().use { test ->
                test.enqueue(merchantJson.encodeToString(test.login.copy(activeShopId = null, shops = emptyList())))
                val first = test.auth.password(test.credentials)
                test.drop()
                test.fail("Auth.Expired", 401)
                test.enqueue(merchantJson.encodeToString(test.login.copy(refreshToken = "rotated")))
                expectFailure<SessionExpired> { test.shops.create(first, test.draft) }
                test.expect("POST", "auth/login")
                test.expect("POST", "shops")
                test.expect("GET", "shops/me")
                test.expect("POST", "auth/token/refresh")
                assertFalse(test.sessions.hasSession())
                assertEquals(4, test.server.requestCount)

                test.enqueue(merchantJson.encodeToString(test.login))
                val next = test.auth.password(test.credentials)
                val selected = test.shops.open(next) as Destination.Selected
                assertEquals(SHOP_ID, selected.account.activeShopId)
                test.expect("POST", "auth/login")
                assertEquals(5, test.server.requestCount)
            }
        }

    @Test
    fun logoutMarkerPreventsRestoringAnUnrevokedCredentialAfterRestart() =
        runBlocking {
            setup().use { test ->
                test.owner()
                test.secrets.failWrite = { it.isEmpty() }
                test.drop()
                expectFailure<StorageFailure> { test.sessions.logout() }
                test.secrets.failWrite = { false }
                assertNull(Sessions(test.api, test.secrets, test.clock).restore())
                assertEquals(1, test.server.requestCount)
            }
        }

    @Test
    fun cancellingOneReaderDoesNotCancelTheSharedRotation() =
        runBlocking {
            setup().use { test ->
                val owner = test.sessions.signIn(test.login.copy(accessTokenExpiresAt = "2030-02-10T00:00:10Z"))
                val first = async { test.sessions.read(owner) { error("Cancelled reader sent a request") } }
                withContext(Dispatchers.IO) { test.expect("POST", "auth/token/refresh") }
                first.cancel()
                val second = async { test.sessions.read(owner) { it } }
                test.enqueue(merchantJson.encodeToString(test.login.copy(refreshToken = "next", accessToken = "updated")))
                first.join()
                assertEquals("updated", second.await())
                assertEquals(1, test.server.requestCount)
                assertTrue(test.secrets.contains("next"))
            }
        }

    @Test
    fun nationalPhoneRequiresSupportedPrefixAndPreservesSeparators() =
        runBlocking {
            setup().use { test ->
                val state = test.credentials.open(AuthStep.PhoneLogin)
                for (bad in listOf("0987654321", "1234567890", "+1234567")) {
                    expectFailure<Problem> { test.auth.requestCode(state.copy(phone = bad), true) }
                }
                assertEquals(0, test.server.requestCount)
                test.enqueue("""{"challengeId":"$OTHER_ID","maskedDestination":"***10","resendAllowedAt":"$ENDS","expiresAt":"$ENDS"}""")
                test.auth.requestCode(state.copy(phone = "98765.43210"), true)
                assertEquals("+919876543210", test.expect("POST", "auth/phone/login/request").json().field("phoneNumber"))
            }
        }

    @Test
    fun deniedAccountCanBeReplacedButAnInterruptedIntentIsRetained() =
        runBlocking {
            setup().use { test ->
                val owner = test.owner()
                val request = BillingState(BillingDraft.begin(LinkStep.Request, "Example", OTHER_ID))
                test.fail("Billing.AccountAccessDenied", 403)
                expectFailure<ApiFailure> { test.billing.submit(owner, request) }
                test.enqueue("""{"accounts":[]}""")
                assertEquals(
                    LinkStep.Choose,
                    test.billing
                        .open(owner)
                        .draft.step,
                )
                test.drop()
                expectFailure<java.io.IOException> { test.billing.submit(owner, request) }
                assertEquals(request.draft, test.billing.open(owner).draft)
            }
        }

    @Test
    fun competingActivationDropsOnlyTheRejectedKeyAndNeverReposts() =
        runBlocking {
            setup().use { test ->
                val owner = test.owner()
                test.enqueue(offerJson)
                val offer = test.trials.open(owner) as TrialState.Offer
                test.fail("Trial.OperationPending", 409)
                assertEquals(TrialState.Pending, test.trials.accept(owner, offer.copy(checked = true)))
                assertFalse(test.secrets.contains("termsAccepted"))
                test.enqueue(offerJson.replace("\"eligible\":true", "\"eligible\":false,\"reason\":\"AlreadyUsed\""))
                test.enqueue(activeJson)
                assertTrue(test.trials.open(owner) is TrialState.Active)
                test.expect("GET", TRIAL)
                test.expect("POST", TRIAL)
                test.expect("GET", TRIAL)
                test.expect("GET", STATUS)
                assertEquals(4, test.server.requestCount)
            }
        }
}
