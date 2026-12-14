package com.sankrav.retail

import com.sankrav.retail.core.isValidGstin
import com.sankrav.retail.core.isValidPan
import com.sankrav.retail.core.parseCreditLimitPaise
import com.sankrav.retail.features.dashboard.allMenuGroups
import com.sankrav.retail.features.dashboard.visibleMenuGroups
import com.sankrav.retail.features.parties.CreditPolicyMode
import com.sankrav.retail.features.parties.CustomerDraft
import com.sankrav.retail.features.parties.CustomerRegType
import com.sankrav.retail.features.parties.PartyAction
import com.sankrav.retail.features.parties.PartyCallResult
import com.sankrav.retail.features.parties.PartyClient
import com.sankrav.retail.features.parties.PartyGstLookupDto
import com.sankrav.retail.features.parties.SupplierDraft
import com.sankrav.retail.features.parties.SupplierRegType
import com.sankrav.retail.features.parties.applyCustomerLookup
import com.sankrav.retail.features.parties.applySupplierLookup
import com.sankrav.retail.features.parties.buildAddCustomerJson
import com.sankrav.retail.features.parties.buildAddSupplierJson
import com.sankrav.retail.features.parties.validateCustomerDraft
import com.sankrav.retail.features.parties.validateSupplierDraft
import com.sankrav.retail.features.subscription.ShopSubscriptionStatusDto
import com.sankrav.retail.features.subscription.SubscriptionClient
import com.sankrav.retail.features.subscription.SubscriptionCommercialDto
import com.sankrav.retail.features.subscription.SubscriptionLoadResult
import com.sankrav.retail.features.subscription.SubscriptionState
import com.sankrav.retail.features.subscription.SubscriptionSuspensionDto
import com.sankrav.retail.features.subscription.SubscriptionTermDto
import com.sankrav.retail.features.subscription.applySubscriptionLoad
import com.sankrav.retail.features.subscription.daysRemaining
import com.sankrav.retail.features.subscription.formatPaisePrice
import com.sankrav.retail.features.subscription.paidEndIso
import com.sankrav.retail.features.subscription.subscriptionTimelineSteps
import com.sankrav.retail.features.subscription.summaryEndIso
import com.sankrav.retail.features.subscription.termProgressFraction
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.delay
import kotlinx.coroutines.runBlocking
import kotlinx.coroutines.test.UnconfinedTestDispatcher
import kotlinx.coroutines.test.runTest
import kotlinx.coroutines.withContext
import mockwebserver3.MockResponse
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNotEquals
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test
import java.time.Clock
import java.time.Instant
import java.time.ZoneOffset
import java.util.concurrent.TimeUnit

internal class WorkspaceFeaturesTest {
    private val validGstin = makeValidGstin("29AAACF7412K1Z")

    @Test
    fun menuHasAllTwentyTwoSubmenuItemsWithIconsAndRoleFiltering() {
        val ownerItems = visibleMenuGroups("Owner").flatMap { it.items }
        val managerItems = visibleMenuGroups("Manager").flatMap { it.items }
        val staffItems = visibleMenuGroups("Staff").flatMap { it.items }

        assertEquals(22, allMenuGroups.sumOf { it.items.size })
        assertEquals(22, ownerItems.size)
        assertTrue(ownerItems.all { it.icon != 0 })
        assertTrue(ownerItems.any { it.label == R.string.nav_customers })
        assertTrue(ownerItems.any { it.label == R.string.nav_products })
        assertTrue(ownerItems.any { it.label == R.string.nav_audit_log })

        assertFalse(managerItems.any { it.label == R.string.nav_suppliers })
        assertFalse(managerItems.any { it.label == R.string.nav_bank_accounts })
        assertFalse(managerItems.any { it.label == R.string.nav_audit_log })
        assertTrue(managerItems.any { it.label == R.string.nav_customers })

        assertEquals(7, staffItems.size)
        assertTrue(staffItems.any { it.label == R.string.nav_subscription })
        assertTrue(staffItems.any { it.label == R.string.nav_tills })
    }

