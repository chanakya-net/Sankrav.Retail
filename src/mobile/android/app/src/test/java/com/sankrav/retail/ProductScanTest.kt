package com.sankrav.retail

import com.sankrav.retail.core.ui.Problem
import com.sankrav.retail.features.products.ProductAction
import com.sankrav.retail.features.products.ProductDraft
import com.sankrav.retail.features.products.ProductEdit
import com.sankrav.retail.features.products.ProductFilter
import com.sankrav.retail.features.products.ProductsState
import com.sankrav.retail.features.products.SalesMode
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.runBlocking
import kotlinx.coroutines.test.runTest
import mockwebserver3.MockResponse
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

internal class ProductScanTest {
    private val code = "0012345678905"
    private val draft = ProductDraft(name = "Rice", unit = "KG")

    private fun setup(
        scope: CoroutineScope,
        services: RetailServices,
        initial: RetailState,
        receive: (RetailState) -> Unit,
    ): ProductController {
        var current = initial
        return ProductController(
            scope,
            { current },
            {
                current = it
                receive(it)
            },
            { services },
            { error("Unexpected sign out") },
        )
    }

    @Test
    fun scanningInTheCatalogueResetsFiltersAndSearchesTheWholeShop() =
        runBlocking {
            MerchantHarness().use { harness ->
                val services = RetailServices(harness.api, harness.secrets, harness.clock)
                val owner = services.sessions.signIn(harness.login)
                val query = ProductsState(filter = ProductFilter.Inactive, page = 3)
                var state = RetailState(stage = Stage.Dashboard, account = owner, products = query)
                harness.enqueue("""{"pageNumber":1,"pageSize":20,"items":[],"totalCount":0}""")
                coroutineScope {
                    setup(this, services, state) { state = it }.dispatch(ProductAction.Scan(code))
                }
                harness.expect("GET", "items?search=$code&status=all&pageNumber=1&pageSize=20")
                assertEquals(code, state.products.search)
                assertEquals(0, state.products.total)
            }
        }

    @Test
    fun refreshKeepsCurrentPageFilterAndSearchWhileAvoidingDuplicateReads() =
        runBlocking {
            MerchantHarness().use { harness ->
                val services = RetailServices(harness.api, harness.secrets, harness.clock)
                val owner = services.sessions.signIn(harness.login)
                val query = ProductsState(filter = ProductFilter.Active, page = 2, search = "Tea", total = 24)
                var state = RetailState(stage = Stage.Dashboard, account = owner, products = query)
                harness.enqueue("""{"pageNumber":2,"pageSize":20,"items":[],"totalCount":20}""")
                coroutineScope {
                    val controller = setup(this, services, state) { state = it }
                    controller.dispatch(ProductAction.Refresh)
                    assertEquals(24, state.products.total)
                    controller.dispatch(ProductAction.Refresh)
                }
                harness.expect("GET", "items?search=Tea&status=active&pageNumber=2&pageSize=20")
                assertEquals(20, state.products.total)
                assertEquals(1, harness.server.requestCount)
            }
        }

    @Test
    fun scanningInTheEditorOnlyUpdatesTheScopedDraftAndNeverSendsACommand() =
        runBlocking {
            MerchantHarness().use { harness ->
                val services = RetailServices(harness.api, harness.secrets, harness.clock)
                val owner = services.sessions.signIn(harness.login)
                val editor = ProductsState(edit = ProductEdit(draft), mode = SalesMode.Regular)
                var state = RetailState(stage = Stage.Dashboard, account = owner, products = editor)
                coroutineScope {
                    setup(this, services, state) { state = it }.dispatch(ProductAction.Scan(code))
                }
                assertEquals(draft.copy(barcode = code), state.products.edit?.draft)
                assertEquals(state.products.edit, services.products.restore(owner).edit)
                assertEquals(0, harness.server.requestCount)
            }
        }

