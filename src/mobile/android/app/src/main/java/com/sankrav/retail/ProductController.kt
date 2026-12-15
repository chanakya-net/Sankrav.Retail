package com.sankrav.retail

import com.sankrav.retail.core.api.ApiFailure
import com.sankrav.retail.core.api.ProtocolFailure
import com.sankrav.retail.core.session.Account
import com.sankrav.retail.core.session.ScopeChanged
import com.sankrav.retail.core.session.SessionExpired
import com.sankrav.retail.core.storage.StorageFailure
import com.sankrav.retail.core.ui.Problem
import com.sankrav.retail.core.ui.safeProblem
import com.sankrav.retail.features.products.ProductAction
import com.sankrav.retail.features.products.ProductDraft
import com.sankrav.retail.features.products.ProductEdit
import com.sankrav.retail.features.products.ProductFilter
import com.sankrav.retail.features.products.ProductsState
import com.sankrav.retail.features.products.canManageProducts
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Job
import kotlinx.coroutines.delay
import kotlinx.coroutines.ensureActive
import kotlinx.coroutines.launch
import java.io.IOException
import java.time.Duration
import java.time.Instant
import java.util.UUID

internal class ProductController(
    private val scope: CoroutineScope,
    private val read: () -> RetailState,
    private val publish: (RetailState) -> Unit,
    private val services: () -> RetailServices,
    private val expire: (Problem) -> Unit,
) {
    private val client get() = services().products
    private var task: Job? = null
    private var autosave: Job? = null
    private var cooldown: Job? = null
    private var state: ProductsState
        get() = read().products
        set(value) = publish(read().copy(products = value))

    fun cancel() {
        task?.cancel()
        autosave?.cancel()
        cooldown?.cancel()
    }

    suspend fun restore(account: Account): ProductsState =
        try {
            client.restore(account)
        } catch (_: StorageFailure) {
            ProductsState(error = Problem(R.string.storage_unavailable))
        }

    fun dispatch(action: ProductAction) {
        val current = read()
        val owner = current.account ?: return
        if (current.stage != Stage.Dashboard || !owner.canManageProducts || state.saving) return
        if (state.replacementBarcode != null) {
            resolveBarcode(action)
            return
        }
        if (action is ProductAction.Scan) {
            applyScan(owner, action.barcode)
            return
        }
        if (state.adding) {
            editor(owner, action)
            return
        }
        if (state.cooling) return
        when (action) {
            ProductAction.Refresh -> refresh(owner)
            is ProductAction.Page -> if (state.canRefresh) load(owner, state.copy(page = action.number))
            is ProductAction.Search -> if (!state.pending) load(owner, state.copy(search = action.text, page = 1), debounce = true)
            is ProductAction.Filter -> if (!state.pending) load(owner, state.copy(filter = action.value, page = 1))
            ProductAction.Add -> if (!state.pending) open(owner, ProductEdit(ProductDraft()))
            ProductAction.Review, ProductAction.Found -> resolve(owner, action)
            else -> Unit
        }
    }

    private fun resolveBarcode(action: ProductAction) {
        val proposed = state.replacementBarcode ?: return
        when (action) {
            ProductAction.ReplaceBarcode -> {
                state = state.withBarcode(proposed)
                persist(immediate = true)
            }

            ProductAction.KeepBarcode -> {
                state = state.copy(replacementBarcode = null)
            }

            else -> {
                return
            }
        }
    }

    private fun applyScan(
        owner: Account,
        barcode: String,
    ) {
        if (state.pending || state.cooling) return
        val revision = state.barcodeRevision + 1
        val draft = state.edit?.draft
        if (draft == null) {
            val query = state.copy(search = barcode, filter = ProductFilter.All, page = 1, barcodeRevision = revision)
            load(owner, query)
        } else {
            if (state.loading || state.mode == null) return
            val next = state.offerBarcode(barcode)
            state = next
            if (next.edit?.draft != draft) persist(immediate = true)
        }
    }

    private fun editor(
        owner: Account,
        action: ProductAction,
    ) {
        val edit = state.edit ?: return
        when (action) {
            is ProductAction.Edit -> {
                val error = state.error.takeIf { state.cooling || state.mode == null }
                state = state.copy(edit = ProductEdit(action.change(edit.draft)), error = error)
                persist()
            }

            ProductAction.Cancel -> {
                autosave?.cancel()
                run(owner, state.copy(saving = true)) {
                    client.write(owner, null)
                    // Closing the draft is local. The server's retry window still applies to the catalogue.
                    ProductsState(
                        cooling = state.cooling,
                        error = if (state.cooling) Problem(R.string.throttled) else null,
                    )
                }
            }

            ProductAction.Refresh -> {
                if (!state.cooling) open(owner, edit)
            }

            ProductAction.Generate -> {
                generate(owner, edit)
            }

            ProductAction.Save -> {
                if (!state.cooling) save(owner, edit)
            }

            else -> {
                return
            }
        }
    }

    private fun generate(
        owner: Account,
        edit: ProductEdit,
    ) {
        if (state.cooling || state.loading || state.mode == null) return
        run(owner, state.copy(saving = true)) {
            // The generator advances a shop sequence. Preserve the existing draft before sending.
            client.write(owner, edit)
            val next = state.offerBarcode(client.generate(owner))
            if (next.edit != edit) client.write(owner, next.edit)
            next
        }
    }

    fun persist(immediate: Boolean = false) {
        val account = read().account ?: return
        if (!state.adding || state.saving || read().stage != Stage.Dashboard) return
        val edit = state.edit
        autosave?.cancel()
        autosave =
            scope.launch {
                if (!immediate) delay(250)
                try {
                    client.write(account, edit)
                } catch (_: StorageFailure) {
                    ensureActive()
                    if (active(account) && state.edit == edit) state = state.copy(error = Problem(R.string.storage_unavailable))
                }
            }
    }

    private fun open(
        account: Account,
        edit: ProductEdit,
    ) {
        run(account, ProductsState(edit = edit, loading = true)) {
            val mode = client.mode(account)
            state.copy(mode = mode)
        }
    }

    private fun refresh(owner: Account) {
        if (state.loading) return
        val query = state.copy(loading = true, error = null, saved = if (state.total == null) state.saved else null)
        run(owner, query) { client.browse(owner, query) }
    }

    private fun load(
        account: Account,
        next: ProductsState,
        debounce: Boolean = false,
    ) {
        val query =
            next.copy(
                rows = emptyList(),
                total = null,
                hasNext = false,
                loading = true,
                saved = null,
            )
        run(account, query) {
            if (debounce) delay(280)
            client.browse(account, query.copy(error = null))
        }
    }

    private fun save(
        account: Account,
        edit: ProductEdit,
    ) {
        val mode = state.mode ?: return
        edit.draft.validate(mode)?.let {
            state = state.copy(error = Problem(it))
            return
        }
        val pending = edit.copy(transaction = UUID.randomUUID().toString())
        run(account, state.copy(saving = true), submitting = true) {
            val product = client.create(account, pending, mode)
            ProductsState(saved = product.name)
        }
    }

    private fun resolve(
        account: Account,
        action: ProductAction,
    ) {
        val edit = state.edit ?: return
        val transaction = edit.transaction ?: return
        if (state.total == null || state.loading || state.error != null) return
        val found = action == ProductAction.Found
        if (found && state.rows.isEmpty()) return
        if (!found && state.hasNext) return
        run(account, state.copy(saving = true)) {
            val next = if (found) null else edit.copy(transaction = null)
            client.write(account, next, transaction)
            ProductsState(edit = next)
        }
    }

    private fun active(account: Account) = read().let { it.stage == Stage.Dashboard && it.account == account }

    private fun run(
        account: Account,
        start: ProductsState,
        submitting: Boolean = false,
        operation: suspend () -> ProductsState,
    ) {
        task?.cancel()
        autosave?.cancel()
        state = start.copy(error = null)
        task =
            scope.launch {
                try {
                    val result = operation()
                    ensureActive()
                    if (active(account)) state = result.copy(saving = false, loading = false)
                } catch (failure: ApiFailure) {
                    if (!active(account)) return@launch
                    if (failure.status == 401) {
                        expire(Problem(R.string.session_expired))
                    } else {
                        fail(account, failure.safeProblem(), submitting)
                    }
                } catch (_: SessionExpired) {
                    if (active(account)) expire(Problem(R.string.session_expired))
                } catch (_: ScopeChanged) {
                    return@launch
                } catch (_: StorageFailure) {
                    if (!active(account)) return@launch
                    val problem = Problem(R.string.storage_unavailable)
                    if (services().sessions.hasSession()) fail(account, problem, submitting) else expire(problem)
                } catch (_: ProtocolFailure) {
                    fail(account, Problem(R.string.error_generic), submitting)
                } catch (_: IOException) {
                    fail(account, Problem(R.string.offline), submitting)
                }
            }
    }

    private suspend fun fail(
        account: Account,
        problem: Problem,
        submitting: Boolean,
    ) {
        val restored = if (submitting) restore(account) else null
        kotlin.coroutines.coroutineContext.ensureActive()
        if (!active(account)) return
        val pending = restored?.takeIf { it.pending }
        val delayMs = problem.retryAt?.let { Duration.between(Instant.now(), it).toMillis() } ?: 0
        if (delayMs <= 0) {
            state = pending ?: state.copy(loading = false, saving = false, error = problem)
            return
        }
        // Publish the pending draft and its retry restriction together so the view cannot start a read.
        val notice = if (pending != null) Problem(R.string.throttled, problem.retryAt) else problem
        state = (pending ?: state).copy(loading = false, saving = false, error = notice, cooling = true)
        cooldown?.cancel()
        cooldown =
            scope.launch {
                delay(delayMs)
                if (active(account)) state = state.copy(cooling = false)
            }
    }
}