    @Test
    fun subscriptionClientDecodesStatusTradingAuthorityAndBillingAccount() =
        runTest {
            val harness = MerchantHarness()
            try {
                val account = harness.owner()
                val shopId = account.activeShopId!!
                harness.enqueue(
                    """
                    {
                      "schemaVersion":1,
                      "shopId":"$shopId",
                      "evaluatedAt":"2026-12-14T10:00:00Z",
                      "state":"Grace",
                      "accountId":"11111111-1111-1111-1111-111111111111",
                      "observeOnly":false,
                      "entitlementSynchronization":"Applied",
                      "term":{
                        "state":"Grace",
                        "basis":"Paid",
                        "evidenceState":"Complete",
                        "startsAt":"2026-11-10T00:00:00Z",
                        "paidThrough":"2026-12-10T00:00:00Z",
                        "graceEndsAt":"2026-12-17T00:00:00Z",
                        "purchasedCapacity":2,
                        "memberAllowance":5,
                        "commercial":{"pricePaise":799900,"currency":"INR"}
                      },
                      "synchronization":{"state":"Applied","delivery":"Acknowledged","lastSynchronizedAt":"2026-12-14T09:55:00Z"}
                    }
                    """.trimIndent(),
                )
                harness.enqueue(
                    """
                    {
                      "schemaVersion":1,
                      "shopId":"$shopId",
                      "authorityVerifiedAt":"2026-12-14T10:00:00Z",
                      "validUntil":"2026-12-17T00:00:00Z",
                      "enforced":true
                    }
                    """.trimIndent(),
                )
                harness.enqueue(
                    """{"accounts":[{"accountId":"11111111-1111-1111-1111-111111111111","name":"Sankrav Billing"}]}""",
                )

                val client = SubscriptionClient(harness.api, harness.sessions)
                val result = client.fetch(account)
                assertTrue(result is SubscriptionLoadResult.Loaded)
                val state = applySubscriptionLoad(SubscriptionState(), result)
                assertTrue(state.needsAttention)
                assertFalse(state.isCritical)
                assertEquals("Sankrav Billing", state.billingAccountName)
                assertNotNull(state.authority)
                assertEquals("\u20B97,999", formatPaisePrice(SubscriptionCommercialDto(799900, "INR")))
            } finally {
                harness.close()
            }
        }

    @Test
    fun customerValidationAndPayloadHonorCreditAndCrossCreateRules() {
        assertEquals(25050L, parseCreditLimitPaise("250.50"))
        assertNull(parseCreditLimitPaise("250.555"))
        assertTrue(validGstin.isValidGstin())
        assertTrue("AAACF7412K".isValidPan())

        val enforcedZero =
            CustomerDraft(
                name = "Chandra",
                phoneNumber = "9876543210",
                creditPolicyMode = CreditPolicyMode.Enforced,
                creditLimit = "0",
            )
        assertEquals(R.string.customer_credit_enforced_err, validateCustomerDraft(enforcedZero, isOwner = true, canManageCredit = true))

        val crossDraft =
            CustomerDraft(
                name = "Kaveri Mart",
                phoneNumber = "9876543210",
                address = "42 MG Road",
                gstin = validGstin,
                registrationType = CustomerRegType.Regular,
                stateCode = "29",
                supplierCity = "Bengaluru",
                supplierPin = "560038",
                creditPolicyMode = CreditPolicyMode.Enforced,
                creditLimit = "15000",
                creditTermsDays = "30",
                alsoAddAsSupplier = true,
            )
        assertNull(validateCustomerDraft(crossDraft, isOwner = true, canManageCredit = true))
        val payload = buildAddCustomerJson(crossDraft, isOwner = true, canManageCredit = true)
        assertEquals("Enforced", payload["creditPolicyMode"]?.toString()?.trim('"'))
        assertEquals("true", payload["alsoAddAsSupplier"]?.toString())
        assertEquals("Bengaluru", payload["supplierCity"]?.toString()?.trim('"'))
    }

