package com.sankrav.retail

import android.content.Context
import android.os.Build
import com.sankrav.retail.core.api.ApiFailure
import com.sankrav.retail.core.api.MerchantApi
import com.sankrav.retail.core.api.ProtocolFailure
import com.sankrav.retail.core.session.Sessions
import com.sankrav.retail.core.storage.AndroidSecretStore
import com.sankrav.retail.core.storage.SecretStore
import com.sankrav.retail.features.auth.AuthenticationFlow
import com.sankrav.retail.features.dashboard.DashboardClient
import com.sankrav.retail.features.parties.PartyClient
import com.sankrav.retail.features.parties.PartyDraftStore
import com.sankrav.retail.features.products.ProductClient
import com.sankrav.retail.features.shops.FirstShop
import com.sankrav.retail.features.shops.GstLookup
import com.sankrav.retail.features.subscription.SubscriptionClient
import com.sankrav.retail.features.trial.Affiliations
import com.sankrav.retail.features.trial.Trials
import java.io.IOException
import java.time.Clock

internal class RetailServices(
    api: MerchantApi,
    storage: SecretStore,
    clock: Clock,
) {
    val sessions = Sessions(api, storage, clock)
    val auth = AuthenticationFlow(api, sessions, clock)
    val shops = FirstShop(api, sessions, storage)
    val lookup = GstLookup(api, sessions, clock)
    val trials = Trials(api, sessions, storage)
    val billing = Affiliations(api, sessions, storage)
    val dashboard = DashboardClient(api, sessions)
    val subscription = SubscriptionClient(api, sessions)
    val products = ProductClient(api, sessions, storage)
    val edits = PartyDraftStore(storage)
    val parties = PartyClient(api, sessions, clock, edits)

    suspend fun phoneAvailability(): Boolean? =
        try {
            auth.phoneAvailable()
        } catch (_: ApiFailure) {
            null
        } catch (_: IOException) {
            null
        } catch (_: ProtocolFailure) {
            null
        }

    companion object {
        fun create(context: Context): RetailServices {
            val agent = "SankravRetail/${BuildConfig.VERSION_NAME} (Android ${Build.VERSION.SDK_INT})"
            return RetailServices(MerchantApi(BuildConfig.MERCHANT_API, agent), AndroidSecretStore(context), Clock.systemUTC())
        }
    }
}
