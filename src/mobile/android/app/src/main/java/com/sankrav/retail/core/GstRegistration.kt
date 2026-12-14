package com.sankrav.retail.core

private val registrationShape = Regex("[0-9]{2}[A-Z]{5}[0-9]{4}[A-Z][1-9A-Z]Z[0-9A-Z]")
private val uinShape = Regex("[0-9]{2}[A-Z0-9]{13}")
private val panShape = Regex("[A-Z]{5}[0-9]{4}[A-Z]")
private val phoneShape = Regex("\\+?[0-9]{7,15}")
private const val ALPHABET = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZ"

internal fun String.isValidGstin(): Boolean {
    val value = trim().uppercase()
    if (!value.matches(registrationShape) || value.take(2) !in GstStates.all) return false
    val sum =
        value
            .dropLast(1)
            .mapIndexed { index, character ->
                val digit = ALPHABET.indexOf(character) * (1 + index % 2)
                digit / ALPHABET.length + digit % ALPHABET.length
            }.sum()
    return value.last() == ALPHABET[(ALPHABET.length - sum % ALPHABET.length) % ALPHABET.length]
}

internal fun String.isValidUin(): Boolean {
    val value = trim().uppercase()
    return value.matches(uinShape) && value.take(2) in GstStates.all
}

internal fun String.isValidPan(): Boolean = trim().uppercase().matches(panShape)

internal fun String.isValidPhone(): Boolean = trim().matches(phoneShape)

internal enum class PartyTaxpayerKind { Regular, Composition, Sez }

internal fun classifyTaxpayerType(label: String?): PartyTaxpayerKind =
    when (label?.trim()?.lowercase()) {
        "composition", "composition scheme", "composition taxpayer" -> PartyTaxpayerKind.Composition
        "sez", "sez unit", "sez developer" -> PartyTaxpayerKind.Sez
        else -> PartyTaxpayerKind.Regular
    }

internal fun parseCreditLimitPaise(raw: String): Long? {
    val trimmed = raw.trim()
    if (trimmed.isEmpty()) return null
    val match = Regex("^(\\d+)(?:\\.(\\d{1,2}))?$").matchEntire(trimmed) ?: return null
    val rupees = match.groupValues[1].toLongOrNull() ?: return null
    val fraction = match.groupValues[2].padEnd(2, '0').toLong()
    if (rupees > 99_999_999L) return null
    return rupees * 100L + fraction
}
