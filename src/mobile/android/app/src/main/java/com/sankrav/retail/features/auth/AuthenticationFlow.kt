package com.sankrav.retail.features.auth

import com.sankrav.retail.R
import com.sankrav.retail.core.api.MerchantApi
import com.sankrav.retail.core.api.ProtocolFailure
import com.sankrav.retail.core.session.Account
import com.sankrav.retail.core.session.Authentication
import com.sankrav.retail.core.session.Sessions
import com.sankrav.retail.core.session.instant
import com.sankrav.retail.core.ui.Problem
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.buildJsonObject
import kotlinx.serialization.json.put
import java.time.Clock

@Serializable
private class Availability(
    val enabled: Boolean,
)

@Serializable
private class Receipt(
    val challengeId: String,
    val maskedDestination: String,
    val resendAllowedAt: String,
    val expiresAt: String,
)

internal class AuthenticationFlow(
    private val api: MerchantApi,
    private val sessions: Sessions,
    private val clock: Clock,
) {
    suspend fun phoneAvailable(): Boolean = api.get<Availability>("auth/phone/availability").enabled

    suspend fun password(state: AuthState): Account {
        if (state.identifier.isBlank() || state.password.isEmpty()) throw Problem(R.string.invalid_credentials)
        val body =
            buildJsonObject {
                put("identifier", state.identifier.trim())
                put("password", state.password)
            }
        return sessions.signIn(api.post<Authentication>("auth/login", body))
    }

    suspend fun email(state: AuthState): AuthState {
        val email = state.identifier.trim()
        if (!email.matches(Regex("[^@\\s]+@[^@\\s]+"))) throw Problem(R.string.invalid_email)
        val body = buildJsonObject { put("email", email) }
        val reset = state.step in setOf(AuthStep.Forgot, AuthStep.ResetSent)
        val path = if (reset) "auth/password-reset/request" else "auth/enrollment/email/request"
        api.post<kotlinx.serialization.json.JsonObject>(path, body)
        return state.open(if (reset) AuthStep.ResetSent else AuthStep.VerifyEmail)
    }

    suspend fun requestCode(
        state: AuthState,
        available: Boolean,
    ): AuthState {
        if (!available) throw Problem(R.string.phone_unavailable)
        val retry = state.challenge?.resendAllowedAt
        if (retry != null && retry.isAfter(clock.instant())) throw Problem(R.string.throttled, retry)
        val phone = state.phone.trim().replace(Regex("[\\s.() -]"), "")
        val normalized = if (phone.matches(Regex("[6-9][0-9]{9}"))) "+91$phone" else phone
        if (!normalized.matches(Regex("\\+[1-9][0-9]{7,14}"))) throw Problem(R.string.invalid_phone)
        val body = buildJsonObject { put("phoneNumber", normalized) }
        val creating = state.step in setOf(AuthStep.PhoneRegister, AuthStep.VerifyRegister)
        val path = if (creating) "auth/phone/enrollment/request" else "auth/phone/login/request"
        val receipt = api.post<Receipt>(path, body)
        val challenge =
            Challenge(
                receipt.challengeId,
                receipt.maskedDestination,
                receipt.resendAllowedAt.instant(),
                receipt.expiresAt.instant(),
            )
        val step = if (creating) AuthStep.VerifyRegister else AuthStep.VerifyLogin
        return state.open(step).copy(challenge = challenge)
    }

    suspend fun verifyPhone(
        state: AuthState,
        available: Boolean,
    ): Account {
        if (!available) throw Problem(R.string.phone_unavailable)
        val challenge = state.challenge ?: throw ProtocolFailure()
        if (!challenge.expiresAt.isAfter(clock.instant()) || !state.code.matches(Regex("[0-9]{6,10}"))) {
            throw Problem(R.string.invalid_code)
        }
        val creating = state.step == AuthStep.VerifyRegister
        if (creating && (state.firstName.isBlank() || state.lastName.isBlank())) throw Problem(R.string.validation_failed)
        val body =
            buildJsonObject {
                put("challengeId", challenge.id)
                put("code", state.code)
                if (creating) {
                    put("firstName", state.firstName.trim())
                    put("lastName", state.lastName.trim())
                }
            }
        val path = if (creating) "auth/phone/enrollment/confirm" else "auth/phone/login/confirm"
        return sessions.signIn(api.post<Authentication>(path, body))
    }

    suspend fun requestDeletion(account: Account) {
        val body = buildJsonObject { put("confirmed", true) }
        sessions.send(account) {
            api.exchange("auth/account-deletion-requests", it, body.toString(), expectedStatus = 202)
        }
    }
}
