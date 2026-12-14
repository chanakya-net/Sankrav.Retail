package com.sankrav.retail.features.trial

import com.sankrav.retail.core.api.ApiFailure
import com.sankrav.retail.core.api.MerchantApi
import com.sankrav.retail.core.api.ProtocolFailure
import com.sankrav.retail.core.api.merchantJson
import com.sankrav.retail.core.session.Account
import com.sankrav.retail.core.session.Sessions
import com.sankrav.retail.core.session.instant
import com.sankrav.retail.core.session.requireId
import com.sankrav.retail.core.storage.SecretStore
import com.sankrav.retail.core.storage.load
import com.sankrav.retail.core.storage.save
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import java.io.IOException

internal class Trials(
    private val api: MerchantApi,
    private val sessions: Sessions,
    private val store: SecretStore,
) {
    private val consent = Mutex()

    suspend fun open(account: Account): TrialState =
        consent.withLock {
            when (account.activeShop?.role) {
                "Manager", "Staff" -> return active(account) ?: TrialState.OwnerOnly
                "Owner" -> requireNotNull(account.activeShopId)
                else -> return TrialState.Denied
            }
            val saved = store.load<SavedConsent>(key(account))
            if (saved != null) return recover(account, saved)
            val preview = preview(account)
            if (!preview.eligible && preview.reason in setOf("CoverageExists", "AlreadyUsed")) {
                active(account)?.let { return it }
            }
            TrialState.Offer(preview)
        }

    suspend fun accept(
        account: Account,
        offer: TrialState.Offer,
    ): TrialState =
        consent.withLock {
            val policy = offer.preview.policy
            if (!offer.checked || !offer.preview.eligible || policy == null) return TrialState.Denied
            if (account.activeShop?.role != "Owner") return TrialState.Denied
            offer.preview.validate(shop(account))
            store.load<SavedConsent>(key(account))?.let { return recover(account, it) }
            val frozen = Consent.accepted(policy)
            store.save(key(account), SavedConsent(frozen, ReceiptState.Unconfirmed))
            send(account, frozen)
        }

    suspend fun retry(account: Account): TrialState =
        consent.withLock {
            if (account.activeShop?.role != "Owner") return TrialState.Denied
            val saved = store.load<SavedConsent>(key(account)) ?: return TrialState.Unknown
            val status = recover(account, saved)
            if (status != TrialState.Retry) return status
            val frozen = saved.acceptance
            // Re-read the same operation before retrying. A newer response might already have settled it.
            val offer = preview(account)
            if (!offer.eligible || !frozen.matches(offer.policy)) {
                store.write(key(account), "")
                return TrialState.Review(offer.reason ?: "PolicyChanged")
            }
            send(account, frozen)
        }

    private suspend fun preview(account: Account): Preview {
        val result = sessions.read(account) { api.get<Preview>(path(account), it) }
        result.validate(shop(account))
        return result
    }

    private suspend fun recover(
        account: Account,
        saved: SavedConsent,
    ): TrialState {
        val frozen = saved.acceptance
        frozen.validate()
        if (saved.receipt == ReceiptState.Applied) return confirmApplied(account)
        val route = "${path(account)}/operations/${frozen.operationKey.requireId()}"
        val fallback = if (saved.receipt == ReceiptState.Pending) TrialState.Pending else TrialState.Unknown
        val operation =
            try {
                sessions.read(account) { api.get<Operation>(route, it) }
            } catch (_: IOException) {
                return fallback
            } catch (failure: ApiFailure) {
                if (failure.status == 404 && failure.code == "Trial.OperationNotFound") {
                    return if (saved.receipt == ReceiptState.Unconfirmed) TrialState.Retry else TrialState.Review(null)
                }
                if (failure.status >= 500) return fallback
                throw failure
            }
        return settle(account, frozen, operation)
    }

    private suspend fun confirmApplied(account: Account): TrialState {
        val result =
            try {
                active(account) ?: return TrialState.Pending
            } catch (_: IOException) {
                return TrialState.Pending
            } catch (failure: ApiFailure) {
                if (failure.status >= 500) return TrialState.Pending
                throw failure
            }
        if (result is TrialState.Active || result is TrialState.Review) store.write(key(account), "")
        return result
    }

    private suspend fun send(
        account: Account,
        frozen: Consent,
    ): TrialState {
        val operation =
            try {
                sessions.send(account) {
                    api.request<Operation>(path(account), it, merchantJson.encodeToString(frozen))
                }
            } catch (failure: ApiFailure) {
                if (failure.status != 409 || failure.code != "Trial.OperationPending") throw failure
                // A different operation owns the pending trial. Our key was never accepted.
                store.write(key(account), "")
                return TrialState.Pending
            } catch (_: IOException) {
                return TrialState.Unknown
            }
        return settle(account, frozen, operation)
    }

    private suspend fun settle(
        account: Account,
        frozen: Consent,
        operation: Operation,
    ): TrialState {
        if (operation.operationKey != frozen.operationKey || operation.endsAt.instant() <= operation.acceptedAt.instant()) {
            throw ProtocolFailure()
        }
        return when (operation.status) {
            "Pending" -> {
                store.save(key(account), SavedConsent(frozen, ReceiptState.Pending))
                TrialState.Pending
            }

            "Applied" -> {
                store.save(key(account), SavedConsent(frozen, ReceiptState.Applied))
                confirmApplied(account)
            }

            "NeedsReview" -> {
                store.write(key(account), "")
                TrialState.Review(operation.reason)
            }

            else -> {
                TrialState.Denied
            }
        }
    }

    private suspend fun active(account: Account): TrialState? {
        val route = "licensing/shops/${shop(account)}/status"
        val response = sessions.read(account) { api.get<Subscription>(route, it) }
        val deadline = response.activeAccessDeadline(shop(account))
        if (response.state in setOf("Expired", "Suspended", "NeedsReview", "EvidenceIncomplete")) return TrialState.Review(null)
        if (response.entitlementSynchronization == "NeedsReview") return TrialState.Review(null)
        if (response.entitlementSynchronization == "Pending" || response.state == "PendingActivation") return TrialState.Pending
        if (response.state !in setOf("Active", "Grace", "Scheduled")) return TrialState.Denied
        return deadline?.let(TrialState::Active)
    }

    private fun shop(account: Account) = account.activeShopId?.requireId() ?: throw ProtocolFailure()

    private fun path(account: Account) = "licensing/shops/${shop(account)}/trial"

    private fun key(account: Account) = "trial-v1-${account.userId}-${shop(account)}"
}
