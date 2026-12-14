package com.sankrav.retail.features.trial

import com.sankrav.retail.R
import com.sankrav.retail.core.api.ApiFailure
import com.sankrav.retail.core.api.MerchantApi
import com.sankrav.retail.core.api.ProtocolFailure
import com.sankrav.retail.core.session.Account
import com.sankrav.retail.core.session.Sessions
import com.sankrav.retail.core.session.requireId
import com.sankrav.retail.core.storage.SecretStore
import com.sankrav.retail.core.storage.StorageFailure
import com.sankrav.retail.core.storage.load
import com.sankrav.retail.core.storage.save
import com.sankrav.retail.core.ui.Problem
import kotlinx.serialization.json.JsonNull
import kotlinx.serialization.json.buildJsonObject
import kotlinx.serialization.json.put

internal class Affiliations(
    private val api: MerchantApi,
    private val sessions: Sessions,
    private val store: SecretStore,
) {
    suspend fun open(account: Account): BillingState {
        val saved = store.load<BillingDraft>(key(account)) ?: return accounts(account)
        saved.operationKey.requireId()
        if (saved.requestId == null) return BillingState(saved)
        return readConsent(account, saved)
    }

    suspend fun clearApplied(account: Account) {
        if (account.activeShop?.role != "Owner") return
        val location = key(account)
        try {
            if (store.load<BillingDraft>(location)?.step == LinkStep.Applied) store.write(location, "")
        } catch (_: StorageFailure) {
            // A verified trial decision stands. Leave unreadable evidence for a later cleanup attempt.
            return
        }
    }

    suspend fun submit(
        account: Account,
        state: BillingState,
    ): BillingState {
        val draft = state.draft
        val saved = store.load<BillingDraft>(key(account))
        if (saved != null && saved != draft) return open(account)
        val command =
            when (draft.step) {
                LinkStep.Choose -> {
                    if (draft.name.isBlank() || draft.name.trim().length > 120) throw Problem(R.string.validation_failed)
                    draft.copy(name = draft.name.trim(), step = LinkStep.Create)
                }

                LinkStep.Create, LinkStep.Request, LinkStep.Grant, LinkStep.Accept, LinkStep.Revoke -> {
                    draft
                }

                else -> {
                    throw ProtocolFailure()
                }
            }
        command.operationKey.requireId()
        store.save(key(account), command)
        return try {
            when (command.step) {
                LinkStep.Create -> create(account, command)
                LinkStep.Request -> request(account, command)
                LinkStep.Grant, LinkStep.Accept, LinkStep.Revoke -> decide(account, command)
                else -> throw ProtocolFailure()
            }
        } catch (failure: ApiFailure) {
            if (failure.status in setOf(400, 403, 409) &&
                command.requestId == null &&
                store.load<BillingDraft>(key(account)) == command
            ) {
                store.write(key(account), "")
            }
            throw failure
        }
    }

    suspend fun revoke(
        account: Account,
        state: BillingState,
    ): BillingState {
        val saved = store.load<BillingDraft>(key(account)) ?: throw ProtocolFailure()
        if (saved != state.draft || saved.step != LinkStep.Accept) throw ProtocolFailure()
        val repeal = saved.transition(LinkStep.Revoke)
        store.save(key(account), repeal)
        return decide(account, repeal)
    }

    private suspend fun accounts(account: Account): BillingState {
        val all = mutableListOf<BillingAccount>()
        val cursors = mutableSetOf<String>()
        var path = ACCOUNTS
        do {
            val page = sessions.read(account) { api.get<BillingPage>(path, it) }
            page.accounts.forEach(BillingAccount::validate)
            all.addAll(page.accounts)
            val after = page.nextCursor?.requireId() ?: break
            if (!cursors.add(after)) throw ProtocolFailure()
            path = "$ACCOUNTS?after=$after"
        } while (true)
        if (all.map { it.accountId }.distinct().size != all.size) throw ProtocolFailure()
        return BillingState(BillingDraft.begin(LinkStep.Choose, ""), all)
    }

    private suspend fun create(
        account: Account,
        draft: BillingDraft,
    ): BillingState {
        val body =
            buildJsonObject {
                put("operationKey", draft.operationKey)
                put("name", draft.name)
            }
        val created = sessions.send(account) { api.post<BillingAccount>(ACCOUNTS, body, it) }
        created.validate()
        val next = BillingDraft.begin(LinkStep.Request, created.name, created.accountId)
        store.save(key(account), next)
        return BillingState(next)
    }

    private suspend fun request(
        account: Account,
        draft: BillingDraft,
    ): BillingState {
        val id = draft.accountId?.requireId() ?: throw ProtocolFailure()
        val body =
            buildJsonObject {
                put("operationKey", draft.operationKey)
                put("shopId", shop(account))
                put("termId", JsonNull)
                put("withoutCoverage", true)
            }
        val request = sessions.send(account) { api.post<LinkRequest>("$ACCOUNTS/$id/affiliations", body, it) }
        request.validate(id, shop(account))
        val saved = BillingDraft.begin(LinkStep.Read, request.accountName, id, request.requestId)
        store.save(key(account), saved)
        return readConsent(account, saved)
    }

    private suspend fun readConsent(
        account: Account,
        draft: BillingDraft,
    ): BillingState {
        val path = consentPath(account, draft)
        val consent = sessions.read(account) { api.get<OwnerConsent>(path, it) }
        return record(account, draft, consent)
    }

    private suspend fun decide(
        account: Account,
        draft: BillingDraft,
    ): BillingState {
        draft.operationKey.requireId()
        val decision =
            when (draft.step) {
                LinkStep.Grant -> "grant"
                LinkStep.Accept -> "accept"
                LinkStep.Revoke -> "revoke"
                else -> throw ProtocolFailure()
            }
        val body = buildJsonObject { put("operationKey", draft.operationKey) }
        val path = "${consentPath(account, draft)}/$decision"
        val consent = sessions.send(account) { api.post<OwnerConsent>(path, body, it) }
        return record(account, draft, consent)
    }

    private suspend fun record(
        account: Account,
        draft: BillingDraft,
        consent: OwnerConsent,
    ): BillingState {
        consent.request.validate(draft.accountId ?: throw ProtocolFailure(), shop(account))
        if (consent.request.requestId != draft.requestId || consent.ownerName.isBlank() || consent.shopName.isBlank()) {
            throw ProtocolFailure()
        }
        val step =
            when (consent.status) {
                "AwaitingConsent" -> LinkStep.Grant
                "Granted" -> if (draft.step == LinkStep.Revoke) LinkStep.Revoke else LinkStep.Accept
                "Accepted" -> LinkStep.Pending
                "Applied" -> LinkStep.Applied
                "Expired", "NeedsReview", "Stale", "Revoked", "Transferred" -> LinkStep.Review
                else -> throw ProtocolFailure()
            }
        val next = draft.transition(step)
        if (step == LinkStep.Review) {
            store.write(key(account), "")
        } else {
            store.save(key(account), next)
        }
        return BillingState(next, consent = consent)
    }

    private fun consentPath(
        account: Account,
        draft: BillingDraft,
    ): String {
        val id = draft.accountId?.requireId() ?: throw ProtocolFailure()
        val request = draft.requestId?.requireId() ?: throw ProtocolFailure()
        return "$ACCOUNTS/$id/affiliations/${shop(account)}/$request/consent"
    }

    private fun shop(account: Account): String {
        if (account.activeShop?.role != "Owner") throw Problem(R.string.trial_owner)
        return account.activeShopId?.requireId() ?: throw ProtocolFailure()
    }

    private fun key(account: Account) = "affiliation-v1-${account.userId}-${shop(account)}"

    private companion object {
        const val ACCOUNTS = "billing/accounts"
    }
}
