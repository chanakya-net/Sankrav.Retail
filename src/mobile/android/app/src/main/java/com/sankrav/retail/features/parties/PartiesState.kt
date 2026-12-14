package com.sankrav.retail.features.parties

import com.sankrav.retail.core.ui.Problem

internal data class PartiesState(
    val customerPage: Int = 1,
    val customerHasNext: Boolean = false,
    val customers: List<CustomerDto> = emptyList(),
    val customersLoading: Boolean = false,
    val customersLoaded: Boolean = false,
    val customerSearch: String = "",
    val addingCustomer: Boolean = false,
    val customerDraft: CustomerDraft = CustomerDraft(),
    val supplierPage: Int = 1,
    val supplierHasNext: Boolean = false,
    val suppliers: List<SupplierDto> = emptyList(),
    val suppliersLoading: Boolean = false,
    val suppliersLoaded: Boolean = false,
    val supplierSearch: String = "",
    val addingSupplier: Boolean = false,
    val supplierDraft: SupplierDraft = SupplierDraft(),
    val submitting: Boolean = false,
    val writing: Boolean = false,
    val pending: PartyKind? = null,
    val resumeKind: PartyKind? = null,
    val throttled: Map<PartyOperation, java.time.Instant> = emptyMap(),
    val error: Problem? = null,
)

internal enum class PartyKind { Customer, Supplier }

internal enum class PartyOperation { CustomerLookup, SupplierLookup, CustomerSave, SupplierSave }

internal sealed interface PartyAction {
    data class Resolve(
        val kind: PartyKind,
        val resume: Boolean,
    ) : PartyAction

    data class CustomerPage(
        val number: Int,
    ) : PartyAction

    data class SupplierPage(
        val number: Int,
    ) : PartyAction

    data object RefreshCustomers : PartyAction

    data object RefreshSuppliers : PartyAction

    data class SearchCustomers(
        val query: String,
    ) : PartyAction

    data class SearchSuppliers(
        val query: String,
    ) : PartyAction

    data object OpenAddCustomer : PartyAction

    data object CloseAddCustomer : PartyAction

    data class EditCustomer(
        val draft: CustomerDraft,
    ) : PartyAction

    data object LookupCustomerGst : PartyAction

    data object SubmitCustomer : PartyAction

    data object OpenAddSupplier : PartyAction

    data object CloseAddSupplier : PartyAction

    data class EditSupplier(
        val draft: SupplierDraft,
    ) : PartyAction

    data object LookupSupplierGst : PartyAction

    data object SubmitSupplier : PartyAction
}

internal fun PartyAction.isDirectoryAction(): Boolean =
    this is PartyAction.Resolve || this is PartyAction.CustomerPage || this is PartyAction.SupplierPage ||
        this == PartyAction.RefreshCustomers || this == PartyAction.RefreshSuppliers

internal fun PartiesState.edit(session: String?): PartyEdit? =
    when {
        addingCustomer -> PartyEdit(session, customer = customerDraft)
        addingSupplier -> PartyEdit(session, supplier = supplierDraft)
        else -> null
    }

internal fun PartiesState.canResolve(kind: PartyKind): Boolean =
    pending == kind && !writing && error == null &&
        when (kind) {
            PartyKind.Customer -> customersLoaded && !customersLoading && customerSearch == customerDraft.phoneNumber.trim()
            PartyKind.Supplier -> suppliersLoaded && !suppliersLoading && supplierSearch == supplierDraft.name.trim()
        }

internal fun PartiesState.resolved(resume: Boolean): PartiesState =
    copy(
        addingCustomer = pending == PartyKind.Customer && resume,
        addingSupplier = pending == PartyKind.Supplier && resume,
        customerDraft = if (resume) customerDraft else CustomerDraft(),
        supplierDraft = if (resume) supplierDraft else SupplierDraft(),
        writing = false,
        pending = null,
        error = null,
    )

internal val PartiesState.showEmptySuppliers: Boolean
    get() = suppliers.isEmpty() && !suppliersLoading && error == null

internal fun retryTime(until: java.time.Instant): String =
    java.time.format.DateTimeFormatter
        .ofLocalizedTime(java.time.format.FormatStyle.MEDIUM)
        .withZone(java.time.ZoneId.systemDefault())
        .format(until)
