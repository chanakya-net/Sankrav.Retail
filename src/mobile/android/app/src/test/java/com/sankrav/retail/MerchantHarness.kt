package com.sankrav.retail

import com.sankrav.retail.core.api.MerchantApi
import com.sankrav.retail.core.api.merchantJson
import com.sankrav.retail.core.session.Account
import com.sankrav.retail.core.session.Authentication
import com.sankrav.retail.core.session.Sessions
import com.sankrav.retail.features.auth.AuthState
import com.sankrav.retail.features.auth.AuthenticationFlow
import com.sankrav.retail.features.shops.FirstShop
import com.sankrav.retail.features.shops.Regime
import com.sankrav.retail.features.shops.ShopDraft
import com.sankrav.retail.features.shops.ShopState
import com.sankrav.retail.features.shops.ShopStep
import com.sankrav.retail.features.trial.Affiliations
import com.sankrav.retail.features.trial.Trials
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.jsonObject
import kotlinx.serialization.json.jsonPrimitive
import mockwebserver3.MockResponse
import mockwebserver3.MockWebServer
import mockwebserver3.RecordedRequest
import mockwebserver3.SocketEffect
import org.junit.Assert.assertEquals
import java.net.InetAddress
import java.time.Clock
import java.time.Instant
import java.time.ZoneOffset
import java.util.concurrent.TimeUnit

internal fun contract(path: String): JsonObject {
    val source = checkNotNull(MerchantHarness::class.java.classLoader?.getResourceAsStream(path)) { "Required contract missing" }
    return source.bufferedReader().use { merchantJson.parseToJsonElement(it.readText()).jsonObject }
}

internal fun JsonObject.field(name: String) = getValue(name).jsonPrimitive.content

internal suspend inline fun <reified T : Throwable> expectFailure(crossinline action: suspend () -> Unit): T {
    try {
        action()
    } catch (failure: Throwable) {
        if (failure is T) return failure
        throw failure
    }
    error("Expected failure did not occur")
}

internal class MerchantHarness : AutoCloseable {
    val fixture = contract("mobile-onboarding-v1.json")
    val login = merchantJson.decodeFromString<Authentication>(fixture.getValue("login").toString())

    // Use the same loopback address for both ends, independent of localhost address ordering.
    private val loopback = InetAddress.getByName("127.0.0.1")
    val server = MockWebServer().apply { start(loopback, 0) }
    val clock: Clock = Clock.fixed(Instant.parse("2030-02-10T00:00:00Z"), ZoneOffset.UTC)
    val api = MerchantApi("http://${loopback.hostAddress}:${server.port}/api/", "SankravRetail/1 (Android QA)")
    val secrets = MemorySecrets()
    val sessions = Sessions(api, secrets, clock)
    val shops = FirstShop(api, sessions, secrets)
    val auth = AuthenticationFlow(api, sessions, clock)
    val trials = Trials(api, sessions, secrets)
    val billing = Affiliations(api, sessions, secrets)
    val credentials = AuthState(identifier = "  owner@example.test ", password = "demo-only")
    val draft =
        ShopState(
            ShopStep.Review,
            ShopDraft(
                name = "Test Mart",
                address = "123 Example Street",
                city = "Bengaluru",
                state = "Karnataka",
                stateCode = "29",
                pincode = "560001",
                regime = Regime.Unregistered,
            ),
        )

    suspend fun owner(role: String = "Owner"): Account {
        val shop = checkNotNull(login.shops).single().copy(role = role)
        return sessions.signIn(login.copy(shops = listOf(shop)))
    }

    suspend fun newAccount() = sessions.signIn(login.copy(shops = emptyList(), activeShopId = null))

    fun enqueue(
        body: String,
        status: Int = 200,
    ) {
        server.enqueue(
            MockResponse
                .Builder()
                .code(status)
                .body(body)
                .build(),
        )
    }

    fun fail(
        code: String,
        status: Int,
    ) = enqueue("""{"code":"$code","title":"Never render this"}""", status)

    fun drop() {
        server.enqueue(MockResponse.Builder().onResponseStart(SocketEffect.CloseSocket()).build())
    }

    fun expect(
        method: String,
        path: String,
    ): RecordedRequest {
        val request = checkNotNull(server.takeRequest(10, TimeUnit.SECONDS))
        assertEquals(method, request.method)
        assertEquals("/api/$path", request.target)
        return request
    }

    override fun close() {
        server.close()
    }
}

internal fun RecordedRequest.json(): JsonObject = merchantJson.parseToJsonElement(checkNotNull(body).utf8()).jsonObject

internal const val OTHER_ID = "fee77043-37ca-45a4-812d-20aae94d4199"
internal const val SHOP_ID = "5ad1f624-fa6f-4720-9771-09f70acb7338"
internal const val POLICY_ID = "98e6952b-e8cf-46ba-9740-657aa7bbdc36"
internal const val TRIAL = "licensing/shops/$SHOP_ID/trial"
internal const val STATUS = "licensing/shops/$SHOP_ID/status"
internal const val ACTIVATED = "2030-02-10T00:00:00Z"
internal const val ENDS = "2030-02-24T00:00:00Z"

internal val offerJson =
    """
    {"shopId":"$SHOP_ID","eligible":true,"activeMembers":1,"prospectiveEnd":"$ENDS",
    "policy":{"policyId":"$POLICY_ID","policyRevision":2,"termsVersion":"trial-local-1",
    "memberCap":5,"accountTrialCap":1,"developmentFixture":false}}
    """.trimIndent()

internal val activeJson =
    """
    {"shopId":"$SHOP_ID","schemaVersion":1,"state":"Active","evaluatedAt":"$ACTIVATED",
    "term":{"state":"Active","evidenceState":"Complete","basis":"Trial","startsAt":"$ACTIVATED","paidThrough":"$ENDS"},
    "entitlementSynchronization":"Applied","synchronization":{"state":"Applied","delivery":"Acknowledged",
    "savedAccountRevision":3,"savedShopRevision":4,"appliedAccountRevision":3,"appliedShopRevision":4,
    "lastSynchronizedAt":"$ACTIVATED"}}
    """.trimIndent()

internal fun operation(
    key: String,
    status: String,
    reason: String? = null,
): String {
    val detail = reason?.let { ""","reason":"$it"""" }.orEmpty()
    return """{"operationKey":"$key","status":"$status","acceptedAt":"$ACTIVATED","endsAt":"$ENDS"$detail}"""
}
