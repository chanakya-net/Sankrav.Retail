package com.sankrav.retail.features.products

import com.sankrav.retail.core.api.ApiFailure
import com.sankrav.retail.core.api.MerchantApi
import com.sankrav.retail.core.api.ProtocolFailure
import com.sankrav.retail.core.session.Account
import com.sankrav.retail.core.session.Sessions
import com.sankrav.retail.core.storage.SecretStore
import com.sankrav.retail.core.storage.StorageFailure
import com.sankrav.retail.core.storage.load
import com.sankrav.retail.core.storage.save
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.buildJsonObject

@Serializable
private class ProductPage(
    val items: List<Product>,
    val totalCount: Int,
    val pageNumber: Int,
    val pageSize: Int,
)

@Serializable
private class ShopMode(
    val shopId: String,
    val salesGstMode: SalesMode,
)

@Serializable
private class GeneratedCode(
    val barcode: String,
)

internal val Account.canManageProducts get() = activeShop?.role in setOf("Owner", "Manager")

internal class ProductClient(
    private val api: MerchantApi,
    private val sessions: Sessions,
    private val store: SecretStore,
) {
    private val lock = Mutex()

    private fun key(account: Account): String {
        if (!account.canManageProducts) throw StorageFailure()
        return "product-v1-${account.userId}-${account.activeShopId}"
    }

    suspend fun restore(account: Account): ProductsState {
        if (!account.canManageProducts) return ProductsState()
        val edit = lock.withLock { store.load<ProductEdit>(key(account)) }
        return ProductsState(
            edit = edit,
            search =
                edit
                    ?.takeIf { it.transaction != null }
                    ?.draft
                    ?.barcode
                    ?.trim()
                    .orEmpty(),
        )
    }

    suspend fun write(
        account: Account,
        edit: ProductEdit?,
        expected: String? = null,
    ) {
        lock.withLock {
            val name = key(account)
            if (store.load<ProductEdit>(name)?.transaction != expected) throw StorageFailure()
            if (edit == null) store.write(name, "") else store.save(name, edit)
        }
    }

    suspend fun browse(
        account: Account,
        state: ProductsState,
    ): ProductsState {
        val query =
            mapOf(
                "search" to state.search.trim(),
                "status" to state.filter.name.lowercase(),
                "pageNumber" to state.page.toString(),
                "pageSize" to SIZE.toString(),
            )
        val page = sessions.read(account) { api.get<ProductPage>("items", it, query) }
        val ids = page.items.map { it.id }
        if (page.pageSize != SIZE || page.pageNumber != state.page || page.totalCount < ids.size ||
            ids.size > SIZE || ids.any { it.isBlank() } || ids.toSet().size != ids.size
        ) {
            throw ProtocolFailure()
        }
        return state.copy(rows = page.items, total = page.totalCount, hasNext = state.page.toLong() * SIZE < page.totalCount)
    }

    suspend fun mode(account: Account): SalesMode {
        val shop = sessions.read(account) { api.get<ShopMode>("shops/${account.activeShopId}", it) }
        if (!shop.shopId.equals(account.activeShopId, true)) throw ProtocolFailure()
        return shop.salesGstMode
    }

    suspend fun generate(account: Account): String {
        val code = sessions.send(account) { api.post<GeneratedCode>("items/barcodes/generate", buildJsonObject {}, it) }
        if (code.barcode.isBlank() || code.barcode.length > 128) throw ProtocolFailure()
        return code.barcode
    }

    suspend fun create(
        account: Account,
        edit: ProductEdit,
        mode: SalesMode,
    ): Product {
        val transaction = requireNotNull(edit.transaction)
        val body = edit.draft.payload(mode)
        val product =
            sessions.send(account) { token ->
                write(account, edit)
                try {
                    api.post<Product>("items", body, token)
                } catch (error: ApiFailure) {
                    if (error.status in setOf(400, 401, 403, 409, 422, 429)) {
                        try {
                            write(account, edit.copy(transaction = null), transaction)
                        } catch (failure: StorageFailure) {
                            if (error.status != 401) throw failure
                        }
                    }
                    throw error
                }
            }
        if (product.id.isBlank() || product.barcode != edit.draft.barcode.trim()) throw ProtocolFailure()
        write(account, null, transaction)
        return product
    }

    private companion object {
        const val SIZE = 20
    }
}
