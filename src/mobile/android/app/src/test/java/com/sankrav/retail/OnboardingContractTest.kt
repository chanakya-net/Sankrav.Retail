package com.sankrav.retail

import com.sankrav.retail.core.api.ApiFailure
import com.sankrav.retail.core.api.merchantJson
import com.sankrav.retail.core.session.SessionExpired
import com.sankrav.retail.core.session.Sessions
import com.sankrav.retail.core.storage.load
import com.sankrav.retail.core.storage.save
import com.sankrav.retail.core.ui.safeProblem
import com.sankrav.retail.features.offline.InvoiceUnits
import com.sankrav.retail.features.shops.Destination
import com.sankrav.retail.features.shops.ShopStep
import com.sankrav.retail.features.trial.Consent
import com.sankrav.retail.features.trial.ReceiptState
import com.sankrav.retail.features.trial.SavedConsent
import com.sankrav.retail.features.trial.TrialState
import com.sankrav.retail.features.trial.Trials
import kotlinx.coroutines.runBlocking
import kotlinx.serialization.json.jsonArray
import kotlinx.serialization.json.jsonObject
import kotlinx.serialization.json.jsonPrimitive
import kotlinx.serialization.json.longOrNull
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test
import java.math.BigDecimal

internal class OnboardingContractTest {
    private fun setup() = MerchantHarness()

    @Test
    fun sharedLoginIgnoresOptionalFieldsAndRendersSafeMessageOnly() =
        runBlocking {
            setup().use { test ->
                assertEquals("mobile-onboarding", test.fixture.field("contract"))
                assertEquals("1", test.fixture.field("version"))
                test.enqueue(test.fixture.getValue("error").toString(), 401)
                val failure = expectFailure<ApiFailure> { test.auth.password(test.credentials) }
                assertEquals(R.string.invalid_credentials, failure.safeProblem().messageId)
                val first = test.expect("POST", "auth/login")
                assertEquals("owner@example.test", first.json().field("identifier"))
                assertTrue(first.headers["User-Agent"].orEmpty().contains("SankravRetail"))
                test.enqueue(test.fixture.getValue("login").toString())
                val owner = test.auth.password(test.credentials)
                assertEquals(SHOP_ID, owner.activeShopId)
                assertEquals("Sample Store", owner.activeShop?.shopName)
                assertFalse(test.secrets.contains("owner@example.test"))
                assertFalse(test.secrets.contains(test.credentials.password))
                assertFalse(test.secrets.contains(test.login.accessToken))
                assertTrue(test.secrets.contains(test.login.refreshToken))
            }
        }

    @Test
    fun everySharedInterruptionHasAnObservedRecoveryWithoutAutomaticReposts() =
        runBlocking {
            val rows = contract("mobile-onboarding-v1.json").getValue("recovery").jsonArray
            val required =
                setOf(
                    "refreshInterrupted",
                    "shopResponseLost",
                    "Shop.SelectExistingShop",
                    "Shop.GstLookupExpired",
                    "trialResponseLost",
                    "PolicyChanged",
                    "Pending",
                    "Applied",
                    "NeedsReview",
                    "UnknownStatus",
                )
            assertEquals(required.size, rows.size)
            assertEquals(required, rows.map { it.jsonObject.field("event") }.toSet())
            rows.forEach { item ->
                val row = item.jsonObject
                val event = row.field("event")
                setup().use { test ->
                    val observed =
                        when (event) {
                            "refreshInterrupted" -> interruptedRefresh(test)
                            "shopResponseLost", "Shop.SelectExistingShop", "Shop.GstLookupExpired" -> interruptedShop(test, event)
                            "trialResponseLost" -> interruptedTrial(test)
                            else -> trialStatus(test, event)
                        }
                    assertEquals(event, row.field("action"), observed)
                    assertEquals(event, row.field("automaticWrites").toInt(), test.server.requestCount - calls(event))
                }
            }
        }

    private fun calls(event: String): Int =
        when (event) {
            "refreshInterrupted" -> 1
            "shopResponseLost", "Shop.SelectExistingShop", "Shop.GstLookupExpired", "Applied" -> 2
            "trialResponseLost" -> 3
            else -> 1
        }

