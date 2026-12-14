package com.sankrav.retail.features.parties

import com.sankrav.retail.R
import com.sankrav.retail.core.session.Account
import com.sankrav.retail.core.storage.SecretStore
import com.sankrav.retail.core.storage.StorageFailure
import com.sankrav.retail.core.storage.load
import com.sankrav.retail.core.storage.save
import com.sankrav.retail.core.ui.Problem
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import kotlinx.serialization.Serializable

@Serializable
internal data class PartyEdit(
    val session: String?,
    val customer: CustomerDraft? = null,
    val supplier: SupplierDraft? = null,
    val pending: Boolean = false,
    val heldSupplier: HeldSupplier? = null,
) {
    @Serializable
    data class HeldSupplier(
        val session: String?,
        val draft: SupplierDraft,
        val pending: Boolean,
    ) {
        fun edit() = PartyEdit(session, supplier = draft, pending = pending)
    }

    val kind: PartyKind get() = if (customer != null) PartyKind.Customer else PartyKind.Supplier

    fun canEdit(account: Account): Boolean {
        if ((customer == null) == (supplier == null)) return false
        return account.activeShop?.role == "Owner" || (customer != null && account.activeShop?.role == "Manager")
    }

    // A manager may edit a customer without overwriting an earlier owner-only supplier save.
    fun replacing(
        prior: PartyEdit?,
        account: Account,
    ): PartyEdit {
        if (!canEdit(account)) throw StorageFailure()
        if (prior == null) return this
        if (prior.supplier != null && account.activeShop?.role == "Manager") {
            return copy(heldSupplier = HeldSupplier(prior.session, prior.supplier, prior.pending))
        }
        if (prior.pending || (supplier != null && prior.heldSupplier != null)) throw StorageFailure()
        return copy(heldSupplier = prior.heldSupplier)
    }

    fun restore(account: Account): PartiesState {
        if (!canEdit(account)) return PartiesState()
        val changed = account.sessionId != session
        val customerDraft = customer ?: CustomerDraft()
        val supplierDraft = supplier ?: SupplierDraft()
        return PartiesState(
            pending = kind.takeIf { pending },
            resumeKind = kind,
            addingCustomer = customer != null && !pending,
            addingSupplier = supplier != null && !pending,
            customerDraft = customerDraft.copy(lookupExpired = customerDraft.lookupExpired || (changed && customerDraft.lookupId != null)),
            supplierDraft = supplierDraft.copy(lookupExpired = supplierDraft.lookupExpired || (changed && supplierDraft.lookupId != null)),
            customerSearch = if (pending) customer?.phoneNumber?.trim().orEmpty() else "",
            supplierSearch = if (pending) supplier?.recoverySearch.orEmpty() else "",
        )
    }
}

internal class PartyDraftStore(
    private val secrets: SecretStore,
) {
    private val writes = Mutex()

    private fun key(account: Account): String = "party-v1-${account.userId}-${account.activeShopId}"

    suspend fun restore(account: Account): PartiesState {
        val value =
            try {
                secrets.load<PartyEdit>(key(account)) ?: return PartiesState()
            } catch (_: StorageFailure) {
                // Keep unreadable evidence in place. Saves must still verify the stored pending flag.
                return PartiesState(error = Problem(R.string.storage_unavailable))
            }
        return value.restore(account)
    }

    suspend fun save(
        account: Account,
        draft: PartyEdit,
    ): PartyEdit =
        writes.withLock {
            val name = key(account)
            val stored = draft.replacing(secrets.load<PartyEdit>(name), account)
            secrets.save(name, stored)
            stored
        }

    suspend fun close(
        account: Account,
        kind: PartyKind,
    ): PartiesState =
        writes.withLock {
            val saved = secrets.load<PartyEdit>(key(account)) ?: return PartiesState()
            // A completed customer request may already have revealed an earlier supplier.
            if (saved.kind != kind || saved.pending || !saved.canEdit(account)) return saved.restore(account)
            finish(account, saved)
        }

    suspend fun resolve(
        account: Account,
        resume: Boolean,
        submitted: PartyEdit? = null,
    ): PartiesState =
        writes.withLock {
            val name = key(account)
            val saved = secrets.load<PartyEdit>(name) ?: throw StorageFailure()
            // A late response from an earlier session must not settle a newer request.
            if (submitted != null && saved != submitted) throw StorageFailure()
            if (!saved.pending || !saved.canEdit(account)) throw StorageFailure()
            if (!resume) return finish(account, saved)
            val next = saved.copy(pending = false)
            secrets.save(name, next)
            next.restore(account)
        }

    private suspend fun finish(
        account: Account,
        saved: PartyEdit,
    ): PartiesState {
        val next = saved.heldSupplier?.edit()
        if (next == null) secrets.write(key(account), "") else secrets.save(key(account), next)
        return next?.restore(account) ?: PartiesState()
    }
}
