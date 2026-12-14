package com.sankrav.retail

import com.sankrav.retail.core.ui.Problem
import com.sankrav.retail.features.parties.CustomerDto
import com.sankrav.retail.features.parties.DirectoryQuery
import com.sankrav.retail.features.parties.MAX_DIRECTORY_SEARCH_LENGTH
import com.sankrav.retail.features.parties.PartiesState
import com.sankrav.retail.features.parties.PartyCallResult
import com.sankrav.retail.features.parties.SupplierDto
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Job
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch

internal class PartyDirectories(
    private val scope: CoroutineScope,
    private val readState: () -> RetailState,
    private val writeParties: (PartiesState.() -> PartiesState) -> Unit,
    private val services: () -> RetailServices,
    private val onSessionExpired: (Problem) -> Unit,
) {
    private var customersJob: Job? = null
    private var suppliersJob: Job? = null
    private var customersListRevision = 0L
    private var suppliersListRevision = 0L

    private fun validPage(
        page: Int,
        search: String?,
    ) = page > 0 && (search?.length ?: 0) <= MAX_DIRECTORY_SEARCH_LENGTH

    fun cancelCustomers() {
        customersJob?.cancel()
        customersListRevision++
    }

    fun loadCustomers(
        preserve: CustomerDto? = null,
        search: String? = null,
        page: Int = readState().parties.customerPage,
    ) {
        if (!validPage(page, search)) return
        val query = DirectoryQuery(search ?: readState().parties.customerSearch, page)
        val active = readState().account ?: return
        customersJob?.cancel()
        val revision = ++customersListRevision
        writeParties {
            copy(
                customersLoaded = false,
                customersLoading = true,
                customerSearch = query.search,
                customerPage = page,
                customers = if (preserve != null) customers else emptyList(),
                customerHasNext = false,
                error = null,
            )
        }
        customersJob =
            scope.launch {
                if (search != null) delay(300)
                val result = services().parties.loadCustomers(active, query)
                if (readState().account?.epoch != active.epoch || revision != customersListRevision) return@launch
                when (result) {
                    is PartyCallResult.Success -> {
                        val merged =
                            if (preserve != null && result.value.items.none { it.customerId == preserve.customerId }) {
                                listOf(preserve) + result.value.items
                            } else {
                                result.value.items
                            }
                        writeParties {
                            copy(
                                customers = merged,
                                customersLoading = false,
                                customersLoaded = true,
                                customerHasNext = page.toLong() * result.value.pageSize < result.value.totalCount,
                            )
                        }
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

    fun cancelSuppliers() {
        suppliersJob?.cancel()
        suppliersListRevision++
    }

    fun loadSuppliers(
        preserve: SupplierDto? = null,
        search: String? = null,
        page: Int = readState().parties.supplierPage,
    ) {
        if (!validPage(page, search)) return
        val query = DirectoryQuery(search ?: readState().parties.supplierSearch, page)
        val active = readState().account ?: return
        suppliersJob?.cancel()
        val revision = ++suppliersListRevision
        writeParties {
            copy(
                suppliersLoaded = false,
                suppliersLoading = true,
                supplierSearch = query.search,
                supplierPage = page,
                suppliers = if (preserve != null) suppliers else emptyList(),
                supplierHasNext = false,
                error = null,
            )
        }
        suppliersJob =
            scope.launch {
                if (search != null) delay(300)
                val result = services().parties.loadSuppliers(active, query)
                if (readState().account?.epoch != active.epoch || revision != suppliersListRevision) return@launch
                when (result) {
                    is PartyCallResult.Success -> {
                        val merged =
                            if (preserve != null && result.value.items.none { it.supplierId == preserve.supplierId }) {
                                listOf(preserve) + result.value.items
                            } else {
                                result.value.items
                            }
                        writeParties {
                            copy(
                                suppliers = merged,
                                suppliersLoading = false,
                                suppliersLoaded = true,
                                supplierHasNext = page.toLong() * result.value.pageSize < result.value.totalCount,
                            )
                        }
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
}