    private suspend fun interruptedRefresh(test: MerchantHarness): String {
        test.owner()
        test.drop()
        repeat(2) {
            expectFailure<SessionExpired> { Sessions(test.api, test.secrets, test.clock).restore() }
        }
        test.expect("POST", "auth/token/refresh")
        return "signIn"
    }

    private suspend fun interruptedShop(
        test: MerchantHarness,
        event: String,
    ): String {
        val account = test.newAccount()
        if (event == "shopResponseLost") test.drop() else test.fail(event, 409)
        test.enqueue("[]")
        val destination = test.shops.create(account, test.draft) as Destination.Setup
        val expected =
            when (event) {
                "shopResponseLost" -> ShopStep.Reconcile
                "Shop.SelectExistingShop" -> ShopStep.Support
                else -> ShopStep.Lookup
            }
        assertEquals(expected, destination.state.step)
        test.expect("POST", "shops")
        test.expect("GET", "shops/me")
        return "reloadMemberships"
    }

    private suspend fun interruptedTrial(test: MerchantHarness): String {
        val owner = test.owner()
        test.enqueue(offerJson)
        val preview = test.trials.open(owner) as TrialState.Offer
        test.drop()
        val result = test.trials.accept(owner, preview.copy(checked = true))
        assertEquals(TrialState.Unknown, result)
        test.expect("GET", TRIAL)
        val request = test.expect("POST", TRIAL).json()
        val key = request.field("operationKey")
        assertEquals("true", request.field("termsAccepted"))
        test.enqueue(operation(key, "Pending"))
        val recovered = Trials(test.api, test.sessions, test.secrets).open(owner)
        test.expect("GET", "$TRIAL/operations/$key")
        assertEquals(TrialState.Pending, recovered)
        return "recoverExistingConsent"
    }

    private suspend fun trialStatus(
        test: MerchantHarness,
        event: String,
    ): String {
        val owner = test.owner()
        val consent = contract("licensing/shop-trial-v1.json").getValue("acceptance")
        val frozen = merchantJson.decodeFromString<Consent>(consent.toString())
        val storage = "trial-v1-${owner.userId}-$SHOP_ID"
        test.secrets.save(storage, SavedConsent(frozen, ReceiptState.Unconfirmed))
        if (event == "PolicyChanged") {
            test.enqueue(operation(frozen.operationKey, "NeedsReview", event))
        } else {
            test.enqueue(operation(frozen.operationKey, event))
        }
        if (event == "Applied") test.enqueue(activeJson)
        val result = test.trials.open(owner)
        test.expect("GET", "$TRIAL/operations/${frozen.operationKey}")
        return when (result) {
            TrialState.Pending -> {
                assertEquals(SavedConsent(frozen, ReceiptState.Pending), test.secrets.load<SavedConsent>(storage))
                "checkStatus"
            }

            is TrialState.Active -> {
                test.expect("GET", STATUS)
                "checkEntitlement"
            }

            is TrialState.Review -> {
                if (result.reason == "PolicyChanged") "newConsent" else "review"
            }

            TrialState.Denied -> {
                "deny"
            }

            else -> {
                error("Unrecognized recovery outcome")
            }
        }
    }

    @Test
    fun sharedUnitsRoundTripExactlyRejectingOverflowAndExcessScale() {
        val units = contract("mobile-onboarding-v1.json").getValue("units").jsonArray
        assertEquals(6, units.size)
        units.forEach { row ->
            val unit = row.jsonObject
            val decimal = unit.field("decimal")
            val scale = unit.field("scale").toInt()
            val converted = InvoiceUnits.exact(decimal, scale)
            assertEquals(decimal, unit.getValue("expected").jsonPrimitive.longOrNull, converted)
            if (converted != null) {
                val encoded = InvoiceUnits.wire(converted, scale)
                assertEquals(0, BigDecimal(decimal).compareTo(BigDecimal(encoded)))
            }
        }
    }
}