    @Test
    fun generationFillsOnceThenRequiresAnExplicitReplacementWithoutSavingTheProduct() =
        runBlocking {
            MerchantHarness().use { harness ->
                val services = RetailServices(harness.api, harness.secrets, harness.clock)
                val owner = services.sessions.signIn(harness.login)
                val editor = ProductsState(edit = ProductEdit(draft), mode = SalesMode.Regular)
                var state = RetailState(stage = Stage.Dashboard, account = owner, products = editor)

                suspend fun generate(value: String) {
                    harness.enqueue("""{"barcode":"$value"}""")
                    coroutineScope {
                        val controller = setup(this, services, state) { state = it }
                        controller.dispatch(ProductAction.Generate)
                        controller.dispatch(ProductAction.Generate)
                    }
                    harness.expect("POST", "items/barcodes/generate")
                }

                generate("IB-000001")
                val original = draft.copy(barcode = "IB-000001")
                assertEquals(original, state.products.edit?.draft)
                generate("IB-000002")
                assertEquals("IB-000002", state.products.replacementBarcode)
                assertEquals(
                    original,
                    services.products
                        .restore(owner)
                        .edit
                        ?.draft,
                )
                coroutineScope {
                    val controller = setup(this, services, state) { state = it }
                    controller.dispatch(ProductAction.Save)
                    controller.dispatch(ProductAction.KeepBarcode)
                }
                assertEquals(original, state.products.edit?.draft)
                generate("IB-000003")
                coroutineScope {
                    setup(this, services, state) { state = it }.dispatch(ProductAction.ReplaceBarcode)
                }
                assertEquals(
                    draft.copy(barcode = "IB-000003"),
                    services.products
                        .restore(owner)
                        .edit
                        ?.draft,
                )
                assertEquals(3, harness.server.requestCount)
            }
        }

    @Test
    fun closingRateLimitedEditorKeepsCatalogueBlocked() =
        runTest {
            MerchantHarness().use { harness ->
                val services = RetailServices(harness.api, harness.secrets, harness.clock)
                val owner = services.sessions.signIn(harness.login)
                val editor = ProductsState(edit = ProductEdit(draft), mode = SalesMode.Regular)
                val initial = RetailState(stage = Stage.Dashboard, account = owner, products = editor)
                val state = MutableStateFlow(initial)
                val controller = setup(this, services, initial) { state.value = it }
                harness.server.enqueue(
                    MockResponse
                        .Builder()
                        .code(429)
                        .addHeader("Retry-After", "60")
                        .body("{}")
                        .build(),
                )
                try {
                    controller.dispatch(ProductAction.Generate)
                    state.first { !it.products.saving }
                    assertTrue(state.value.products.cooling)
                    controller.dispatch(ProductAction.Cancel)
                    state.first { !it.products.saving }
                    assertFalse(state.value.products.adding)
                    assertTrue(state.value.products.cooling)
                    controller.dispatch(ProductAction.Refresh)
                    controller.dispatch(ProductAction.Search("rice"))
                    controller.dispatch(ProductAction.Add)
                    assertFalse(state.value.products.loading)
                    assertFalse(state.value.products.adding)
                    assertEquals(1, harness.server.requestCount)
                } finally {
                    controller.cancel()
                }
            }
        }

    @Test
    fun taxModeErrorRemainsVisibleWhenEditing() =
        runBlocking {
            MerchantHarness().use { harness ->
                val services = RetailServices(harness.api, harness.secrets, harness.clock)
                val owner = services.sessions.signIn(harness.login)
                var state = RetailState(stage = Stage.Dashboard, account = owner)
                harness.fail("Unavailable", 503)
                coroutineScope {
                    setup(this, services, state) { state = it }.dispatch(ProductAction.Add)
                }
                val problem = checkNotNull(state.products.error)
                coroutineScope {
                    setup(this, services, state) { state = it }.dispatch(ProductAction.Edit { draft })
                }
                assertEquals(problem, state.products.error)
                assertEquals(draft, state.products.edit?.draft)
            }
        }

    @Test
    fun emptyDirectoryCannotConfirmAPendingProductAsFound() =
        runBlocking {
            MerchantHarness().use { harness ->
                val services = RetailServices(harness.api, harness.secrets, harness.clock)
                val owner = services.sessions.signIn(harness.login)
                val pending = ProductEdit(draft.copy(barcode = code), "submission")
                services.products.write(owner, pending)
                val page = ProductsState(edit = pending, search = code, total = 0)
                var state = RetailState(stage = Stage.Dashboard, account = owner, products = page)
                coroutineScope {
                    setup(this, services, state) { state = it }.dispatch(ProductAction.Found)
                }
                assertEquals(pending, services.products.restore(owner).edit)
                assertTrue(state.products.pending)
            }
        }

