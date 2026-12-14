package com.sankrav.retail

import com.sankrav.retail.core.api.ApiFailure
import com.sankrav.retail.core.api.MerchantApi
import com.sankrav.retail.core.session.Account
import com.sankrav.retail.core.session.SessionExpired
import com.sankrav.retail.core.session.Sessions
import com.sankrav.retail.features.auth.AuthState
import com.sankrav.retail.features.auth.AuthenticationFlow
import com.sankrav.retail.features.shops.Destination
import com.sankrav.retail.features.shops.EInvoice
import com.sankrav.retail.features.shops.FirstShop
import com.sankrav.retail.features.shops.Regime
import com.sankrav.retail.features.shops.ShopDraft
import com.sankrav.retail.features.shops.ShopState
import com.sankrav.retail.features.shops.ShopStep
import com.sankrav.retail.features.shops.gstStates
import com.sankrav.retail.features.trial.Affiliations
import com.sankrav.retail.features.trial.BillingState
import com.sankrav.retail.features.trial.LinkStep
import com.sankrav.retail.features.trial.TrialState
import com.sankrav.retail.features.trial.Trials
import kotlinx.coroutines.delay
import kotlinx.coroutines.runBlocking
import kotlinx.coroutines.withTimeout
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Test
import java.time.Clock

// Only compiled when explicitly requested. All writes are scoped to an isolated local QA account.
internal class MerchantIntegrationTest {
    private fun setup(): MerchantApi {
        val port = checkNotNull(System.getenv("SANKRAV_ANDROID_QA_PORT")).toInt()
        require(port in 1024..65535 && port != 5277) { "Use a disposable merchant database on a separate port" }
        return MerchantApi("http://127.0.0.1:$port/api/", "SankravRetail-Android/QA")
    }

    @Test
    fun ownerCompletesOnboardingAndRestoresActiveTrial() =
        runBlocking {
            withTimeout(240_000L) {
                val api = setup()
                val storage = MemorySecrets()
                val sessions = Sessions(api, storage, Clock.systemUTC())
                val flow = AuthenticationFlow(api, sessions, Clock.systemUTC())
                val shops = FirstShop(api, sessions, storage)
                val affiliations = Affiliations(api, sessions, storage)
                val trials = Trials(api, sessions, storage)
                val credentials =
                    AuthState(
                        identifier = checkNotNull(System.getenv("SANKRAV_ANDROID_QA_EMAIL")),
                        password = checkNotNull(System.getenv("SANKRAV_ANDROID_QA_PASSWORD")),
                    )
                val signedIn = flow.password(credentials)
                val owner = recoverFirstShop(shops, signedIn) { flow.password(credentials) }
                assertEquals(1, owner.shops.size)
                assertEquals("Owner", owner.activeShop?.role)
                val preview = awaitPreview(trials, owner)
                if (preview is TrialState.Offer && preview.preview.reason == "AffiliationRequired") {
                    affiliate(affiliations, owner)
                }
                val ready = awaitPreview(trials, owner)
                if (ready is TrialState.Offer) {
                    check(ready.preview.eligible) { "The QA stack did not offer a trial" }
                    val accepted = trials.accept(owner, ready.copy(checked = true))
                    assertTrue(accepted == TrialState.Pending || accepted == TrialState.Unknown || accepted is TrialState.Active)
                }
                awaitActive(trials, owner)
                val resumed = Sessions(api, storage, Clock.systemUTC())
                val returning = checkNotNull(resumed.restore())
                assertEquals(owner.activeShopId, returning.activeShopId)
                assertEquals(owner.sessionId, returning.sessionId)
                assertEquals(owner.userId, returning.userId)
                assertEquals(1, returning.shops.size)
                awaitActive(Trials(api, resumed, storage), returning)
                resumed.logout()
                check(resumed.restore() == null)
            }
        }

    private suspend fun recoverFirstShop(
        shops: FirstShop,
        account: Account,
        reauthenticate: suspend () -> Account,
    ): Account {
        val settled =
            try {
                firstShop(shops, account)
            } catch (_: SessionExpired) {
                null
            } catch (error: ApiFailure) {
                if (error.status != 401) throw error
                null
            }
        if (settled != null) return settled
        val restored = reauthenticate()
        check(restored.userId == account.userId)
        val result = shops.open(restored)
        check(result is Destination.Selected) { "Cannot confirm first shop after interruption" }
        return result.account
    }

    private suspend fun firstShop(
        shops: FirstShop,
        account: Account,
    ): Account? {
        val initial = shops.open(account)
        if (initial is Destination.Selected) return initial.account
        check(initial is Destination.Setup && initial.state.step == ShopStep.Kind)
        val registration = System.getenv("SANKRAV_ANDROID_QA_GSTIN")?.takeIf { it.isNotBlank() }
        val code = registration?.take(2) ?: "29"
        val draft =
            ShopDraft(
                name = "Android Test Mart",
                address = "14 Sample Street",
                city = "Bengaluru",
                state = gstStates.getValue(code),
                stateCode = code,
                pincode = "560001",
                regime = if (registration == null) Regime.Unregistered else Regime.Regular,
                gstin = registration.orEmpty(),
                eInvoice = registration?.let { EInvoice.BelowThreshold },
            )
        val result = shops.create(account, ShopState(ShopStep.Review, draft))
        return (result as? Destination.Selected)?.account
    }

    private suspend fun awaitPreview(
        trials: Trials,
        owner: Account,
    ): TrialState {
        repeat(20) {
            try {
                return trials.open(owner)
            } catch (failure: ApiFailure) {
                if (failure.status !in setOf(404, 503)) throw failure
                delay(1_500)
            }
        }
        error("Trial preview unavailable")
    }

    private suspend fun affiliate(
        affiliations: Affiliations,
        owner: Account,
    ) {
        var link = affiliations.open(owner)
        if (link.draft.step == LinkStep.Choose) {
            check(link.accounts.size <= 1)
            val existing = link.accounts.singleOrNull()
            val draft =
                link.draft.copy(
                    name = existing?.name ?: "Android Test Billing",
                    accountId = existing?.accountId,
                    step = if (existing == null) LinkStep.Choose else LinkStep.Request,
                )
            link = BillingState(draft)
        }
        repeat(45) {
            link =
                when (link.draft.step) {
                    LinkStep.Applied -> {
                        return
                    }

                    LinkStep.Read, LinkStep.Pending -> {
                        delay(1_500)
                        affiliations.open(owner)
                    }

                    LinkStep.Review, LinkStep.Revoke -> {
                        error("Affiliation requires review")
                    }

                    else -> {
                        affiliations.submit(owner, link)
                    }
                }
        }
        error("Affiliation did not apply")
    }

    private suspend fun awaitActive(
        trials: Trials,
        owner: Account,
    ) {
        repeat(50) {
            when (trials.open(owner)) {
                is TrialState.Active -> return
                TrialState.Pending, is TrialState.Offer -> delay(1_500)
                else -> error("Trial requires review")
            }
        }
        error("Trial entitlement not confirmed")
    }
}
