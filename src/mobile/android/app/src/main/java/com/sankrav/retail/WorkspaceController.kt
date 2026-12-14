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
    private var partyWriteJob: Job? = null
    private var customerDraftGeneration = 0L
    private var supplierDraftGeneration = 0L

    fun cancelAll() {
        subscriptionJob?.cancel()
        customersJob?.cancel()
        suppliersJob?.cancel()
        partyLookupJob?.cancel()
        partyWriteJob?.cancel()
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
            is PartyAction.EditCustomer -> writeParties { copy(customerDraft = action.draft, error = null) }
            PartyAction.LookupCustomerGst -> lookupCustomerGst()
            PartyAction.SubmitCustomer -> submitCustomer()
            PartyAction.OpenAddSupplier -> openAddSupplier()
            PartyAction.CloseAddSupplier -> closeAddSupplier()
            is PartyAction.EditSupplier -> writeParties { copy(supplierDraft = action.draft, error = null) }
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
                submitting = partyWriteJob?.isActive == true,
                error = null,
            )
        }
    }

    private fun closeAddCustomer() {
        partyLookupJob?.cancel()
        customerDraftGeneration++
        writeParties { copy(addingCustomer = false, submitting = partyWriteJob?.isActive == true, error = null) }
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
                submitting = partyWriteJob?.isActive == true,
                error = null,
            )
        }
    }

    private fun closeAddSupplier() {
        partyLookupJob?.cancel()
        supplierDraftGeneration++
        writeParties { copy(addingSupplier = false, submitting = partyWriteJob?.isActive == true, error = null) }
    }

    private fun loadCustomers() {
        val active = readState().account ?: return
        customersJob?.cancel()
        writeParties { copy(customersLoading = true, error = null) }
        customersJob =
            scope.launch {
                when (val result = services().parties.loadCustomers(active)) {
                    is PartyCallResult.Success -> {
                        if (sameScope(active)) {
                            writeParties { copy(customers = result.value, customersLoading = false, customersLoaded = true) }
                        }
                    }

                    is PartyCallResult.Failed -> {
                        if (sameScope(active)) writeParties { copy(customersLoading = false, error = result.problem) }
                    }

                    is PartyCallResult.Expired -> {
                        if (sameScope(active)) onSessionExpired(result.problem)
                    }

                    PartyCallResult.ScopeDropped -> {
                        if (sameScope(active)) writeParties { copy(customersLoading = false) }
                    }
                }
            }
    }

    private fun loadSuppliers() {
        val active = readState().account ?: return
        suppliersJob?.cancel()
        writeParties { copy(suppliersLoading = true, error = null) }
        suppliersJob =
            scope.launch {
                when (val result = services().parties.loadSuppliers(active)) {
                    is PartyCallResult.Success -> {
                        if (sameScope(active)) {
                            writeParties { copy(suppliers = result.value, suppliersLoading = false, suppliersLoaded = true) }
                        }
                    }

                    is PartyCallResult.Failed -> {
                        if (sameScope(active)) writeParties { copy(suppliersLoading = false, error = result.problem) }
                    }

                    is PartyCallResult.Expired -> {
                        if (sameScope(active)) onSessionExpired(result.problem)
                    }

                    PartyCallResult.ScopeDropped -> {
                        if (sameScope(active)) writeParties { copy(suppliersLoading = false) }
                    }
                }
            }
    }

    private fun lookupCustomerGst() {
        val active = readState().account ?: return
        val draft = readState().parties.customerDraft
        if (readState().parties.submitting) return
        val generation = customerDraftGeneration
        partyLookupJob?.cancel()
        writeParties { copy(submitting = true, error = null) }
        partyLookupJob =
            scope.launch {
                val result = services().parties.lookupGst(active, draft.lookupGstin, "customer")
                if (!sameScope(active) || generation != customerDraftGeneration || !readState().parties.addingCustomer) {
                    return@launch
                }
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
        val role = active.activeShop?.role
        val isOwner = role.equals("Owner", ignoreCase = true)
        val canManageCredit = isOwner || role.equals("Manager", ignoreCase = true)
        partyWriteJob?.cancel()
        writeParties { copy(submitting = true, error = null) }
        partyWriteJob =
            scope.launch {
                when (val result = services().parties.addCustomer(active, parties.customerDraft, isOwner, canManageCredit)) {
                    is PartyCallResult.Success -> {
                        if (sameScope(active)) {
                            writeParties {
                                copy(
                                    submitting = false,
                                    addingCustomer = false,
                                    customers = listOf(result.value) + customers.filterNot { it.customerId == result.value.customerId },
                                    customerDraft = CustomerDraft(),
                                    suppliersLoaded = if (parties.customerDraft.alsoAddAsSupplier) false else suppliersLoaded,
                                )
                            }
                        }
                    }

                    is PartyCallResult.Failed -> {
                        if (sameScope(active)) {
                            writeParties {
                                copy(
                                    submitting = false,
                                    error = result.problem,
                                    customerDraft =
                                        if (result.expiredLookup) {
                                            customerDraft.copy(lookupExpired = true, step = PartyGstStep.Form)
                                        } else {
                                            customerDraft
                                        },
                                )
                            }
                        }
                    }

                    is PartyCallResult.Expired -> {
                        if (sameScope(active)) onSessionExpired(result.problem)
                    }

                    PartyCallResult.ScopeDropped -> {
                        if (sameScope(active)) writeParties { copy(submitting = false) }
                    }
                }
            }
    }

    private fun lookupSupplierGst() {
        val active = readState().account ?: return
        val draft = readState().parties.supplierDraft
        if (readState().parties.submitting) return
        val generation = supplierDraftGeneration
        partyLookupJob?.cancel()
        writeParties { copy(submitting = true, error = null) }
        partyLookupJob =
            scope.launch {
                val result = services().parties.lookupGst(active, draft.lookupGstin, "supplier")
                if (!sameScope(active) || generation != supplierDraftGeneration || !readState().parties.addingSupplier) {
                    return@launch
                }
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
        partyWriteJob?.cancel()
        writeParties { copy(submitting = true, error = null) }
        partyWriteJob =
            scope.launch {
                when (val result = services().parties.addSupplier(active, parties.supplierDraft)) {
                    is PartyCallResult.Success -> {
                        if (sameScope(active)) {
                            writeParties {
                                copy(
                                    submitting = false,
                                    addingSupplier = false,
                                    suppliers = listOf(result.value) + suppliers.filterNot { it.supplierId == result.value.supplierId },
                                    supplierDraft = SupplierDraft(),
                                    customersLoaded = if (parties.supplierDraft.alsoAddAsCustomer) false else customersLoaded,
                                )
                            }
                        }
                    }

                    is PartyCallResult.Failed -> {
                        if (sameScope(active)) {
                            writeParties {
                                copy(
                                    submitting = false,
                                    error = result.problem,
                                    supplierDraft =
                                        if (result.expiredLookup) {
                                            supplierDraft.copy(lookupExpired = true, step = PartyGstStep.Form)
                                        } else {
                                            supplierDraft
                                        },
                                )
                            }
                        }
                    }

                    is PartyCallResult.Expired -> {
                        if (sameScope(active)) onSessionExpired(result.problem)
                    }

                    PartyCallResult.ScopeDropped -> {
                        if (sameScope(active)) writeParties { copy(submitting = false) }
                    }
                }
            }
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
