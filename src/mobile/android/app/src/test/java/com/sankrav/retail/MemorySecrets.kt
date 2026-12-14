package com.sankrav.retail

import com.sankrav.retail.core.storage.SecretStore
import com.sankrav.retail.core.storage.StorageFailure

internal class MemorySecrets : SecretStore {
    private val records = mutableMapOf<String, String>()
    var failWrite: (String) -> Boolean = { false }

    override suspend fun read(name: String): String? = records[name]

    override suspend fun write(
        name: String,
        value: String,
    ) {
        if (failWrite(value)) throw StorageFailure()
        records[name] = value
    }

    fun contains(needle: String) = records.values.any { it.contains(needle) }
}
