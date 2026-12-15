package com.sankrav.retail

import com.sankrav.retail.core.storage.StorageFailure
import com.sankrav.retail.features.parties.CustomerDraft
import com.sankrav.retail.features.parties.PartyAction
import com.sankrav.retail.features.parties.PartyCallResult
import com.sankrav.retail.features.parties.PartyDraftStore
import com.sankrav.retail.features.parties.PartyEdit
import com.sankrav.retail.features.parties.PartyKind
import com.sankrav.retail.features.parties.SupplierDraft
import com.sankrav.retail.features.parties.canResolve
import com.sankrav.retail.features.parties.validateSupplierDraft
import kotlinx.coroutines.CompletableDeferred
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.ExperimentalCoroutinesApi
import kotlinx.coroutines.async
import kotlinx.coroutines.delay
import kotlinx.coroutines.job
import kotlinx.coroutines.joinAll
import kotlinx.coroutines.runBlocking
import kotlinx.coroutines.test.UnconfinedTestDispatcher
import kotlinx.coroutines.test.runTest
import kotlinx.coroutines.withContext
import kotlinx.coroutines.withTimeout
import mockwebserver3.MockResponse
import mockwebserver3.MockResponseBody
import okio.BufferedSink
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Test
import java.util.concurrent.CountDownLatch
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
                controller.onParty(PartyAction.OpenAddCustomer)
                controller.onParty(PartyAction.EditCustomer(state.parties.customerDraft.copy(lookupGstin = validGstin)))
                controller.onParty(PartyAction.LookupCustomerGst)
                awaitRequest(harness)
                controller.onParty(PartyAction.CloseAddCustomer)
                controller.onParty(PartyAction.OpenAddCustomer)
                harness.enqueue("""{"gstin":"$validGstin","lookupId":"22222222-2222-2222-2222-222222222222","tradeName":"Stale Corp"}""")
                awaitControllerJobs()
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

                controller.onParty(PartyAction.OpenAddCustomer)
                controller.onParty(PartyAction.EditCustomer(state.parties.customerDraft.copy(lookupGstin = validGstin)))
                controller.onParty(PartyAction.LookupCustomerGst)
                awaitRequest(harness)
                controller.onParty(PartyAction.EditCustomer(state.parties.customerDraft.copy(lookupGstin = otherGstin)))
                harness.enqueue(
                    """{"gstin":"$validGstin","lookupId":"22222222-2222-2222-2222-222222222222","tradeName":"Wrong Business"}""",
                )
                awaitControllerJobs()
                assertEquals("", state.parties.customerDraft.name)
                assertEquals(otherGstin, state.parties.customerDraft.lookupGstin)

                controller.onParty(PartyAction.EditCustomer(CustomerDraft(name = "First Customer", phoneNumber = "9876543210")))
                controller.onParty(PartyAction.SubmitCustomer)
                awaitRequest(harness)
                controller.onParty(PartyAction.CloseAddCustomer)
                controller.onParty(PartyAction.OpenAddCustomer)
                controller.onParty(PartyAction.EditCustomer(state.parties.customerDraft.copy(name = "Discarded")))
                assertTrue(state.parties.writing)
                assertEquals("First Customer", state.parties.customerDraft.name)
                harness.enqueue("""{"customerId":"cust-1","name":"First Customer","phoneNumber":"9876543210","isActive":true}""")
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

                val originalPage = page("""[{"customerId":"existing-1","name":"Existing","phoneNumber":"9000000001","isActive":true}]""")
                val delayedPage = HeldPage(originalPage)
                harness.server.enqueue(MockResponse.Builder().body(delayedPage).build())
                controller.onParty(PartyAction.RefreshCustomers)
                awaitRequest(harness)
                // Ensure the first request owns the held reply before the concurrent POST is dispatched.
                withTimeout(10_000) { delayedPage.started.await() }
                controller.onParty(PartyAction.OpenAddCustomer)
                controller.onParty(PartyAction.EditCustomer(CustomerDraft(name = "First", phoneNumber = "9876543210")))
                controller.onParty(PartyAction.SubmitCustomer)
                awaitRequest(harness)
                controller.onParty(PartyAction.CloseAddCustomer)
                controller.onParty(PartyAction.OpenAddCustomer)
                controller.onParty(PartyAction.SubmitCustomer)
                assertTrue(state.parties.writing)
                assertEquals("First", state.parties.customerDraft.name)
                harness.enqueue("""{"customerId":"cust-1","name":"First","phoneNumber":"9876543210","isActive":true}""")
                harness.enqueue(originalPage)
                try {
                    awaitCondition { state.parties.customersLoaded && !state.parties.customersLoading }
                } finally {
                    delayedPage.release()
                }
                awaitControllerJobs()
                assertEquals(3, harness.server.requestCount)
                controller.onParty(PartyAction.OpenAddCustomer)
                harness.enqueue("""{"customerId":"cust-2","name":"Second","phoneNumber":"9876543211","isActive":true}""")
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

    private suspend fun awaitRequest(harness: MerchantHarness) {
        assertNotNull(withContext(Dispatchers.IO) { harness.server.takeRequest(10, TimeUnit.SECONDS) })
    }

    private suspend fun CoroutineScope.awaitControllerJobs() {
        val pending = coroutineContext.job.children.toList()
        withTimeout(10_000) { pending.joinAll() }
    }

    private suspend fun awaitCondition(condition: () -> Boolean) {
        withTimeout(10_000) {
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

    private class HeldPage(
        body: String,
    ) : MockResponseBody {
        val started = CompletableDeferred<Unit>()
        private val bytes = body.encodeToByteArray()
        private val released = CountDownLatch(1)
        override val contentLength = bytes.size.toLong()

        override fun writeTo(sink: BufferedSink) {
            started.complete(Unit)
            check(released.await(30, TimeUnit.SECONDS)) { "Original directory read never released" }
            sink.write(bytes)
        }

        fun release() = released.countDown()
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
    fun unauthorizedCreateLeavesAnEditableDraftAndInvalidatesTheSession() =
        runBlocking {
            MerchantHarness().use { harness ->
                val (services, account) = ownerServices(harness)
                val draft = CustomerDraft(name = "Check", phoneNumber = "+919876543210")
                harness.fail("Auth.SessionInvalidated", 401)
                val result = services.parties.addCustomer(account, draft, isOwner = true, canManageCredit = true)
                assertTrue(result is PartyCallResult.Expired)
                assertFalse(services.sessions.hasSession())
                val restored = services.edits.restore(account.copy(sessionId = OTHER_ID))
                assertNull(restored.pending)
                assertTrue(restored.addingCustomer)
                assertEquals(draft, restored.customerDraft)
                harness.expect("POST", "customers")
                assertEquals(1, harness.server.requestCount)
            }
        }

    @Test
    fun unreadableEditDoesNotBlockOpeningTheWorkspaceOrAllowOverwritingAnUnknownSave() =
        runBlocking {
            MerchantHarness().use { harness ->
                val (services, account) = ownerServices(harness)
                val key = "party-v1-" + account.userId + "-" + account.activeShopId
                harness.secrets.write(key, "{broken")
                val state = services.edits.restore(account)
                assertNull(state.pending)
                assertFalse(state.addingCustomer || state.addingSupplier)
                expectFailure<StorageFailure> { services.edits.close(account, PartyKind.Customer) }
                assertEquals("{broken", harness.secrets.read(key))
            }
        }

    @Test
    fun managerCanSaveCustomerWithoutSeeingOrErasingEarlierOwnerSupplierSave() =
        runBlocking {
            MerchantHarness().use { harness ->
                val (services, owner) = ownerServices(harness)
                val supplier = SupplierDraft(name = "Owner draft")
                services.edits.save(owner, PartyEdit(owner.sessionId, supplier = supplier, pending = true))
                val managerShop = checkNotNull(owner.activeShop).copy(role = "Manager")
                val manager = services.sessions.signIn(harness.login.copy(shops = listOf(managerShop)))
                val state = services.edits.restore(manager)
                assertNull(state.pending)
                assertEquals("", state.supplierDraft.name)
                val customer = CustomerDraft(name = "Allowed", phoneNumber = "9876543210")
                services.edits.save(manager, PartyEdit(manager.sessionId, customer = customer))
                assertEquals(customer, services.edits.restore(manager).customerDraft)
                harness.enqueue("""{"customerId":"new","name":"Allowed","phoneNumber":"9876543210"}""")
                val result = services.parties.addCustomer(manager, customer, isOwner = false, canManageCredit = true)
                assertTrue(result is PartyCallResult.Success)
                assertNull(services.edits.restore(manager).pending)
                val returned = PartyDraftStore(harness.secrets).restore(owner)
                assertEquals(PartyKind.Supplier, returned.pending)
                assertEquals(supplier, returned.supplierDraft)
                harness.expect("POST", "customers")
                assertEquals(1, harness.server.requestCount)
            }
        }

    @Test
    fun aLateSupplierRefusalCannotSettleANewerManagerCustomerSave() =
        runBlocking {
            MerchantHarness().use { harness ->
                val (services, owner) = ownerServices(harness)
                val supplier = SupplierDraft(name = "Earlier", address = "Road", city = "City", pin = "400001", stateCode = "27")
                val earlier = async { services.parties.addSupplier(owner, supplier) }
                withContext(Dispatchers.IO) { harness.expect("POST", "suppliers") }
                val managerShop = checkNotNull(owner.activeShop).copy(role = "Manager")
                val manager = services.sessions.signIn(harness.login.copy(sessionId = OTHER_ID, shops = listOf(managerShop)))
                val customer = CustomerDraft(name = "Current", phoneNumber = "9876543210")
                services.edits.save(manager, PartyEdit(manager.sessionId, customer = customer, pending = true))
                harness.fail("Auth.SessionInvalidated", 401)
                assertEquals(PartyCallResult.ScopeDropped, earlier.await())
                val restored = services.edits.restore(manager)
                assertEquals(PartyKind.Customer, restored.pending)
                assertEquals(customer, restored.customerDraft)
                assertTrue(services.sessions.hasSession())
            }
        }

    @Test
    fun ownerRegainingAccessCanResolveBothLostSavesInOrder() =
        runBlocking {
            MerchantHarness().use { harness ->
                val (services, owner) = ownerServices(harness)
                val supplier = SupplierDraft(name = "Owner draft")
                services.edits.save(owner, PartyEdit(owner.sessionId, supplier = supplier, pending = true))
                val managerShop = checkNotNull(owner.activeShop).copy(role = "Manager")
                val manager = services.sessions.signIn(harness.login.copy(shops = listOf(managerShop)))
                expectFailure<StorageFailure> { services.edits.resolve(manager, resume = false) }
                val customer = CustomerDraft(name = "Check", phoneNumber = "9876543210")
                harness.drop()
                val result = services.parties.addCustomer(manager, customer, isOwner = false, canManageCredit = true)
                assertTrue(result is PartyCallResult.Failed && result.uncertain)
                val returned = services.sessions.signIn(harness.login.copy(shops = owner.shops))
                val first = services.edits.restore(returned)
                assertEquals(PartyKind.Customer, first.pending)
                var state = RetailState(stage = Stage.Dashboard, account = returned, parties = first.copy(customersLoaded = true))
                val controller = WorkspaceController(this, { state }, { state = it }, { services }, {})
                harness.enqueue(page("[]", 0))
                controller.onParty(PartyAction.Resolve(PartyKind.Customer, resume = false))
                awaitCondition { state.parties.canResolve(PartyKind.Supplier) }
                assertEquals(supplier, state.parties.supplierDraft)
                controller.onParty(PartyAction.Resolve(PartyKind.Supplier, resume = false))
                awaitCondition { state.parties.pending == null }
                assertNull(services.edits.restore(returned).pending)
                harness.expect("POST", "customers")
                harness.expect("GET", "suppliers/directory?pageNumber=1&pageSize=20&search=Owner%20draft")
                assertEquals(2, harness.server.requestCount)
            }
        }

    @Test
    fun supplierNameLimitCountsUtf16AndExistingOversizedPendingNamesRemainSearchable() =
        runBlocking {
            MerchantHarness().use { harness ->
                val (services, account) = ownerServices(harness)
                val base = "a".repeat(178) + "🚚"
                val draft = SupplierDraft(name = base, address = "Road", city = "City", pin = "400001", stateCode = "27")
                assertNull(validateSupplierDraft(draft))
                val long = draft.copy(name = base + "b")
                assertEquals(R.string.validation_failed, validateSupplierDraft(long))
                harness.fail("Invalid", 400)
                assertTrue(services.parties.addSupplier(account, long) is PartyCallResult.Failed)
                assertEquals(0, harness.server.requestCount)
                val legacy = draft.copy(name = "a" + "🚚".repeat(105))
                services.edits.save(account, PartyEdit(account.sessionId, supplier = legacy, pending = true))
                val restored = services.edits.restore(account)
                assertEquals(legacy, restored.supplierDraft)
                assertTrue(restored.supplierSearch.length in 1..200)
                assertFalse(restored.supplierSearch.last().isHighSurrogate())
                assertTrue(restored.copy(suppliersLoaded = true).canResolve(PartyKind.Supplier))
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
