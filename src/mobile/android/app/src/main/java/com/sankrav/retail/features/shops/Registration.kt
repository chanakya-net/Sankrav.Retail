package com.sankrav.retail.features.shops

import com.sankrav.retail.core.GstStates

internal val gstStates = GstStates.all

private val registrationShape = Regex("[0-9]{2}[A-Z]{5}[0-9]{4}[A-Z][1-9A-Z]Z[0-9A-Z]")
private const val ALPHABET = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ"

internal fun String.isRegistration(): Boolean {
    if (!matches(registrationShape) || take(2) !in gstStates) return false
    val sum =
        dropLast(1)
            .mapIndexed { index, character ->
                val digit = ALPHABET.indexOf(character) * (1 + index % 2)
                digit / ALPHABET.length + digit % ALPHABET.length
            }.sum()
    return last() == ALPHABET[(ALPHABET.length - sum % ALPHABET.length) % ALPHABET.length]
}
