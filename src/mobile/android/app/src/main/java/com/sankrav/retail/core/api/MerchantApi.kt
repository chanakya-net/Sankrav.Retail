package com.sankrav.retail.core.api

import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import kotlinx.serialization.SerializationException
import kotlinx.serialization.json.Json
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.JsonPrimitive
import okhttp3.MediaType.Companion.toMediaType
import okhttp3.OkHttpClient
import okhttp3.RequestBody
import okhttp3.ResponseBody
import okio.BufferedSink
import retrofit2.Response
import retrofit2.Retrofit
import retrofit2.http.Body
import retrofit2.http.GET
import retrofit2.http.Header
import retrofit2.http.POST
import retrofit2.http.QueryMap
import retrofit2.http.Url
import java.io.IOException
import java.time.Duration
import java.time.Instant
import java.time.ZonedDateTime
import java.time.format.DateTimeFormatter
import java.time.format.DateTimeParseException

internal val merchantJson =
    Json {
        ignoreUnknownKeys = true
        explicitNulls = false
        encodeDefaults = true
    }

internal class ApiFailure(
    val status: Int,
    val code: String? = null,
    val retryAt: Instant? = null,
    val enforced: Boolean? = null,
) : Exception("Merchant request failed")

internal class ProtocolFailure : Exception("Invalid merchant response")

private interface Routes {
    @GET
    suspend fun get(
        @Url path: String,
        @Header("Authorization") authorization: String?,
        @QueryMap query: Map<String, String>,
    ): Response<ResponseBody>

    @POST
    suspend fun post(
        @Url path: String,
        @Header("Authorization") authorization: String?,
        @Body body: RequestBody,
    ): Response<ResponseBody>
}

// Commands, including refresh rotation, must never be retried by the HTTP stack.
private class Command(
    private val payload: String,
) : RequestBody() {
    override fun isOneShot() = true

    override fun contentType() = "application/json; charset=utf-8".toMediaType()

    override fun writeTo(sink: BufferedSink) {
        sink.writeUtf8(payload)
    }
}

internal class MerchantApi(
    baseUrl: String,
    userAgent: String,
) {
    private val routes =
        Retrofit
            .Builder()
            .baseUrl(baseUrl)
            .client(
                OkHttpClient
                    .Builder()
                    .connectTimeout(Duration.ofSeconds(8))
                    .readTimeout(Duration.ofSeconds(18))
                    .writeTimeout(Duration.ofSeconds(12))
                    .callTimeout(Duration.ofSeconds(28))
                    .retryOnConnectionFailure(false)
                    .followRedirects(false)
                    .followSslRedirects(false)
                    .addInterceptor { chain ->
                        chain.proceed(
                            chain
                                .request()
                                .newBuilder()
                                .header("User-Agent", userAgent)
                                .build(),
                        )
                    }.build(),
            ).build()
            .create(Routes::class.java)

    suspend inline fun <reified T> get(
        path: String,
        token: String? = null,
        query: Map<String, String> = emptyMap(),
    ): T = request(path, token, null, query)

    suspend inline fun <reified T> post(
        path: String,
        payload: JsonObject,
        token: String? = null,
    ): T = request(path, token, payload.toString())

    suspend inline fun <reified T> request(
        path: String,
        token: String?,
        payload: String?,
        query: Map<String, String> = emptyMap(),
    ): T =
        withContext(Dispatchers.IO) {
            val body = exchange(path, token, payload, query = query)
            try {
                merchantJson.decodeFromString<T>(body)
            } catch (_: SerializationException) {
                throw ProtocolFailure()
            }
        }

    suspend fun exchange(
        path: String,
        token: String?,
        payload: String?,
        expectedStatus: Int? = null,
        query: Map<String, String> = emptyMap(),
    ): String =
        withContext(Dispatchers.IO) {
            // Never resolve a server-returned URL, even if a future caller forgets to validate an ID.
            val allowed =
                Regex(
                    "[A-Za-z0-9-]+(?:/[A-Za-z0-9-]+)*" +
                        "(?:[?](?:after=[a-fA-F0-9-]{36}|from=\\d{4}-\\d{2}-\\d{2}&to=\\d{4}-\\d{2}-\\d{2}))?",
                )
            require(path.matches(allowed)) { "Invalid relative path" }
            val bearer = token?.let { "Bearer $it" }
            val response =
                if (payload == null) {
                    routes.get(path, bearer, query)
                } else {
                    routes.post(path, bearer, Command(payload))
                }
            if (!response.isSuccessful) throw failure(response)
            val body = response.body()?.use { it.string() }.orEmpty()
            if (expectedStatus != null && response.code() != expectedStatus) throw ProtocolFailure()
            body
        }

    private fun failure(response: Response<ResponseBody>): ApiFailure {
        val retryAt = response.headers()["Retry-After"]?.let(::retryAfter)
        val problem =
            try {
                val body = response.errorBody()?.use { it.string() }
                body?.let { merchantJson.parseToJsonElement(it) as? JsonObject }
            } catch (_: SerializationException) {
                null
            } catch (_: IOException) {
                null
            }
        val code = (problem?.get("code") as? JsonPrimitive)?.content
        val enforced = (problem?.get("enforced") as? JsonPrimitive)?.content?.toBooleanStrictOrNull()
        return ApiFailure(response.code(), code, retryAt, enforced)
    }

    private fun retryAfter(header: String): Instant? {
        header.toLongOrNull()?.takeIf { it in 0..Int.MAX_VALUE }?.let { return Instant.now().plusSeconds(it) }
        return try {
            ZonedDateTime.parse(header, DateTimeFormatter.RFC_1123_DATE_TIME).toInstant()
        } catch (_: DateTimeParseException) {
            null
        }
    }
}
