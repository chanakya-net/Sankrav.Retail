package com.sankrav.retail.features.parties

import com.sankrav.retail.core.api.ProtocolFailure
import kotlinx.serialization.Serializable

internal const val MAX_DIRECTORY_SEARCH_LENGTH = 200

// Older pending supplier drafts can exceed the directory's UTF-16 search limit.
internal val SupplierDraft.recoverySearch: String
    get() {
        val prefix = name.trim().take(MAX_DIRECTORY_SEARCH_LENGTH)
        return prefix.trimEnd { it.isWhitespace() || it.isHighSurrogate() }
    }

internal data class DirectoryQuery(
    val search: String = "",
    val page: Int = 1,
) {
    fun parameters(): Map<String, String> =
        mapOf("pageNumber" to page.toString(), "pageSize" to PAGE_SIZE.toString(), "search" to search.trim())
}

internal const val PAGE_SIZE = 20

@Serializable
internal data class DirectoryPage<T>(
    val items: List<T>,
    val totalCount: Int,
    val pageNumber: Int,
    val pageSize: Int,
) {
    fun validate(
        query: DirectoryQuery,
        id: (T) -> String,
    ): DirectoryPage<T> {
        val ids = items.map(id)
        if (pageNumber != query.page || pageSize != PAGE_SIZE || items.size > pageSize || totalCount < items.size ||
            ids.any { it.isBlank() } || ids.distinct().size != items.size
        ) {
            throw ProtocolFailure()
        }
        return this
    }
}
