package com.sankrav.retail

import com.sankrav.retail.core.api.ApiFailure
import com.sankrav.retail.core.api.ProtocolFailure
import com.sankrav.retail.core.api.merchantJson
import com.sankrav.retail.core.session.UserIdentity
import com.sankrav.retail.core.storage.StorageFailure
import com.sankrav.retail.core.ui.Problem
import com.sankrav.retail.features.shops.Destination
import com.sankrav.retail.features.shops.EInvoice
import com.sankrav.retail.features.shops.FirstShop
import com.sankrav.retail.features.shops.GstLookup
import com.sankrav.retail.features.shops.Regime
import com.sankrav.retail.features.shops.ShopDraft
import com.sankrav.retail.features.shops.ShopStep
import com.sankrav.retail.features.trial.Affiliations
import com.sankrav.retail.features.trial.BillingDraft
import com.sankrav.retail.features.trial.BillingState
import com.sankrav.retail.features.trial.LinkStep
import kotlinx.coroutines.runBlocking
import kotlinx.serialization.json.jsonObject
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNotEquals
import org.junit.Assert.assertTrue
import org.junit.Test
import java.io.IOException

internal class ShopAndAffiliationTest {
    private val registration = "27AAPFU0939F1ZV"
    private val accounts = "billing/accounts"
    private val linkPath = "$accounts/$OTHER_ID/affiliations"
    private val consentPath = "$linkPath/$SHOP_ID/$POLICY_ID/consent"
    private val request =
        """
        {"accountId":"$OTHER_ID","accountName":"Demo","shopId":"$SHOP_ID","requestId":"$POLICY_ID","term":null}
        """.trimIndent()

    private fun setup() = MerchantHarness()

    private fun consent(status: String) =
        """
        {"request":$request,"shopName":"Test Store","ownerName":"Test Owner","status":"$status"}
        """.trimIndent()

    @Test
    fun lostShopResponseReconcilesWithoutCreatingTwiceAcrossRestarts() =
        runBlocking {
            setup().use { test ->
                val merchant = test.newAccount()
                test.drop()
                test.enqueue("[]")
                val first = test.shops.create(merchant, test.draft) as Destination.Setup
                assertEquals(ShopStep.Reconcile, first.state.step)
                test.enqueue(merchantJson.encodeToString(test.login.shops))
                test.enqueue(test.fixture.getValue("login").toString())
                val restarted = FirstShop(test.api, test.sessions, test.secrets)
                val selected = restarted.create(merchant, test.draft) as Destination.Selected
                assertEquals(SHOP_ID, selected.account.activeShopId)
                val payload = test.expect("POST", "shops").json()
                assertEquals("Unregistered", payload.getValue("taxProfile").jsonObject.field("taxRegime"))
                assertFalse("gstNumber" in payload)
                repeat(2) { test.expect("GET", "shops/me") }
                test.expect("POST", "shops/switch")
                expectFailure<ProtocolFailure> { restarted.create(selected.account, test.draft) }
                assertEquals(4, test.server.requestCount)
            }
        }

    @Test
    fun gstLookupKeepsReviewEditsAndExpiredLookupCanBeConfirmedManually() =
        runBlocking {
            setup().use { test ->
                val merchant = test.newAccount()
                val lookup = GstLookup(test.api, test.sessions, test.clock)
                test.enqueue(
                    """
                    {"lookupId":"$OTHER_ID","gstin":"$registration","tradeName":"Prefill","status":"Active",
                    "taxpayerType":"Regular","address":{"full":"Store","city":"Pune","state":"Maharashtra","pincode":"411001"}}
                    """.trimIndent(),
                )
                val result = lookup.retrieve(merchant, ShopDraft(name = "My edit", gstin = registration))
                assertEquals("My edit", result.draft.name)
                assertEquals("27", result.draft.stateCode)
                assertEquals(Regime.Regular, result.draft.regime)
                expectFailure<Problem> { result.draft.request() }
                val details = result.draft.copy(eInvoice = EInvoice.BelowThreshold)
                assertEquals(OTHER_ID, details.request().field("gstLookupId"))
                test.fail("Shop.GstLookupExpired", 409)
                test.enqueue("[]")
                val review = result.copy(step = ShopStep.Review, draft = details)
                val expired = test.shops.create(merchant, review) as Destination.Setup
                assertTrue(expired.state.expired)
                val manual = expired.state.manual()
                assertEquals("My edit", manual.draft.name)
                assertFalse("gstLookupId" in manual.draft.request())
                assertEquals(
                    "BelowThreshold",
                    manual.draft
                        .request()
                        .getValue("taxProfile")
                        .jsonObject
                        .field("eInvoiceStatus"),
                )
                test.expect("POST", "shops/gst-lookup")
                test.expect("POST", "shops")
                test.expect("GET", "shops/me")
                assertEquals(3, test.server.requestCount)
            }
        }

    @Test
    fun staleOrInvalidRegistrationAndDuplicateSeriesFailBeforePost() =
        runBlocking {
            setup().use { test ->
                val owner = test.newAccount()
                val invalid = test.draft.draft.copy(gstin = registration, regime = Regime.Regular, eInvoice = EInvoice.Exempt)
                expectFailure<Problem> { invalid.request() }
                expectFailure<Problem> { invalid.copy(stateCode = "27", gstin = "27AAPFU0939F1ZW").request() }
                expectFailure<Problem> { invalid.copy(stateCode = "27", series = "cn").request() }
                test.secrets.failWrite = { true }
                expectFailure<StorageFailure> { test.shops.create(owner, test.draft) }
                assertEquals(0, test.server.requestCount)
            }
        }