    @Test
    fun supplierValidationAndPartyClientLookupWorkEndToEnd() =
        runTest {
            val badPan =
                SupplierDraft(
                    name = "Fresh Foods",
                    address = "APMC Yard",
                    city = "Bengaluru",
                    pin = "560022",
                    registrationType = SupplierRegType.Regular,
                    gstin = validGstin,
                    stateCode = "29",
                    pan = "BBBBB1111B",
                )
            assertNotNull(validateSupplierDraft(badPan))

            val overseas =
                SupplierDraft(
                    name = "Global Imports",
                    address = "10 Harbor Rd",
                    city = "Singapore",
                    pin = "018956",
                    registrationType = SupplierRegType.Overseas,
                )
            assertNull(validateSupplierDraft(overseas))
            val overseasPayload = buildAddSupplierJson(overseas)
            assertEquals("96", overseasPayload["stateCode"]?.toString()?.trim('"'))

            val harness = MerchantHarness()
            try {
                val account = harness.owner()
                harness.enqueue(
                    """
                    {
                      "gstin":"$validGstin",
                      "lookupId":"22222222-2222-2222-2222-222222222222",
                      "tradeName":"Fresh Foods Wholesale",
                      "legalName":"Fresh Foods Enterprises Pvt Ltd",
                      "status":"Active",
                      "taxpayerType":"Regular",
                      "address":{"full":"Plot 14 APMC","city":"Bengaluru","pincode":"560022"}
                    }
                    """.trimIndent(),
                )
                val client = PartyClient(harness.api, harness.sessions, Clock.fixed(Instant.parse("2026-12-14T10:00:00Z"), ZoneOffset.UTC))
                val lookup = client.lookupGst(account, validGstin, "supplier")
                assertTrue(lookup is PartyCallResult.Success)
                assertNotEquals("", (lookup as PartyCallResult.Success).value.tradeName)

                harness.enqueue(
                    """
                    [
                      {
                        "supplierId":"33333333-3333-3333-3333-333333333333",
                        "name":"System Supplier",
                        "contactPersonName":null,
                        "contactPersonPhone":null,
                        "address":null,
                        "city":null,
                        "stateCode":null,
                        "pin":null,
                        "isSystem":true,
                        "isActive":true,
                        "isPreferred":false,
                        "balanceDue":0.0,
                        "registrationType":"Unregistered"
                      }
                    ]
                    """.trimIndent(),
                )
                val loaded = client.loadSuppliers(account)
                assertTrue(loaded is PartyCallResult.Success)
                assertEquals("System Supplier", (loaded as PartyCallResult.Success).value.single().name)
            } finally {
                harness.close()
            }
        }

    @Test
    fun gstLookupClassifiesCompositionAndSezVariantsForCustomersAndSuppliers() {
        val compLookup = PartyGstLookupDto(gstin = validGstin, lookupId = "id-1", taxpayerType = "Composition Scheme")
        val compTaxpayer = PartyGstLookupDto(gstin = validGstin, lookupId = "id-2", taxpayerType = "Composition Taxpayer")
        val sezUnit = PartyGstLookupDto(gstin = validGstin, lookupId = "id-3", taxpayerType = "SEZ Unit")
        val sezDev = PartyGstLookupDto(gstin = validGstin, lookupId = "id-4", taxpayerType = "SEZ Developer")

        assertEquals(CustomerRegType.Composition, applyCustomerLookup(CustomerDraft(), compLookup).registrationType)
        assertEquals(CustomerRegType.Composition, applyCustomerLookup(CustomerDraft(), compTaxpayer).registrationType)
        assertEquals(CustomerRegType.Sez, applyCustomerLookup(CustomerDraft(), sezUnit).registrationType)
        assertEquals(CustomerRegType.Sez, applyCustomerLookup(CustomerDraft(), sezDev).registrationType)

        assertEquals(SupplierRegType.Composition, applySupplierLookup(SupplierDraft(), compLookup).registrationType)
        assertEquals(SupplierRegType.Sez, applySupplierLookup(SupplierDraft(), sezUnit).registrationType)
        assertEquals(SupplierRegType.Sez, applySupplierLookup(SupplierDraft(), sezDev).registrationType)
    }