    @Test
    fun uncertainCreateWaitsForRetryAfterAndExplicitReconciliation() =
        runTest {
            MerchantHarness().use { harness ->
                val services = RetailServices(harness.api, harness.secrets, harness.clock)
                val owner = services.sessions.signIn(harness.login)
                val editor = ProductsState(edit = ProductEdit(draft.copy(barcode = code)), mode = SalesMode.NoGst)
                val initial = RetailState(stage = Stage.Dashboard, account = owner, products = editor)
                val state = MutableStateFlow(initial)
                val controller = setup(this, services, initial) { state.value = it }
                harness.server.enqueue(
                    MockResponse
                        .Builder()
                        .code(503)
                        .addHeader("Retry-After", "60")
                        .body("{}")
                        .build(),
                )
                harness.enqueue("""{"pageNumber":1,"pageSize":20,"items":[],"totalCount":0}""")

                controller.dispatch(ProductAction.Save)
                state.first { !it.products.saving }
                assertTrue(state.value.products.pending)
                assertTrue(state.value.products.cooling)
                assertEquals(
                    R.string.throttled,
                    state.value.products.error
                        ?.messageId,
                )
                controller.dispatch(ProductAction.Refresh)
                assertFalse(state.value.products.loading)
                testScheduler.advanceUntilIdle()
                assertFalse(state.value.products.cooling)
                assertEquals(1, harness.server.requestCount)
                assertEquals(
                    R.string.throttled,
                    state.value.products.error
                        ?.messageId,
                )
                controller.dispatch(ProductAction.Refresh)
                state.first { !it.products.loading }
                harness.expect("POST", "items")
                harness.expect("GET", "items?search=$code&status=all&pageNumber=1&pageSize=20")
                assertTrue(state.value.products.pending)
                assertEquals(2, harness.server.requestCount)
            }
        }

    @Test
    fun scanCannotClearModeErrorsOrWriteUnchangedDrafts() =
        runBlocking {
            MerchantHarness().use { harness ->
                val services = RetailServices(harness.api, harness.secrets, harness.clock)
                val owner = services.sessions.signIn(harness.login)
                val original = ProductEdit(draft.copy(barcode = "original"))
                val blocked = ProductsState(edit = original, error = Problem(R.string.offline))
                var writes = 0
                harness.secrets.failWrite = {
                    writes++
                    false
                }
                for (editor in listOf(blocked, blocked.copy(loading = true, mode = SalesMode.Regular))) {
                    var state = RetailState(stage = Stage.Dashboard, account = owner, products = editor)
                    coroutineScope {
                        setup(this, services, state) { state = it }.dispatch(ProductAction.Scan(code))
                    }
                    assertEquals(editor, state.products)
                }
                val ready = ProductsState(edit = original, mode = SalesMode.Regular)
                var state = RetailState(stage = Stage.Dashboard, account = owner, products = ready)
                coroutineScope {
                    val controller = setup(this, services, state) { state = it }
                    controller.dispatch(ProductAction.Scan("original"))
                    controller.dispatch(ProductAction.Scan(code))
                }
                assertEquals(code, state.products.replacementBarcode)
                assertEquals(original, state.products.edit)
                assertEquals(0, writes)
            }
        }

    @Test
    fun pageActionsCannotInterruptRefresh() =
        runBlocking {
            MerchantHarness().use { harness ->
                val services = RetailServices(harness.api, harness.secrets, harness.clock)
                val owner = services.sessions.signIn(harness.login)
                val page = ProductsState(page = 2, hasNext = true, total = 47, loading = true)
                var state = RetailState(stage = Stage.Dashboard, account = owner, products = page)
                coroutineScope {
                    setup(this, services, state) { state = it }.dispatch(ProductAction.Page(3))
                }
                assertEquals(page, state.products)
                assertEquals(0, harness.server.requestCount)
            }
        }
}
