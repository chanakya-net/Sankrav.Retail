package com.sankrav.retail

import com.sankrav.retail.core.session.Account
import com.sankrav.retail.core.storage.StorageFailure
import com.sankrav.retail.core.ui.Problem
import com.sankrav.retail.features.parties.CustomerDraft
import com.sankrav.retail.features.parties.PartiesState
import com.sankrav.retail.features.parties.PartyAction
import com.sankrav.retail.features.parties.PartyCallResult
import com.sankrav.retail.features.parties.PartyGstStep
import com.sankrav.retail.features.parties.PartyKind
import com.sankrav.retail.features.parties.PartyOperation
import com.sankrav.retail.features.parties.SupplierDraft
import com.sankrav.retail.features.parties.applyCustomerLookup
import com.sankrav.retail.features.parties.applySupplierLookup
import com.sankrav.retail.features.parties.canResolve
import com.sankrav.retail.features.parties.edit
import com.sankrav.retail.features.parties.isDirectoryAction
import com.sankrav.retail.features.parties.recoverySearch
import com.sankrav.retail.features.parties.resolved
import com.sankrav.retail.features.subscription.SubscriptionAction
import com.sankrav.retail.features.subscription.SubscriptionLoadResult
import com.sankrav.retail.features.subscription.applySubscriptionLoad
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Job
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch
import java.time.Duration
import java.time.Instant

