package com.sankrav.retail.features.parties

import com.sankrav.retail.R
import com.sankrav.retail.core.api.ApiFailure
import com.sankrav.retail.core.api.MerchantApi
import com.sankrav.retail.core.api.ProtocolFailure
import com.sankrav.retail.core.isValidGstin
import com.sankrav.retail.core.session.Account
import com.sankrav.retail.core.session.ScopeChanged
import com.sankrav.retail.core.session.SessionExpired
import com.sankrav.retail.core.session.Sessions
import com.sankrav.retail.core.storage.StorageFailure
import com.sankrav.retail.core.ui.Problem
import com.sankrav.retail.core.ui.safeProblem
import kotlinx.serialization.json.buildJsonObject
import kotlinx.serialization.json.put
import java.io.IOException
import java.time.Clock

internal sealed interface PartyCallResult<out T> {
    data class Success<T>(
        val value: T,
    ) : PartyCallResult<T>

    data class Failed(
        val problem: Problem,
        val expiredLookup: Boolean = false,
    ) : PartyCallResult<Nothing>

    data class Expired(
        val problem: Problem = Problem(R.string.session_expired),
    ) : PartyCallResult<Nothing>

    data object ScopeDropped : PartyCallResult<Nothing>
}

internal class PartyClient(
    private val api: MerchantApi,
    private val sessions: Sessions,
    private val clock: Clock,
) {
    suspend fun loadCustomers(account: Account): PartyCallResult<List<CustomerDto>> =
        guarded { sessions.read(account) { token -> api.get<List<CustomerDto>>("customers", token) } }

    suspend fun loadSuppliers(account: Account): PartyCallResult<List<SupplierDto>> =
        guarded { sessions.read(account) { token -> api.get<List<SupplierDto>>("suppliers", token) } }

    suspend fun lookupGst(
        account: Account,
        rawGstin: String,
        partyType: String,
    ): PartyCallResult<PartyGstLookupDto> {
        val gstin = rawGstin.trim().uppercase()
        if (!gstin.isValidGstin()) return PartyCallResult.Failed(Problem(R.string.gst_invalid))
        return guarded {
            val body =
                buildJsonObject {
                    put("gstin", gstin)
                    put("partyType", partyType)
                }
            val result = sessions.send(account) { token -> api.post<PartyGstLookupDto>("parties/gst-lookup", body, token) }
            result.retryAfterSeconds?.let { seconds ->
                val retryAt = clock.instant().plusSeconds(seconds.coerceAtLeast(1).toLong())
                throw Problem(R.string.gst_unavailable, retryAt)
            }
            if (result.gstin?.trim()?.uppercase() != gstin || result.lookupId.isNullOrBlank()) throw ProtocolFailure()
            result
        }
    }

    suspend fun addCustomer(
        account: Account,
        draft: CustomerDraft,
        isOwner: Boolean,
        canManageCredit: Boolean,
    ): PartyCallResult<CustomerDto> {
        validateCustomerDraft(draft, isOwner, canManageCredit)?.let { return PartyCallResult.Failed(Problem(it)) }
        val body = buildAddCustomerJson(draft, isOwner, canManageCredit)
        return guarded { sessions.send(account) { token -> api.post<CustomerDto>("customers", body, token) } }
    }

    suspend fun addSupplier(
        account: Account,
        draft: SupplierDraft,
    ): PartyCallResult<SupplierDto> {
        validateSupplierDraft(draft)?.let { return PartyCallResult.Failed(Problem(it)) }
        val body = buildAddSupplierJson(draft)
        return guarded { sessions.send(account) { token -> api.post<SupplierDto>("suppliers", body, token) } }
    }

    private suspend fun <T> guarded(block: suspend () -> T): PartyCallResult<T> =
        try {
            PartyCallResult.Success(block())
        } catch (problem: Problem) {
            PartyCallResult.Failed(problem)
        } catch (error: ApiFailure) {
            if (error.status == 401) {
                PartyCallResult.Expired()
            } else {
                PartyCallResult.Failed(error.safeProblem(), expiredLookup = error.code == "Shop.GstLookupExpired")
            }
        } catch (_: SessionExpired) {
            PartyCallResult.Expired()
        } catch (_: ScopeChanged) {
            PartyCallResult.ScopeDropped
        } catch (_: StorageFailure) {
            if (!sessions.hasSession()) {
                PartyCallResult.Expired(Problem(R.string.storage_unavailable))
            } else {
                PartyCallResult.Failed(Problem(R.string.storage_unavailable))
            }
        } catch (_: ProtocolFailure) {
            PartyCallResult.Failed(Problem(R.string.error_generic))
        } catch (_: IOException) {
            PartyCallResult.Failed(Problem(R.string.offline))
        }
}
