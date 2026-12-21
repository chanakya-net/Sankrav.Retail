package com.sankrav.retail.features.subscription

import androidx.annotation.StringRes
import com.sankrav.retail.R
import com.sankrav.retail.core.api.ApiFailure
import com.sankrav.retail.core.api.MerchantApi
import com.sankrav.retail.core.api.ProtocolFailure
import com.sankrav.retail.core.session.Account
import com.sankrav.retail.core.session.ScopeChanged
import com.sankrav.retail.core.session.SessionExpired
import com.sankrav.retail.core.session.Sessions
import com.sankrav.retail.core.session.requireId
import com.sankrav.retail.core.storage.StorageFailure
import com.sankrav.retail.core.ui.Problem
import java.io.IOException

internal class SubscriptionClient(
    private val api: MerchantApi,
    private val sessions: Sessions,
) {
    suspend fun fetch(account: Account): SubscriptionLoadResult =
        try {
            val shop = account.activeShop ?: throw ProtocolFailure()
            val shopId = shop.shopId.requireId()
            val status =
                sessions.read(account) { token ->
                    api.get<ShopSubscriptionStatusDto>("licensing/shops/$shopId/status", token)
                }
            status.validate(shopId)
            val (authority, authorityErr, enforced) = fetchAuthority(account, shopId)
            val accountName =
                if (shop.role.equals("Owner", ignoreCase = true) && !status.accountId.isNullOrBlank()) {
                    fetchBillingAccountName(account, status.accountId)
                } else {
                    null
                }
            SubscriptionLoadResult.Loaded(status, authority, authorityErr, accountName, enforced)
        } catch (error: ApiFailure) {
            if (error.status == 401) {
                SubscriptionLoadResult.Expired()
            } else {
                SubscriptionLoadResult.Failed(Problem(R.string.sub_unavailable, error.retryAt))
            }
        } catch (failure: SessionExpired) {
            SubscriptionLoadResult.Expired(failure.problem)
        } catch (_: ScopeChanged) {
            SubscriptionLoadResult.ScopeDropped
        } catch (_: StorageFailure) {
            if (!sessions.hasSession()) {
                SubscriptionLoadResult.Expired(Problem(R.string.storage_unavailable))
            } else {
                SubscriptionLoadResult.Failed(Problem(R.string.storage_unavailable))
            }
        } catch (_: ProtocolFailure) {
            SubscriptionLoadResult.Failed(Problem(R.string.sub_unavailable))
        } catch (_: IOException) {
            SubscriptionLoadResult.Failed(Problem(R.string.offline))
        }

    private suspend fun fetchAuthority(
        account: Account,
        shopId: String,
    ): AuthorityResult =
        try {
            val result =
                sessions.read(account) { token ->
                    api.get<ShopTradingAuthorityDto>("licensing/shops/$shopId/trading-authority", token)
                }
            val start = parseInstantOrNull(result.authorityVerifiedAt) ?: throw ProtocolFailure()
            val end = parseInstantOrNull(result.validUntil) ?: throw ProtocolFailure()
            if (result.schemaVersion != 1 || result.shopId != shopId || end <= start) throw ProtocolFailure()
            AuthorityResult(authority = result)
        } catch (error: ApiFailure) {
            if (error.status == 401) throw error
            AuthorityResult(error = mapAuthorityError(error), enforced = error.enforced)
        } catch (_: ProtocolFailure) {
            AuthorityResult(error = R.string.sub_authority_unavailable)
        } catch (_: IOException) {
            AuthorityResult(error = R.string.sub_authority_unavailable)
        }

    private suspend fun fetchBillingAccountName(
        account: Account,
        accountId: String,
    ): String? =
        try {
            val cursors = mutableSetOf<String>()
            var path = "billing/accounts"
            var matched: String? = null
            while (matched == null) {
                val page = sessions.read(account) { token -> api.get<BillingAccountListDto>(path, token) }
                matched =
                    page.accounts
                        .firstOrNull { it.accountId.equals(accountId, ignoreCase = true) }
                        ?.name
                        ?.ifBlank { null }
                val after = page.nextCursor?.takeIf { it.isNotBlank() } ?: break
                if (!cursors.add(after)) break
                path = "billing/accounts?after=${after.requireId()}"
            }
            matched
        } catch (error: ApiFailure) {
            if (error.status == 401) throw error
            null
        } catch (_: ProtocolFailure) {
            null
        } catch (_: IOException) {
            null
        }
}

private fun ShopSubscriptionStatusDto.validate(shop: String) {
    if (schemaVersion != 1 || shopId != shop || state.isBlank() ||
        parseInstantOrNull(evaluatedAt) == null || entitlementSynchronization.isBlank()
    ) {
        throw ProtocolFailure()
    }
}

private data class AuthorityResult(
    val authority: ShopTradingAuthorityDto? = null,
    @param:StringRes val error: Int? = null,
    val enforced: Boolean? = null,
)

@StringRes
internal fun mapAuthorityError(error: ApiFailure): Int =
    when (error.code) {
        "Licence.Expired" -> {
            R.string.sub_authority_expired
        }

        "Licence.TradingRestricted", "Licence.SecuritySuspended" -> {
            R.string.sub_authority_restricted
        }

        "Licence.PendingActivation" -> {
            R.string.sub_authority_pending
        }

        "Licence.Busy" -> {
            R.string.sub_authority_busy
        }

        else -> {
            when (error.status) {
                429 -> R.string.sub_authority_busy
                403 -> R.string.sub_authority_restricted
                else -> R.string.sub_authority_unavailable
            }
        }
    }

internal fun applySubscriptionLoad(
    current: SubscriptionState,
    result: SubscriptionLoadResult,
): SubscriptionState =
    when (result) {
        is SubscriptionLoadResult.Loaded -> {
            current.copy(
                loading = false,
                loaded = true,
                status = result.status,
                authority = result.authority,
                authorityErrorRes = result.authorityErrorRes,
                billingAccountName = result.billingAccountName,
                denialEnforced = result.denialEnforced,
                error = null,
            )
        }

        is SubscriptionLoadResult.Failed -> {
            SubscriptionState(error = result.problem, detailsExpanded = current.detailsExpanded)
        }

        is SubscriptionLoadResult.Expired, SubscriptionLoadResult.ScopeDropped -> {
            current.copy(loading = false)
        }
    }
