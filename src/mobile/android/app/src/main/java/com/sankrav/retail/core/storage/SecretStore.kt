package com.sankrav.retail.core.storage

import com.sankrav.retail.core.api.merchantJson
import kotlinx.serialization.SerializationException
import kotlinx.serialization.encodeToString

internal class StorageFailure : Exception("Secure storage unavailable")

internal interface SecretStore {
    suspend fun read(name: String): String?

    suspend fun write(
        name: String,
        value: String,
    )
}

internal suspend inline fun <reified T> SecretStore.load(name: String): T? {
    val text = read(name)?.takeIf { it.isNotEmpty() } ?: return null
    return try {
        merchantJson.decodeFromString<T>(text)
    } catch (_: SerializationException) {
        throw StorageFailure()
    }
}

internal suspend inline fun <reified T> SecretStore.save(
    name: String,
    value: T,
) = write(name, merchantJson.encodeToString(value))
