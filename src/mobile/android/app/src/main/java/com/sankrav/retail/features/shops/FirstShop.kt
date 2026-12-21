package com.sankrav.retail.features.shops

import com.sankrav.retail.core.api.ApiFailure
import com.sankrav.retail.core.api.MerchantApi
import com.sankrav.retail.core.api.ProtocolFailure
import com.sankrav.retail.core.session.Account
import com.sankrav.retail.core.session.ChangedScope
import com.sankrav.retail.core.session.Sessions
import com.sankrav.retail.core.session.Shop
import com.sankrav.retail.core.session.validate
import com.sankrav.retail.core.storage.SecretStore
import com.sankrav.retail.core.storage.load
import com.sankrav.retail.core.storage.save
import kotlinx.serialization.Serializable
import java.io.IOException

@Serializable
private class SavedShop(
    val sessionId: String?,
    val step: ShopStep,
    val draft: ShopDraft,
)

private enum class Creation {
    Uncertain,
    SelectExisting,
    LookupExpired,
    Busy,
}

internal class FirstShop(
    private val api: MerchantApi,
    private val sessions: Sessions,
    private val store: SecretStore,
) {
    suspend fun open(account: Account): Destination {
        if (account.activeShop != null) return selected(account)
        if (account.shops.isNotEmpty()) return picker(account.shops)
        if (pending(account) != null) return reconcile(account)
        val saved = store.load<SavedShop>(draftKey(account)) ?: return Destination.Setup(ShopState())
        return Destination.Setup(resume(saved, account))
    }

    suspend fun saveDraft(
        account: Account,
        state: ShopState,
    ) {
        if (account.activeShopId != null || account.shops.isNotEmpty()) return
        if (state.step in setOf(ShopStep.Support, ShopStep.Reconcile, ShopStep.Picker)) return
        store.save(draftKey(account), SavedShop(account.sessionId, state.step, state.draft))
    }

    suspend fun create(
        account: Account,
        state: ShopState,
    ): Destination {
        if (state.step != ShopStep.Review || account.activeShopId != null || account.shops.isNotEmpty()) {
            throw ProtocolFailure()
        }
        if (pending(account) != null) return reconcile(account)
        val body = state.draft.request()
        saveDraft(account, state)
        val scope =
            try {
                sessions.send(account) { token ->
                    // Persist before the POST. A new process may only inspect memberships, never replay this command.
                    store.save(intentKey(account), Creation.Uncertain)
                    api.post<ChangedScope>("shops", body, token)
                }
            } catch (failure: ApiFailure) {
                handleCreateFailure(account, failure)
                null
            } catch (_: IOException) {
                null
            } catch (_: ProtocolFailure) {
                null
            }
        return if (scope == null) reconcile(account) else selected(sessions.replace(account, scope))
    }

    suspend fun reconcile(account: Account): Destination {
        val choices =
            try {
                sessions.read(account) { api.get<List<Shop>>("shops/me", it) }.validate(null)
            } catch (_: IOException) {
                return Destination.Setup(ShopState(ShopStep.Reconcile))
            }
        return when (choices.size) {
            0 -> noMemberships(account)
            1 -> select(account, choices.single().shopId)
            else -> picker(choices)
        }
    }

    suspend fun select(
        account: Account,
        id: String,
    ): Destination = selected(sessions.select(account, id))

    private fun resume(
        saved: SavedShop,
        account: Account,
    ): ShopState {
        val sameSession = saved.sessionId != null && saved.sessionId == account.sessionId
        if (!sameSession && saved.draft.lookupId != null) {
            return ShopState(ShopStep.Lookup, saved.draft, expired = true)
        }
        return ShopState(saved.step, saved.draft)
    }

    private suspend fun selected(account: Account): Destination {
        if (store.read(draftKey(account))?.isNotEmpty() == true) store.write(draftKey(account), "")
        if (pending(account) != null) store.write(intentKey(account), "")
        return Destination.Selected(account)
    }

    private suspend fun handleCreateFailure(
        account: Account,
        failure: ApiFailure,
    ) {
        val outcome =
            when (failure.code) {
                "Licence.Busy" -> if (failure.status == 409) Creation.Busy else null
                "Shop.SelectExistingShop" -> Creation.SelectExisting
                "Shop.GstLookupExpired" -> Creation.LookupExpired
                else -> null
            }
        when {
            outcome != null -> {
                store.save(intentKey(account), outcome)
            }

            failure.status in setOf(400, 403, 422, 429) || failure.code == "Account.AccessUnavailable" -> {
                store.write(intentKey(account), "")
                throw failure
            }

            failure.status == 401 -> {
                throw failure
            }
        }
    }

    private suspend fun noMemberships(account: Account): Destination {
        val state =
            when (pending(account)) {
                Creation.Busy -> {
                    val saved = store.load<SavedShop>(draftKey(account)) ?: throw ProtocolFailure()
                    store.write(intentKey(account), "")
                    resume(saved, account).copy(busyRefusal = true)
                }

                Creation.LookupExpired -> {
                    val saved = store.load<SavedShop>(draftKey(account)) ?: throw ProtocolFailure()
                    val manual = ShopState(ShopStep.Lookup, saved.draft, expired = true)
                    saveDraft(account, manual)
                    store.write(intentKey(account), "")
                    manual
                }

                Creation.SelectExisting -> {
                    ShopState(ShopStep.Support)
                }

                Creation.Uncertain, null -> {
                    ShopState(ShopStep.Reconcile)
                }
            }
        return Destination.Setup(state)
    }

    private fun picker(shops: List<Shop>) = Destination.Setup(ShopState(ShopStep.Picker, choices = shops))

    private suspend fun pending(account: Account): Creation? = store.load(intentKey(account))

    private fun draftKey(account: Account) = "first-shop-draft-v1-${account.userId}"

    private fun intentKey(account: Account) = "first-shop-intent-v1-${account.userId}"
}
