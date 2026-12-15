package com.sankrav.retail.core.ui

import androidx.annotation.StringRes
import com.sankrav.retail.R
import com.sankrav.retail.core.api.ApiFailure
import java.time.Instant

internal class Problem(
    @param:StringRes val messageId: Int,
    val retryAt: Instant? = null,
) : Exception("Merchant action unavailable")

private val messages =
    mapOf(
        "Auth.InvalidCredentials" to R.string.invalid_credentials,
        "Auth.UserLoginDisabled" to R.string.login_disabled,
        "Auth.InvalidChallenge" to R.string.invalid_code,
        "Auth.RecoverySupportRequired" to R.string.recovery_required,
        "Auth.EmailDeliveryUnavailable" to R.string.email_unavailable,
        "Auth.InvalidEmail" to R.string.invalid_email,
        "Auth.InvalidPhoneNumber" to R.string.invalid_phone,
        "Auth.PhoneDeliveryUnavailable" to R.string.phone_unavailable,
        "Auth.PhoneEnrollmentUnavailable" to R.string.phone_unavailable,
        "Auth.PhoneUnavailable" to R.string.phone_unavailable,
        "Shop.GstLookupExpired" to R.string.gst_expired,
        "Shop.GstNumberInvalid" to R.string.gst_invalid,
        "Shop.GstLookupUnavailable" to R.string.gst_unavailable,
        "Shop.GstLookupNotFound" to R.string.gst_unavailable,
        "Shop.SelectExistingShop" to R.string.shop_recovery,
        "Item.BarcodeAlreadyExists" to R.string.product_barcode_taken,
        "Item.NameAlreadyExists" to R.string.product_name_taken,
        "Trial.OwnerRequired" to R.string.trial_owner,
    )

internal fun ApiFailure.safeProblem(): Problem {
    val fallback =
        when (status) {
            400, 422 -> R.string.validation_failed
            403 -> R.string.access_denied
            429 -> R.string.throttled
            else -> R.string.error_generic
        }
    return Problem(if (status == 429) fallback else messages[code] ?: fallback, retryAt)
}
