package com.sankrav.retail

import com.sankrav.retail.core.session.Account
import com.sankrav.retail.core.ui.Problem
import com.sankrav.retail.features.parties.CustomerDraft
import com.sankrav.retail.features.parties.PartyAction
import com.sankrav.retail.features.parties.PartyCallResult
import com.sankrav.retail.features.parties.PartyGstStep
import com.sankrav.retail.features.parties.SupplierDraft
import com.sankrav.retail.features.parties.applyCustomerLookup
import com.sankrav.retail.features.parties.applySupplierLookup
import com.sankrav.retail.features.subscription.SubscriptionAction
import com.sankrav.retail.features.subscription.SubscriptionLoadResult
import com.sankrav.retail.features.subscription.applySubscriptionLoad
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.CoroutineStart
import kotlinx.coroutines.Job
import kotlinx.coroutines.launch

internal class WorkspaceController(
    private val scope: CoroutineScope,
    private val readState: () -> RetailState,
    private val writeState: (RetailState) -> Unit,
    private val services: () -> RetailServices,
    private val onSessionExpired: (Problem) -> Unit,
) {
    private var subscriptionJob: Job? = null
    private var customersJob: Job? = null
    private var suppliersJob: Job? = null
    private var partyLookupJob: Job? = null
    private val partyWriteJobs = mutableSetOf<Job>()
    private var customerDraftGeneration = 0L
    private var supplierDraftGeneration = 0L
    private var customersListRevision = 0L
    private var suppliersListRevision = 0L

    fun cancelAll() {
        subscriptionJob?.cancel()
        customersJob?.cancel()
        suppliersJob?.cancel()
        partyLookupJob?.cancel()
        partyWriteJobs.toList().forEach(Job::cancel)
        partyWriteJobs.clear()
        customerDraftGeneration++
        supplierDraftGeneration++
        customersListRevision++
        suppliersListRevision++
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
        writeState(current.copy(subscription = current.subscription.copy(loading = true, error = null)))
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
        if (current.stage != Stage.Dashboard) return
        when (action) {
            PartyAction.RefreshCustomers -> loadCustomers()
            PartyAction.RefreshSuppliers -> loadSuppliers()
            is PartyAction.SearchCustomers -> writeParties { copy(customerSearch = action.query) }
            is PartyAction.SearchSuppliers -> writeParties { copy(supplierSearch = action.query) }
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
        writeParties { copy(addingCustomer = false, submitting = false, error = null) }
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
        writeParties { copy(addingSupplier = false, submitting = false, error = null) }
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

    private fun loadCustomers(preserve: com.sankrav.retail.features.parties.CustomerDto? = null) {
        val active = readState().account ?: return
        customersJob?.cancel()
        val revision = ++customersListRevision
        writeParties { copy(customersLoading = true, error = null) }
        customersJob =
            scope.launch {
                val result = services().parties.loadCustomers(active)
                if (!sameScope(active) || revision != customersListRevision) return@launch
                when (result) {
                    is PartyCallResult.Success -> {
                        val merged =
                            if (preserve != null && result.value.none { it.customerId == preserve.customerId }) {
                                listOf(preserve) + result.value
                            } else {
                                result.value
                            }
                        writeParties { copy(customers = merged, customersLoading = false, customersLoaded = true) }
                    }

                    is PartyCallResult.Failed -> {
                        writeParties { copy(customersLoading = false, error = result.problem) }
                    }

                    is PartyCallResult.Expired -> {
                        onSessionExpired(result.problem)
                    }

                    PartyCallResult.ScopeDropped -> {
                        writeParties { copy(customersLoading = false) }
                    }
                }
            }
    }

    private fun loadSuppliers(preserve: com.sankrav.retail.features.parties.SupplierDto? = null) {
        val active = readState().account ?: return
        suppliersJob?.cancel()
        val revision = ++suppliersListRevision
        writeParties { copy(suppliersLoading = true, error = null) }
        suppliersJob =
            scope.launch {
                val result = services().parties.loadSuppliers(active)
                if (!sameScope(active) || revision != suppliersListRevision) return@launch
                when (result) {
                    is PartyCallResult.Success -> {
                        val merged =
                            if (preserve != null && result.value.none { it.supplierId == preserve.supplierId }) {
                                listOf(preserve) + result.value
                            } else {
                                result.value
                            }
                        writeParties { copy(suppliers = merged, suppliersLoading = false, suppliersLoaded = true) }
                    }

                    is PartyCallResult.Failed -> {
                        writeParties { copy(suppliersLoading = false, error = result.problem) }
                    }

                    is PartyCallResult.Expired -> {
                        onSessionExpired(result.problem)
                    }

                    PartyCallResult.ScopeDropped -> {
                        writeParties { copy(suppliersLoading = false) }
                    }
                }
            }
    }

    private fun lookupCustomerGst() {
        val active = readState().account ?: return
        val draft = readState().parties.customerDraft
        if (readState().parties.submitting) return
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
        if (parties.submitting) return
        val generation = customerDraftGeneration
        val role = active.activeShop?.role
        val isOwner = role.equals("Owner", ignoreCase = true)
        val canManageCredit = isOwner || role.equals("Manager", ignoreCase = true)
        writeParties { copy(submitting = true, error = null) }
        trackPartyWrite {
            val result = services().parties.addCustomer(active, parties.customerDraft, isOwner, canManageCredit)
            if (!sameScope(active)) return@trackPartyWrite
            applyCustomerSubmitResult(result, generation, parties.customerDraft.alsoAddAsSupplier)
        }
    }

    private fun applyCustomerSubmitResult(
        result: PartyCallResult<com.sankrav.retail.features.parties.CustomerDto>,
        generation: Long,
        alsoAddAsSupplier: Boolean,
    ) {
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
        val needsReload = !readState().parties.customersLoaded
        customersJob?.cancel()
        customersListRevision++
        if (alsoAddAsSupplier) {
            suppliersJob?.cancel()
            suppliersListRevision++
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
        if (needsReload) loadCustomers(preserve = created)
    }

    private fun applyCustomerSubmitError(
        result: PartyCallResult.Failed,
        sameDraft: Boolean,
    ) {
        if (!sameDraft) return
        writeParties {
            val nextDraft =
                if (result.expiredLookup) customerDraft.copy(lookupExpired = true, step = PartyGstStep.Form) else customerDraft
            copy(submitting = false, error = result.problem, customerDraft = nextDraft)
        }
    }

    private fun lookupSupplierGst() {
        val active = readState().account ?: return
        val draft = readState().parties.supplierDraft
        if (readState().parties.submitting) return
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
        if (parties.submitting) return
        val generation = supplierDraftGeneration
        writeParties { copy(submitting = true, error = null) }
        trackPartyWrite {
            val result = services().parties.addSupplier(active, parties.supplierDraft)
            if (!sameScope(active)) return@trackPartyWrite
            applySupplierSubmitResult(result, generation, parties.supplierDraft.alsoAddAsCustomer)
        }
    }

    private fun applySupplierSubmitResult(
        result: PartyCallResult<com.sankrav.retail.features.parties.SupplierDto>,
        generation: Long,
        alsoAddAsCustomer: Boolean,
    ) {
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
        val needsReload = !readState().parties.suppliersLoaded
        suppliersJob?.cancel()
        suppliersListRevision++
        if (alsoAddAsCustomer) {
            customersJob?.cancel()
            customersListRevision++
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
        if (needsReload) loadSuppliers(preserve = created)
    }

    private fun applySupplierSubmitError(
        result: PartyCallResult.Failed,
        sameDraft: Boolean,
    ) {
        if (!sameDraft) return
        writeParties {
            val nextDraft =
                if (result.expiredLookup) supplierDraft.copy(lookupExpired = true, step = PartyGstStep.Form) else supplierDraft
            copy(submitting = false, error = result.problem, supplierDraft = nextDraft)
        }
    }

    private fun trackPartyWrite(block: suspend () -> Unit) {
        lateinit var job: Job
        job =
            scope.launch(start = CoroutineStart.LAZY) {
                try {
                    block()
                } finally {
                    partyWriteJobs.remove(job)
                }
            }
        partyWriteJobs.add(job)
        job.start()
    }

    private fun sameScope(active: Account): Boolean {
        val current = readState().account
        return current?.epoch == active.epoch && current.activeShopId == active.activeShopId
    }

    private fun writeParties(
        transform: com.sankrav.retail.features.parties.PartiesState.() -> com.sankrav.retail.features.parties.PartiesState,
    ) {
        val latest = readState()
        writeState(latest.copy(parties = latest.parties.transform()))
    }
}