    @Test
    fun subscriptionTimelineHidesUnderEnforcedSuspensionOrClosure() {
        val activeTerm = SubscriptionTermDto(state = "Active", basis = "Paid")
        val enforced =
            ShopSubscriptionStatusDto(
                state = "Active",
                term = activeTerm,
                enforcedSuspensionMode = "Trading",
                suspension = SubscriptionSuspensionDto(mode = "Trading", customerExplanation = "Review"),
            )
        assertTrue(subscriptionTimelineSteps(enforced, isOwner = true).isEmpty())
        assertTrue(SubscriptionState(status = enforced).isCritical)

        val recordedOnly =
            ShopSubscriptionStatusDto(
                state = "Active",
                term = activeTerm,
                observeOnly = true,
                suspension = SubscriptionSuspensionDto(mode = "Trading", customerExplanation = "Saved"),
            )
        assertFalse(subscriptionTimelineSteps(recordedOnly, isOwner = true).isEmpty())
        assertFalse(SubscriptionState(status = recordedOnly).isCritical)

        val closed = ShopSubscriptionStatusDto(state = "Active", term = activeTerm, closedAt = "2026-12-14T10:00:00Z")
        assertTrue(subscriptionTimelineSteps(closed, isOwner = true).isEmpty())

        val now = Instant.parse("2026-12-09T12:00:00Z")
        val paidWithGrace =
            ShopSubscriptionStatusDto(
                state = "Active",
                term =
                    SubscriptionTermDto(
                        state = "Active",
                        basis = "Paid",
                        startsAt = "2026-11-10T12:00:00Z",
                        paidThrough = "2026-12-10T12:00:00Z",
                        graceEndsAt = "2026-12-17T12:00:00Z",
                        accessEndsAt = "2026-12-17T12:00:00Z",
                    ),
            )
        assertEquals(1L, daysRemaining(paidWithGrace, now))
        assertTrue((termProgressFraction(paidWithGrace.term, now) ?: 0f) > 0.9f)
        val inGrace = paidWithGrace.copy(state = "Grace")
        assertEquals("2026-12-17T12:00:00Z", summaryEndIso(inGrace))
        assertEquals("2026-12-10T12:00:00Z", paidEndIso(inGrace.term))
    }

    @Test
    fun clientsCatchStorageFailureDuringCredentialRotation() =
        runTest {
            MerchantHarness().use { harness ->
                val account = harness.owner()
                harness.secrets.failWrite = { true }
                harness.enqueue("""{"code":"Auth.Expired"}""", status = 401)
                val subResult = SubscriptionClient(harness.api, harness.sessions).fetch(account)
                assertTrue(subResult is SubscriptionLoadResult.Failed || subResult is SubscriptionLoadResult.Expired)

                harness.enqueue("""{"code":"Auth.Expired"}""", status = 401)
                val partyClient = PartyClient(harness.api, harness.sessions, harness.clock)
                val partyResult = partyClient.loadCustomers(account)
                assertTrue(partyResult is PartyCallResult.Failed || partyResult is PartyCallResult.Expired)
            }
        }