    @Test
    fun failedConsentGetDoesNotDiscardAcknowledgedLinkOrLeakToOtherAccount() =
        runBlocking {
            setup().use { test ->
                val owner = test.owner()
                val requestDraft = BillingDraft.begin(LinkStep.Request, "Demo", OTHER_ID)
                test.enqueue(request, 201)
                test.fail("Billing.ConsentInvalid", 409)
                expectFailure<ApiFailure> { test.billing.submit(owner, BillingState(requestDraft)) }
                val original = test.expect("POST", linkPath).json()
                assertEquals("true", original.field("withoutCoverage"))
                assertEquals("null", original.field("termId"))
                test.expect("GET", consentPath)
                test.enqueue(consent("AwaitingConsent"))
                val resumed = Affiliations(test.api, test.sessions, test.secrets)
                val consent = resumed.open(owner)
                assertEquals(LinkStep.Grant, consent.draft.step)
                test.expect("GET", consentPath)
                val other = test.sessions.signIn(test.login.copy(user = UserIdentity(OTHER_ID), sessionId = POLICY_ID))
                test.enqueue("""{"accounts":[]}""")
                assertEquals(LinkStep.Choose, resumed.open(other).draft.step)
                test.expect("GET", accounts)
                assertEquals(4, test.server.requestCount)
            }
        }

    @Test
    fun creatingAnAccountRetriesIdenticalOperationAndGrantRequiresSeparateAcceptance() =
        runBlocking {
            setup().use { test ->
                val owner = test.owner()
                val initial = BillingState(BillingDraft.begin(LinkStep.Choose, "Demo"))
                test.drop()
                expectFailure<IOException> { test.billing.submit(owner, initial) }
                val draft = test.billing.open(owner)
                test.enqueue("""{"accountId":"$OTHER_ID","role":"Owner","name":"Demo"}""")
                val created = test.billing.submit(owner, draft)
                val first = test.expect("POST", accounts).json()
                assertEquals(first, test.expect("POST", accounts).json())
                assertEquals(LinkStep.Request, created.draft.step)
                test.enqueue(request, 201)
                test.enqueue(consent("AwaitingConsent"))
                val review = test.billing.submit(owner, created)
                test.expect("POST", linkPath)
                test.expect("GET", consentPath)
                test.enqueue(consent("Granted"))
                val granted = test.billing.submit(owner, review)
                val grant = test.expect("POST", "$consentPath/grant").json()
                assertEquals(LinkStep.Accept, granted.draft.step)
                test.enqueue(consent("Accepted"))
                val applying = test.billing.submit(owner, granted)
                val accept = test.expect("POST", "$consentPath/accept").json()
                assertNotEquals(grant.field("operationKey"), accept.field("operationKey"))
                assertEquals(LinkStep.Pending, applying.draft.step)
                test.enqueue(consent("Applied"))
                assertEquals(
                    LinkStep.Applied,
                    test.billing
                        .open(owner)
                        .draft.step,
                )
                test.expect("GET", consentPath)
                test.billing.clearApplied(owner)
                test.enqueue("""{"accounts":[]}""")
                assertEquals(
                    LinkStep.Choose,
                    test.billing
                        .open(owner)
                        .draft.step,
                )
                test.expect("GET", accounts)
                assertEquals(8, test.server.requestCount)
            }
        }

    @Test
    fun appliedAffiliationStillChecksForRevocationWhileTrialRequiresALink() =
        runBlocking {
            setup().use { test ->
                val owner = test.owner()
                val selected = BillingState(BillingDraft.begin(LinkStep.Request, "Demo", OTHER_ID))
                test.enqueue(request, 201)
                test.enqueue(consent("Applied"))
                val initial = test.billing.submit(owner, selected)
                assertEquals(LinkStep.Applied, initial.draft.step)
                test.enqueue(consent("Applied"))
                val unchanged = test.billing.open(owner)
                assertEquals(LinkStep.Applied, unchanged.draft.step)
                test.enqueue(consent("Revoked"))
                val revoked = test.billing.open(owner)
                assertEquals(LinkStep.Review, revoked.draft.step)
                test.enqueue("""{"accounts":[]}""")
                val reset = test.billing.open(owner)
                assertEquals(LinkStep.Choose, reset.draft.step)
                test.expect("POST", linkPath)
                repeat(3) { test.expect("GET", consentPath) }
                test.expect("GET", accounts)
                assertEquals(5, test.server.requestCount)
            }
        }

    @Test
    fun unreadableLinkDoesNotBlockCleanupAfterConfirmedCoverageOrPermitAnotherRequest() =
        runBlocking {
            setup().use { test ->
                val owner = test.owner()
                val key = "affiliation-v1-${owner.userId}-$SHOP_ID"
                test.secrets.write(key, "{broken")
                test.billing.clearApplied(owner)
                assertEquals("{broken", test.secrets.read(key))
                expectFailure<StorageFailure> { test.billing.open(owner) }
                assertEquals(0, test.server.requestCount)
            }
        }

    @Test
    fun malformedPersistedCommandNeverGeneratesReplacementIdentity() =
        runBlocking {
            setup().use { test ->
                val owner = test.owner()
                val key = "affiliation-v1-${owner.userId}-$SHOP_ID"
                test.secrets.write(key, """{"name":"Demo","step":"Create"}""")
                expectFailure<StorageFailure> { test.billing.open(owner) }
                assertEquals(0, test.server.requestCount)
            }
        }
}
