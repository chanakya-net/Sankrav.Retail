package com.sankrav.retail.features.parties

import com.sankrav.retail.core.session.Account
import com.sankrav.retail.core.storage.SecretStore
import com.sankrav.retail.core.storage.StorageFailure
import com.sankrav.retail.core.storage.load
import com.sankrav.retail.core.storage.save
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import kotlinx.serialization.Serializable

@Serializable
internal data class PartyEdit(
    val session: String?,
    val customer: CustomerDraft? = null,
    val supplier: SupplierDraft? = null,
    val pending: Boolean = false,
) {
    fun restore(account: Account): PartiesState {
        val changed = account.sessionId != session
        val customerDraft = customer ?: CustomerDraft()
        val supplierDraft = supplier ?: SupplierDraft()
        val kind = if (customer != null) PartyKind.Customer else PartyKind.Supplier
        return PartiesState(
            pending = kind.takeIf { pending },
            resumeKind = kind,
            addingCustomer = customer != null && !pending,
            addingSupplier = supplier != null && !pending,
            customerDraft = customerDraft.copy(lookupExpired = customerDraft.lookupExpired || (changed && customerDraft.lookupId != null)),
            supplierDraft = supplierDraft.copy(lookupExpired = supplierDraft.lookupExpired || (changed && supplierDraft.lookupId != null)),
            customerSearch = if (pending) customer?.phoneNumber?.trim().orEmpty() else "",
            supplierSearch = if (pending) supplier?.name?.trim().orEmpty() else "",
        )
    }
}

internal class PartyDraftStore(
    private val secrets: SecretStore,
) {
    private val writes = Mutex()

    private fun key(account: Account): String = "party-v1-${account.userId}-${account.activeShopId}"

    suspend fun restore(account: Account): PartiesState {
        val value = secrets.load<PartyEdit>(key(account)) ?: return PartiesState()
        if (value.supplier != null && account.activeShop?.role != "Owner") return PartiesState()
        if (value.customer != null && account.activeShop?.role !in setOf("Owner", "Manager")) return PartiesState()
        return value.restore(account)
    }

    suspend fun save(
        account: Account,
        draft: PartyEdit?,
    ) {
        writes.withLock {
            val name = key(account)
            if (secrets.load<PartyEdit>(name)?.pending == true) throw StorageFailure()
            if (draft == null) secrets.write(name, "") else secrets.save(name, draft)
        }
    }

    suspend fun resolve(
        account: Account,
        resume: Boolean,
    ) {
        writes.withLock {
            val name = key(account)
            val saved = secrets.load<PartyEdit>(name) ?: throw StorageFailure()
            if (!saved.pending) throw StorageFailure()
            if (resume) secrets.save(name, saved.copy(pending = false)) else secrets.write(name, "")
        }
    }
}