internal class WorkspaceController(
    private val scope: CoroutineScope,
    private val readState: () -> RetailState,
    private val writeState: (RetailState) -> Unit,
    private val services: () -> RetailServices,
    private val onSessionExpired: (Problem) -> Unit,
) {
    private val directories = PartyDirectories(scope, readState, ::writeParties, services, onSessionExpired)
    private var subscriptionJob: Job? = null
    private var partyLookupJob: Job? = null
    private var createJob: Job? = null
    private var autosave: Job? = null
    private val cooldowns = mutableMapOf<PartyOperation, Job>()
    private var customerDraftGeneration = 0L
    private var supplierDraftGeneration = 0L

    fun cancelAll() {
        directories.cancelCustomers()
        directories.cancelSuppliers()
        subscriptionJob?.cancel()
        partyLookupJob?.cancel()
        createJob?.cancel()
        cooldowns.values.forEach(Job::cancel)
        cooldowns.clear()
        customerDraftGeneration++
        supplierDraftGeneration++
    }

    fun onSubscription(action: SubscriptionAction) {
        val current = readState()
        if (current.stage != Stage.Dashboard) return
        when (action) {
            SubscriptionAction.Refresh -> {
                loadSubscription()
            }

            SubscriptionAction.ToggleDetails -> {
                val updated = current.subscription.copy(detailsExpanded = !current.subscription.detailsExpanded)
                writeState(current.copy(subscription = updated))
            }
        }
    }

    fun loadSubscription() {
        val current = readState()
        val active = current.account ?: return
        subscriptionJob?.cancel()
        writeState(current.copy(subscription = current.subscription.copy(loading = true, error = null, authority = null)))
        subscriptionJob =
            scope.launch {
                val result = services().subscription.fetch(active)
                if (!sameScope(active)) return@launch
                if (result is SubscriptionLoadResult.Expired) {
                    onSessionExpired(result.problem)
                } else {
                    val latest = readState()
                    writeState(latest.copy(subscription = applySubscriptionLoad(latest.subscription, result)))
                }
            }
    }

    fun onParty(action: PartyAction) {
        val current = readState()
        if (current.stage != Stage.Dashboard || current.parties.writing) return
        if (current.parties.pending != null && !action.isDirectoryAction()) return
        when (action) {
            is PartyAction.Resolve -> resolve(action)
            PartyAction.RefreshCustomers -> directories.loadCustomers()
            PartyAction.RefreshSuppliers -> directories.loadSuppliers()
            is PartyAction.SearchCustomers -> directories.loadCustomers(search = action.query, page = 1)
            is PartyAction.CustomerPage -> directories.loadCustomers(page = action.number)
            is PartyAction.SearchSuppliers -> directories.loadSuppliers(search = action.query, page = 1)
            is PartyAction.SupplierPage -> directories.loadSuppliers(page = action.number)
            PartyAction.OpenAddCustomer -> openAddCustomer()
            PartyAction.CloseAddCustomer -> closeAddCustomer()
            is PartyAction.EditCustomer -> editCustomer(action.draft)
            PartyAction.LookupCustomerGst -> lookupCustomerGst()
            PartyAction.SubmitCustomer -> submitCustomer()
            PartyAction.OpenAddSupplier -> openAddSupplier()
            PartyAction.CloseAddSupplier -> closeAddSupplier()
            is PartyAction.EditSupplier -> editSupplier(action.draft)
            PartyAction.LookupSupplierGst -> lookupSupplierGst()
            PartyAction.SubmitSupplier -> submitSupplier()
        }
    }

    private fun openAddCustomer() {
        partyLookupJob?.cancel()
        customerDraftGeneration++
        writeParties {
            copy(
                addingCustomer = true,
                customerDraft = CustomerDraft(),
                submitting = false,
                error = null,
            )
        }
    }

    private fun closeAddCustomer() {
        partyLookupJob?.cancel()
        customerDraftGeneration++
        writeParties { copy(addingCustomer = false, customerDraft = CustomerDraft(), submitting = false, error = null) }
    }

    private fun editCustomer(draft: CustomerDraft) {
        val gstinChanged = draft.lookupGstin != readState().parties.customerDraft.lookupGstin
        if (gstinChanged && partyLookupJob?.isActive == true) {
            partyLookupJob?.cancel()
            customerDraftGeneration++
            writeParties { copy(customerDraft = draft, submitting = false, error = null) }
        } else {
            writeParties { copy(customerDraft = draft, error = null) }
        }
    }

    private fun openAddSupplier() {
        val role = readState().account?.activeShop?.role
        if (!role.equals("Owner", ignoreCase = true)) {
            writeParties { copy(error = Problem(R.string.access_denied)) }
            return
        }
        partyLookupJob?.cancel()
        supplierDraftGeneration++
        writeParties {
            copy(
                addingSupplier = true,
                supplierDraft = SupplierDraft(),
                submitting = false,
                error = null,
            )
        }
    }

    private fun closeAddSupplier() {
        partyLookupJob?.cancel()
        supplierDraftGeneration++
        writeParties { copy(addingSupplier = false, supplierDraft = SupplierDraft(), submitting = false, error = null) }
    }

    private fun editSupplier(draft: SupplierDraft) {
        val gstinChanged = draft.lookupGstin != readState().parties.supplierDraft.lookupGstin
        if (gstinChanged && partyLookupJob?.isActive == true) {
            partyLookupJob?.cancel()
            supplierDraftGeneration++
            writeParties { copy(supplierDraft = draft, submitting = false, error = null) }
        } else {
            writeParties { copy(supplierDraft = draft, error = null) }
        }
    }

    private fun lookupCustomerGst() {
        val active = readState().account ?: return
        val draft = readState().parties.customerDraft
        if (readState().parties.submitting || PartyOperation.CustomerLookup in readState().parties.throttled) return
        val requestedGstin = draft.lookupGstin.trim().uppercase()
        val generation = customerDraftGeneration
        partyLookupJob?.cancel()
        writeParties { copy(submitting = true, error = null) }
        partyLookupJob =
            scope.launch {
                val result = services().parties.lookupGst(active, draft.lookupGstin, "customer")
                val latest = readState().parties
                val currentGstin = latest.customerDraft.lookupGstin.trim()
                val sameDraft =
                    generation == customerDraftGeneration &&
                        latest.addingCustomer &&
                        currentGstin.equals(requestedGstin, ignoreCase = true)
                if (!sameScope(active) || !sameDraft) return@launch
                when (result) {
                    is PartyCallResult.Success -> {
                        writeParties { copy(submitting = false, customerDraft = applyCustomerLookup(customerDraft, result.value)) }
                    }

                    is PartyCallResult.Failed -> {
                        throttle(PartyOperation.CustomerLookup, result.problem)
                        writeParties { copy(submitting = false, error = result.problem) }
                    }

                    is PartyCallResult.Expired -> {
                        onSessionExpired(result.problem)
                    }

                    PartyCallResult.ScopeDropped -> {
                        writeParties { copy(submitting = false) }
                    }
                }
            }
    }

    private fun submitCustomer() {
        val active = readState().account ?: return
        val parties = readState().parties
        if (parties.submitting || !parties.addingCustomer || PartyOperation.CustomerSave in parties.throttled) return
        if (parties.customerDraft.lookupExpired) return
        val generation = customerDraftGeneration
        val role = active.activeShop?.role
        val isOwner = role.equals("Owner", ignoreCase = true)
        val canManageCredit = isOwner || role.equals("Manager", ignoreCase = true)
        autosave?.cancel()
        writeParties { copy(submitting = true, writing = true, error = null) }
        createJob =
            scope.launch {
                val result = services().parties.addCustomer(active, parties.customerDraft, isOwner, canManageCredit)
                if (!sameScope(active)) return@launch
                applyCustomerSubmitResult(result, generation, parties.customerDraft.alsoAddAsSupplier)
            }
    }

    private fun applyCustomerSubmitResult(
        result: PartyCallResult<com.sankrav.retail.features.parties.CustomerDto>,
        generation: Long,
        alsoAddAsSupplier: Boolean,
    ) {
        writeParties { copy(writing = false) }
        val sameDraft = generation == customerDraftGeneration && readState().parties.addingCustomer
        when (result) {
            is PartyCallResult.Success -> recordCreatedCustomer(result.value, sameDraft, alsoAddAsSupplier)
            is PartyCallResult.Failed -> applyCustomerSubmitError(result, sameDraft)
            is PartyCallResult.Expired -> onSessionExpired(result.problem)
            PartyCallResult.ScopeDropped -> if (sameDraft) writeParties { copy(submitting = false) }
        }
    }

    private fun recordCreatedCustomer(
        created: com.sankrav.retail.features.parties.CustomerDto,
        sameDraft: Boolean,
        alsoAddAsSupplier: Boolean,
    ) {
        val needsReload = readState().parties.let { !it.customersLoaded || it.customerSearch.isNotEmpty() || it.customerPage != 1 }
        directories.cancelCustomers()
        if (alsoAddAsSupplier) {
            directories.cancelSuppliers()
        }
        writeParties {
            copy(
                submitting = if (sameDraft) false else submitting,
                addingCustomer = if (sameDraft) false else addingCustomer,
                customersLoading = false,
                customers = listOf(created) + customers.filterNot { it.customerId == created.customerId },
                customerDraft = if (sameDraft) CustomerDraft() else customerDraft,
                suppliersLoading = if (alsoAddAsSupplier) false else suppliersLoading,
                suppliersLoaded = if (alsoAddAsSupplier) false else suppliersLoaded,
            )
        }
        if (needsReload) directories.loadCustomers(preserve = created, page = 1, search = "")
    }

    private fun applyCustomerSubmitError(
        result: PartyCallResult.Failed,
        sameDraft: Boolean,
    ) {
        if (!sameDraft) return
        throttle(PartyOperation.CustomerSave, result.problem)
        if (result.uncertain) {
            writeParties {
                copy(submitting = false, addingCustomer = false, pending = PartyKind.Customer, customersLoaded = false)
            }
            directories.loadCustomers(
                page = 1,
                search =
                    readState()
                        .parties.customerDraft.phoneNumber
                        .trim(),
            )
            return
        }
        writeParties {
            val nextDraft =
                if (result.expiredLookup) customerDraft.copy(lookupExpired = true, step = PartyGstStep.Form) else customerDraft
            copy(submitting = false, error = result.problem, customerDraft = nextDraft)
        }
    }

    private fun lookupSupplierGst() {
        val active = readState().account ?: return
        val draft = readState().parties.supplierDraft
        if (readState().parties.submitting || PartyOperation.SupplierLookup in readState().parties.throttled) return
        val requestedGstin = draft.lookupGstin.trim().uppercase()
        val generation = supplierDraftGeneration
        partyLookupJob?.cancel()
        writeParties { copy(submitting = true, error = null) }
        partyLookupJob =
            scope.launch {
                val result = services().parties.lookupGst(active, draft.lookupGstin, "supplier")
                val latest = readState().parties
                val currentGstin = latest.supplierDraft.lookupGstin.trim()
                val sameDraft =
                    generation == supplierDraftGeneration &&
                        latest.addingSupplier &&
                        currentGstin.equals(requestedGstin, ignoreCase = true)
                if (!sameScope(active) || !sameDraft) return@launch
                when (result) {
                    is PartyCallResult.Success -> {
                        writeParties { copy(submitting = false, supplierDraft = applySupplierLookup(supplierDraft, result.value)) }
                    }

                    is PartyCallResult.Failed -> {
                        throttle(PartyOperation.SupplierLookup, result.problem)
                        writeParties { copy(submitting = false, error = result.problem) }
                    }

                    is PartyCallResult.Expired -> {
                        onSessionExpired(result.problem)
                    }

                    PartyCallResult.ScopeDropped -> {
                        writeParties { copy(submitting = false) }
                    }
                }
            }
    }

    private fun submitSupplier() {
        val active = readState().account ?: return
        val parties = readState().parties
        if (parties.submitting || !parties.addingSupplier || PartyOperation.SupplierSave in parties.throttled) return
        if (parties.supplierDraft.lookupExpired) return
        val generation = supplierDraftGeneration
        autosave?.cancel()
        writeParties { copy(submitting = true, writing = true, error = null) }
        createJob =
            scope.launch {
                val result = services().parties.addSupplier(active, parties.supplierDraft)
                if (!sameScope(active)) return@launch
                applySupplierSubmitResult(result, generation, parties.supplierDraft.alsoAddAsCustomer)
            }
    }

    private fun applySupplierSubmitResult(
        result: PartyCallResult<com.sankrav.retail.features.parties.SupplierDto>,
        generation: Long,
        alsoAddAsCustomer: Boolean,
    ) {
        writeParties { copy(writing = false) }
        val sameDraft = generation == supplierDraftGeneration && readState().parties.addingSupplier
        when (result) {
            is PartyCallResult.Success -> recordCreatedSupplier(result.value, sameDraft, alsoAddAsCustomer)
            is PartyCallResult.Failed -> applySupplierSubmitError(result, sameDraft)
            is PartyCallResult.Expired -> onSessionExpired(result.problem)
            PartyCallResult.ScopeDropped -> if (sameDraft) writeParties { copy(submitting = false) }
        }
    }

    private fun recordCreatedSupplier(
        created: com.sankrav.retail.features.parties.SupplierDto,
        sameDraft: Boolean,
        alsoAddAsCustomer: Boolean,
    ) {
        val needsReload = readState().parties.let { !it.suppliersLoaded || it.supplierSearch.isNotEmpty() || it.supplierPage != 1 }
        directories.cancelSuppliers()
        if (alsoAddAsCustomer) {
            directories.cancelCustomers()
        }
        writeParties {
            copy(
                submitting = if (sameDraft) false else submitting,
                addingSupplier = if (sameDraft) false else addingSupplier,
                suppliersLoading = false,
                suppliers = listOf(created) + suppliers.filterNot { it.supplierId == created.supplierId },
                supplierDraft = if (sameDraft) SupplierDraft() else supplierDraft,
                customersLoading = if (alsoAddAsCustomer) false else customersLoading,
                customersLoaded = if (alsoAddAsCustomer) false else customersLoaded,
            )
        }
        if (needsReload) directories.loadSuppliers(preserve = created, page = 1, search = "")
    }

    private fun applySupplierSubmitError(
        result: PartyCallResult.Failed,
        sameDraft: Boolean,
    ) {
        if (!sameDraft) return
        throttle(PartyOperation.SupplierSave, result.problem)
        if (result.uncertain) {
            writeParties {
                copy(submitting = false, addingSupplier = false, pending = PartyKind.Supplier, suppliersLoaded = false)
            }
            directories.loadSuppliers(
                page = 1,
                search = readState().parties.supplierDraft.recoverySearch,
            )
            return
        }
        writeParties {
            val nextDraft =
                if (result.expiredLookup) supplierDraft.copy(lookupExpired = true, step = PartyGstStep.Form) else supplierDraft
            copy(submitting = false, error = result.problem, supplierDraft = nextDraft)
        }
    }

    private fun throttle(
        operation: PartyOperation,
        problem: Problem,
    ) {
        val deadline = problem.retryAt ?: return
        val wait = Duration.between(Instant.now(), deadline).toMillis()
        if (wait <= 0) return
        cooldowns[operation]?.cancel()
        writeParties { copy(throttled = throttled + (operation to deadline)) }
        cooldowns[operation] =
            scope.launch {
                delay(wait + 1)
                writeParties { copy(throttled = throttled - operation) }
            }
    }

    private fun resolve(action: PartyAction.Resolve) {
        val state = readState().parties
        if (!state.canResolve(action.kind)) return
        val hasNext = if (action.kind == PartyKind.Customer) state.customerHasNext else state.supplierHasNext
        if (action.resume && hasNext) return
        val owner = readState().account ?: return
        writeParties { copy(writing = true) }
        createJob =
            scope.launch {
                try {
                    val restored = services().edits.resolve(owner, action.resume)
                    if (sameScope(owner)) applyRestoredEdit(restored)
                } catch (_: StorageFailure) {
                    if (sameScope(owner)) writeParties { copy(writing = false, error = Problem(R.string.storage_unavailable)) }
                }
            }
    }

    private fun applyRestoredEdit(restored: PartiesState) {
        writeParties { resolved(restored) }
        when (restored.pending) {
            PartyKind.Supplier -> directories.loadSuppliers(page = 1, search = restored.supplierSearch)
            PartyKind.Customer -> directories.loadCustomers(page = 1, search = restored.customerSearch)
            null -> Unit
        }
    }

    fun saveEdits(closing: PartyKind? = null) {
        val owner = readState().account ?: return
        val state = readState().parties
        if (state.writing || state.pending != null) return
        val draft = state.edit(owner.sessionId)
        autosave?.cancel()
        autosave =
            scope.launch {
                try {
                    if (draft != null) {
                        services().edits.save(owner, draft)
                    } else if (closing != null) {
                        val restored = services().edits.close(owner, closing)
                        if (sameScope(owner) && restored.resumeKind != null) applyRestoredEdit(restored)
                    }
                } catch (_: StorageFailure) {
                    if (sameScope(owner)) writeParties { copy(error = Problem(R.string.storage_unavailable)) }
                }
            }
    }

    private fun sameScope(active: Account): Boolean {
        val current = readState().account
        return current?.epoch == active.epoch && current.activeShopId == active.activeShopId
    }

    private fun writeParties(transform: PartiesState.() -> PartiesState) {
        val latest = readState()
        val changed = latest.parties.transform()
        writeState(latest.copy(parties = changed))
        val previous = latest.parties.edit(null)
        if (previous != changed.edit(null) && changed.pending == null && !changed.writing) saveEdits(previous?.kind)
    }
}