    @Test
    fun staleCustomerLookupDoesNotOverwriteNewDraft() =
        runBlocking {
            MerchantHarness().use { harness ->
                val (services, account) = ownerServices(harness)
                var state = RetailState(stage = Stage.Dashboard, account = account)
                val controller = WorkspaceController(this, { state }, { state = it }, { services }, {})
                enqueueDelayed(
                    harness,
                    """{"gstin":"$validGstin","lookupId":"22222222-2222-2222-2222-222222222222","tradeName":"Stale Corp"}""",
                    150,
                )
                controller.onParty(PartyAction.OpenAddCustomer)
                controller.onParty(PartyAction.EditCustomer(state.parties.customerDraft.copy(lookupGstin = validGstin)))
                controller.onParty(PartyAction.LookupCustomerGst)
                assertNotNull(withContext(Dispatchers.IO) { harness.server.takeRequest(2, TimeUnit.SECONDS) })
                controller.onParty(PartyAction.CloseAddCustomer)
                controller.onParty(PartyAction.OpenAddCustomer)
                delay(250)
                assertEquals("", state.parties.customerDraft.name)
                assertFalse(state.parties.submitting)
            }
        }

    @Test
    fun editedGstinAndPreviousSaveDoNotClobberActiveCustomerDraft() =
        runBlocking {
            MerchantHarness().use { harness ->
                val (services, account) = ownerServices(harness)
                var state = RetailState(stage = Stage.Dashboard, account = account)
                val controller = WorkspaceController(this, { state }, { state = it }, { services }, {})
                val otherGstin = makeValidGstin("27AAACF7412K1Z")

                enqueueDelayed(
                    harness,
                    """{"gstin":"$validGstin","lookupId":"22222222-2222-2222-2222-222222222222","tradeName":"Wrong Business"}""",
                    150,
                )
                controller.onParty(PartyAction.OpenAddCustomer)
                controller.onParty(PartyAction.EditCustomer(state.parties.customerDraft.copy(lookupGstin = validGstin)))
                controller.onParty(PartyAction.LookupCustomerGst)
                assertNotNull(withContext(Dispatchers.IO) { harness.server.takeRequest(2, TimeUnit.SECONDS) })
                controller.onParty(PartyAction.EditCustomer(state.parties.customerDraft.copy(lookupGstin = otherGstin)))
                delay(250)
                assertEquals("", state.parties.customerDraft.name)
                assertEquals(otherGstin, state.parties.customerDraft.lookupGstin)

                enqueueDelayed(
                    harness,
                    """{"customerId":"cust-1","name":"First Customer","phoneNumber":"9876543210","isActive":true}""",
                    150,
                )
                controller.onParty(PartyAction.EditCustomer(CustomerDraft(name = "First Customer", phoneNumber = "9876543210")))
                controller.onParty(PartyAction.SubmitCustomer)
                assertNotNull(withContext(Dispatchers.IO) { harness.server.takeRequest(2, TimeUnit.SECONDS) })
                controller.onParty(PartyAction.CloseAddCustomer)
                controller.onParty(PartyAction.OpenAddCustomer)
                controller.onParty(PartyAction.EditCustomer(state.parties.customerDraft.copy(name = "Second Draft")))
                delay(250)
                assertTrue(state.parties.addingCustomer)
                assertEquals("Second Draft", state.parties.customerDraft.name)
                assertEquals(1, state.parties.customers.size)
            }
        }

