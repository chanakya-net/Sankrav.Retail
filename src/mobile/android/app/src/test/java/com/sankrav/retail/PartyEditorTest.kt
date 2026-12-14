package com.sankrav.retail

import com.sankrav.retail.features.parties.CustomerDraft
import com.sankrav.retail.features.parties.PartyAction
import com.sankrav.retail.features.parties.PartyDraftStore
import com.sankrav.retail.features.parties.PartyEdit
import com.sankrav.retail.features.parties.PartyKind
import com.sankrav.retail.features.parties.SupplierDraft
import com.sankrav.retail.features.parties.canResolve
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
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test
import java.util.concurrent.TimeUnit

internal class PartyEditorTest {
    private val validGstin = makeValidGstin("29AAACF7412K1Z")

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
                controller.onParty(PartyAction.EditCustomer(state.parties.customerDraft.copy(name = "Discarded")))
                assertTrue(state.parties.writing)
                assertEquals("First Customer", state.parties.customerDraft.name)
                harness.enqueue(page("[]", 0))
                awaitCondition { !state.parties.writing && state.parties.customersLoaded }
                controller.onParty(PartyAction.OpenAddCustomer)
                controller.onParty(PartyAction.EditCustomer(state.parties.customerDraft.copy(name = "Second Draft")))
                assertTrue(state.parties.addingCustomer)
                assertEquals("Second Draft", state.parties.customerDraft.name)
                assertEquals(1, state.parties.customers.size)
            }
        }

    @Test
    fun repeatedSaveWhilePendingIsBlockedAndDelayedRefreshKeepsBothCompletedCustomers() =
        runBlocking {
            MerchantHarness().use { harness ->
                val (services, account) = ownerServices(harness)
                var state = RetailState(stage = Stage.Dashboard, account = account)
                val controller = WorkspaceController(this, { state }, { state = it }, { services }, {})

                enqueueDelayed(
                    harness,
                    page("""[{"customerId":"existing-1","name":"Existing","phoneNumber":"9000000001","isActive":true}]"""),
                    250,
                )
                enqueueDelayed(
                    harness,
                    """{"customerId":"cust-1","name":"First","phoneNumber":"9876543210","isActive":true}""",
                    120,
                )
                harness.enqueue(page("""[{"customerId":"existing-1","name":"Existing","phoneNumber":"9000000001","isActive":true}]"""))
                harness.enqueue("""{"customerId":"cust-2","name":"Second","phoneNumber":"9876543211","isActive":true}""")
                controller.onParty(PartyAction.RefreshCustomers)
                assertNotNull(withContext(Dispatchers.IO) { harness.server.takeRequest(2, TimeUnit.SECONDS) })
                controller.onParty(PartyAction.OpenAddCustomer)
                controller.onParty(PartyAction.EditCustomer(CustomerDraft(name = "First", phoneNumber = "9876543210")))
                controller.onParty(PartyAction.SubmitCustomer)
                assertNotNull(withContext(Dispatchers.IO) { harness.server.takeRequest(2, TimeUnit.SECONDS) })
                controller.onParty(PartyAction.CloseAddCustomer)
                controller.onParty(PartyAction.OpenAddCustomer)
                controller.onParty(PartyAction.SubmitCustomer)
                assertTrue(state.parties.writing)
                assertEquals("First", state.parties.customerDraft.name)
                awaitCondition { state.parties.customersLoaded && !state.parties.customersLoading }
                assertEquals(3, harness.server.requestCount)
                controller.onParty(PartyAction.OpenAddCustomer)
                controller.onParty(PartyAction.EditCustomer(CustomerDraft(name = "Second", phoneNumber = "9876543211")))
                controller.onParty(PartyAction.SubmitCustomer)
                awaitCondition { !state.parties.writing }
                assertEquals(4, harness.server.requestCount)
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

    private suspend fun awaitCondition(condition: () -> Boolean) {
        kotlinx.coroutines.withTimeout(4_000) {
            while (!condition()) delay(10)
        }
    }

    @Test
    fun pendingCooldownStopsOnlyTheAffectedLookup() =
        runBlocking {
            MerchantHarness().use { harness ->
                val (services, account) = ownerServices(harness)
                var state = RetailState(stage = Stage.Dashboard, account = account)
                val controller = WorkspaceController(this, { state }, { state = it }, { services }, {})
                controller.onParty(PartyAction.OpenAddCustomer)
                controller.onParty(PartyAction.EditCustomer(CustomerDraft(lookupGstin = validGstin)))
                harness.enqueue("""{"retryAfterSeconds":10}""", 202)
                controller.onParty(PartyAction.LookupCustomerGst)
                awaitCondition { state.parties.throttled.isNotEmpty() }
                controller.onParty(PartyAction.LookupCustomerGst)
                assertFalse(state.parties.submitting)
                assertEquals(1, harness.server.requestCount)
                controller.cancelAll()
            }
        }

    private fun page(
        items: String,
        count: Int = 1,
    ) = """{"pageNumber":1,"pageSize":20,"totalCount":$count,"items":$items}"""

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

    @Test
    fun lostSaveSurvivesRestartAndBlocksRetryUntilDirectoryWasReviewed() =
        runBlocking {
            MerchantHarness().use { harness ->
                val (services, account) = ownerServices(harness)
                var state = RetailState(stage = Stage.Dashboard, account = account)
                val controller = WorkspaceController(this, { state }, { state = it }, { services }, {})
                val draft = CustomerDraft(name = "Check", phoneNumber = "+919876543210")
                controller.onParty(PartyAction.OpenAddCustomer)
                controller.onParty(PartyAction.EditCustomer(draft))
                harness.drop()
                harness.enqueue(page("[]", 0))
                controller.onParty(PartyAction.SubmitCustomer)
                awaitCondition { state.parties.pending != null }
                controller.onParty(PartyAction.SubmitCustomer)
                controller.onParty(PartyAction.OpenAddCustomer)
                assertFalse(state.parties.addingCustomer)
                val restarted = PartyDraftStore(harness.secrets)
                assertEquals(PartyKind.Customer, restarted.restore(account).pending)
                assertNull(restarted.restore(account.copy(userId = OTHER_ID)).pending)
                awaitCondition { state.parties.canResolve(PartyKind.Customer) }
                controller.onParty(PartyAction.Resolve(PartyKind.Customer, resume = true))
                awaitCondition { state.parties.addingCustomer }
                assertEquals(draft, state.parties.customerDraft)
                assertNull(restarted.restore(account).pending)
                harness.expect("POST", "customers")
                harness.expect("GET", "customers/directory?pageNumber=1&pageSize=20&search=%2B919876543210")
                assertEquals(2, harness.server.requestCount)
            }
        }

    @Test
    fun existingDraftRestoresOnlyWithinTheSameScopeAndInvalidatesOldProof() =
        runBlocking {
            MerchantHarness().use { harness ->
                val (services, account) = ownerServices(harness)
                val draft = SupplierDraft(name = "Draft", lookupId = OTHER_ID)
                services.edits.save(account, PartyEdit(account.sessionId, supplier = draft))
                val restored = services.edits.restore(account.copy(sessionId = OTHER_ID))
                assertTrue(restored.addingSupplier)
                assertTrue(restored.supplierDraft.lookupExpired)
                assertEquals("Draft", restored.supplierDraft.name)
                assertFalse(services.edits.restore(account.copy(activeShopId = OTHER_ID)).addingSupplier)
            }
        }
}
