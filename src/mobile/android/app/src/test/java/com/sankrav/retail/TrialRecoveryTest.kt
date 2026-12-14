package com.sankrav.retail

import com.sankrav.retail.core.api.ProtocolFailure
import com.sankrav.retail.core.api.merchantJson
import com.sankrav.retail.core.storage.StorageFailure
import com.sankrav.retail.core.storage.load
import com.sankrav.retail.core.storage.save
import com.sankrav.retail.features.trial.Consent
import com.sankrav.retail.features.trial.ReceiptState
import com.sankrav.retail.features.trial.SavedConsent
import com.sankrav.retail.features.trial.TrialState
import com.sankrav.retail.features.trial.Trials
import kotlinx.coroutines.runBlocking
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test
import java.time.Instant

internal class TrialRecoveryTest {
    private val frozen = merchantJson.decodeFromString<Consent>(contract("licensing/shop-trial-v1.json").getValue("acceptance").toString())

    private fun setup() = MerchantHarness()

    @Test
    fun acknowledgedPendingSurvivesRestartOfflineAndUnknownReadWithoutRepost() =
        runBlocking {
            setup().use { test ->
                val owner = test.owner()
                val storage = "trial-v1-${owner.userId}-$SHOP_ID"
                test.secrets.save(storage, SavedConsent(frozen, ReceiptState.Unconfirmed))
                test.enqueue(operation(frozen.operationKey, "Pending"))
                assertEquals(TrialState.Pending, test.trials.open(owner))
                test.drop()
                val restarted = Trials(test.api, test.sessions, test.secrets)
                assertEquals(TrialState.Pending, restarted.open(owner))
                test.fail("Trial.OperationNotFound", 404)
                assertTrue(restarted.retry(owner) is TrialState.Review)
                assertEquals(SavedConsent(frozen, ReceiptState.Pending), test.secrets.load<SavedConsent>(storage))
                repeat(3) { test.expect("GET", "$TRIAL/operations/${frozen.operationKey}") }
                assertEquals(3, test.server.requestCount)
            }
        }

    @Test
    fun appliedOperationSurvivesInterruptedEntitlementReadAndChecksTheConfirmedEnd() =
        runBlocking {
            setup().use { test ->
                val owner = test.owner()
                val storage = "trial-v1-${owner.userId}-$SHOP_ID"
                test.secrets.save(storage, SavedConsent(frozen, ReceiptState.Pending))
                test.enqueue(operation(frozen.operationKey, "Applied"))
                test.drop()
                assertEquals(TrialState.Pending, test.trials.open(owner))
                assertEquals(SavedConsent(frozen, ReceiptState.Applied), test.secrets.load<SavedConsent>(storage))
                val extension = "2030-03-01T00:00:00Z"
                test.enqueue(activeJson.replace("\"paidThrough\"", "\"accessEndsAt\":\"$extension\",\"paidThrough\""))
                val result = Trials(test.api, test.sessions, test.secrets).open(owner)
                assertEquals(TrialState.Active(Instant.parse(extension)), result)
                assertNull(test.secrets.load<SavedConsent>(storage))
                test.expect("GET", "$TRIAL/operations/${frozen.operationKey}")
                repeat(2) { test.expect("GET", STATUS) }
            }
        }

    @Test
    fun deniedAndMismatchedEntitlementsNeverConfirmTrial() =
        runBlocking {
            setup().use { test ->
                val manager = test.owner("Manager")
                listOf(
                    activeJson.replace("Acknowledged", "Queued"),
                    activeJson.replace("Complete", "Incomplete"),
                    activeJson.replace("Trial", "Unknown"),
                    activeJson.replace("Active", "FutureState"),
                    activeJson.replace("Active", "Expired"),
                    activeJson.replace(":4,", ":0,"),
                    activeJson.replace("Applied", "NeedsReview"),
                    activeJson.substringBefore(",\"synchronization\"") + "}",
                ).forEach {
                    test.enqueue(it)
                    assertTrue(test.trials.open(manager) !is TrialState.Active)
                }
                test.enqueue(activeJson.replace(SHOP_ID, OTHER_ID))
                expectFailure<ProtocolFailure> { test.trials.open(manager) }
                test.enqueue(activeJson)
                assertTrue(test.trials.open(manager) is TrialState.Active)
                test.enqueue(activeJson.replace("Trial", "Paid"))
                assertTrue(test.trials.open(manager) is TrialState.Active)
                repeat(11) { test.expect("GET", STATUS) }
            }
        }

    @Test
    fun appliedTrialReceiptYieldsToCurrentConfirmedPaidAccess() =
        runBlocking {
            setup().use { test ->
                val owner = test.owner()
                val storage = "trial-v1-${owner.userId}-$SHOP_ID"
                test.secrets.save(storage, SavedConsent(frozen, ReceiptState.Applied))
                test.enqueue(activeJson.replace("Trial", "Paid"))
                assertTrue(test.trials.open(owner) is TrialState.Active)
                assertNull(test.secrets.load<SavedConsent>(storage))
                assertNull(
                    merchantJson
                        .decodeFromString<com.sankrav.retail.features.trial.Subscription>(
                            activeJson.replace("Trial", "Paid"),
                        ).trialDeadline(SHOP_ID),
                )
                test.expect("GET", STATUS)
                Unit
            }
        }

    @Test
    fun missingOrChangedPolicyForbidsAutomaticReconsent() =
        runBlocking {
            setup().use { test ->
                val owner = test.owner()
                val key = "trial-v1-${owner.userId}-$SHOP_ID"
                test.secrets.save(key, SavedConsent(frozen, ReceiptState.Unconfirmed))
                test.fail("Trial.OperationNotFound", 404)
                test.enqueue(offerJson.replace("trial-local-1", "replacement"))
                assertEquals(TrialState.Review("PolicyChanged"), test.trials.retry(owner))
                assertNull(test.secrets.load<SavedConsent>(key))
                assertEquals(2, test.server.requestCount)
                test.secrets.write(key, """{"acceptance":{"policyId":"$POLICY_ID"},"receipt":"Pending"}""")
                expectFailure<StorageFailure> { test.trials.open(owner) }
                assertEquals(2, test.server.requestCount)
            }
        }

    @Test
    fun explicitRetryUsesOnlyOriginalConsentAfterServerConfirmedAbsence() =
        runBlocking {
            setup().use { test ->
                val owner = test.owner()
                val key = "trial-v1-${owner.userId}-$SHOP_ID"
                test.secrets.save(key, SavedConsent(frozen, ReceiptState.Unconfirmed))
                test.fail("Trial.OperationNotFound", 404)
                test.enqueue(offerJson)
                test.enqueue(operation(frozen.operationKey, "Pending"))
                assertEquals(TrialState.Pending, test.trials.retry(owner))
                test.expect("GET", "$TRIAL/operations/${frozen.operationKey}")
                test.expect("GET", TRIAL)
                val request = test.expect("POST", TRIAL).json()
                assertEquals(contract("licensing/shop-trial-v1.json").getValue("acceptance"), request)
            }
        }

    @Test
    fun ownerMustExplicitlyAcceptAndPersistBeforeSending() =
        runBlocking {
            setup().use { test ->
                val owner = test.owner()
                test.enqueue(offerJson)
                val offer = test.trials.open(owner) as TrialState.Offer
                assertEquals(TrialState.Denied, test.trials.accept(owner, offer))
                test.secrets.failWrite = { true }
                expectFailure<StorageFailure> { test.trials.accept(owner, offer.copy(checked = true)) }
                assertEquals(1, test.server.requestCount)
            }
        }
}