    @Test
    fun concurrentSavesAndDelayedRefreshKeepCreatedCustomers() =
        runBlocking {
            MerchantHarness().use { harness ->
                val (services, account) = ownerServices(harness)
                var state = RetailState(stage = Stage.Dashboard, account = account)
                val controller = WorkspaceController(this, { state }, { state = it }, { services }, {})

                enqueueDelayed(
                    harness,
                    """[{"customerId":"existing-1","name":"Existing","phoneNumber":"9000000001","isActive":true}]""",
                    250,
                )
                enqueueDelayed(
                    harness,
                    """{"customerId":"cust-1","name":"First","phoneNumber":"9876543210","isActive":true}""",
                    120,
                )
                harness.enqueue("""{"customerId":"cust-2","name":"Second","phoneNumber":"9876543211","isActive":true}""")
                val reloadedList =
                    """[{"customerId":"existing-1","name":"Existing","phoneNumber":"9000000001","isActive":true},""" +
                        """{"customerId":"cust-2","name":"Second","phoneNumber":"9876543211","isActive":true}]"""
                harness.enqueue(reloadedList)
                controller.onParty(PartyAction.RefreshCustomers)
                assertNotNull(withContext(Dispatchers.IO) { harness.server.takeRequest(2, TimeUnit.SECONDS) })
                controller.onParty(PartyAction.OpenAddCustomer)
                controller.onParty(PartyAction.EditCustomer(CustomerDraft(name = "First", phoneNumber = "9876543210")))
                controller.onParty(PartyAction.SubmitCustomer)
                assertNotNull(withContext(Dispatchers.IO) { harness.server.takeRequest(2, TimeUnit.SECONDS) })
                controller.onParty(PartyAction.CloseAddCustomer)
                controller.onParty(PartyAction.OpenAddCustomer)
                controller.onParty(PartyAction.EditCustomer(CustomerDraft(name = "Second", phoneNumber = "9876543211")))
                controller.onParty(PartyAction.SubmitCustomer)
                assertNotNull(withContext(Dispatchers.IO) { harness.server.takeRequest(2, TimeUnit.SECONDS) })
                assertNotNull(withContext(Dispatchers.IO) { harness.server.takeRequest(2, TimeUnit.SECONDS) })
                delay(350)
                val ids = state.parties.customers.mapTo(mutableSetOf()) { it.customerId }
                assertEquals(setOf("existing-1", "cust-1", "cust-2"), ids)
            }
        }

    @OptIn(ExperimentalCoroutinesApi::class)
    @Test
    fun invalidCustomerAndSupplierSubmissionsFailCleanlyWithoutCrashing() =
        runTest(UnconfinedTestDispatcher()) {
            MerchantHarness().use { harness ->
                val (services, account) = ownerServices(harness)
                var state = RetailState(stage = Stage.Dashboard, account = account)
                val controller = WorkspaceController(this, { state }, { state = it }, { services }, {})
                controller.onParty(PartyAction.OpenAddCustomer)
                controller.onParty(PartyAction.SubmitCustomer)
                assertNotNull(state.parties.error)
                assertFalse(state.parties.submitting)
                controller.onParty(PartyAction.OpenAddSupplier)
                controller.onParty(PartyAction.SubmitSupplier)
                assertNotNull(state.parties.error)
                assertFalse(state.parties.submitting)
            }
        }

    private suspend fun ownerServices(harness: MerchantHarness): Pair<RetailServices, com.sankrav.retail.core.session.Account> {
        val services = RetailServices(harness.api, harness.secrets, harness.clock)
        val shop = checkNotNull(harness.login.shops).single().copy(role = "Owner")
        return services to services.sessions.signIn(harness.login.copy(shops = listOf(shop)))
    }

    private fun enqueueDelayed(
        harness: MerchantHarness,
        body: String,
        delayMs: Long,
    ) {
        harness.server.enqueue(
            MockResponse
                .Builder()
                .code(200)
                .bodyDelay(delayMs, TimeUnit.MILLISECONDS)
                .body(body)
                .build(),
        )
    }

    private fun makeValidGstin(prefix14: String): String {
        val alphabet = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ"
        val sum =
            prefix14
                .mapIndexed { index, ch ->
                    val digit = alphabet.indexOf(ch) * (1 + index % 2)
                    digit / alphabet.length + digit % alphabet.length
                }.sum()
        val check = alphabet[(alphabet.length - sum % alphabet.length) % alphabet.length]
        return prefix14 + check
    }
}
