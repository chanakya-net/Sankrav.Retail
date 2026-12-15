package com.sankrav.retail.features.auth

import com.sankrav.retail.R
import java.time.Instant

internal enum class AuthStep(
    val title: Int,
) {
    Login(R.string.login_title),
    Register(R.string.register_account),
    VerifyEmail(R.string.check_inbox),
    Forgot(R.string.reset_password),
    ResetSent(R.string.check_inbox),
    PhoneLogin(R.string.phone_sign_in_title),
    PhoneRegister(R.string.phone_signup),
    VerifyLogin(R.string.enter_code),
    VerifyRegister(R.string.finish_signup),
    ;

    val isVerification: Boolean
        get() = this != Login && this != Register && this != Forgot
}

internal data class Challenge(
    val id: String,
    val maskedDestination: String,
    val resendAllowedAt: Instant,
    val expiresAt: Instant,
)

internal data class AuthState(
    val step: AuthStep = AuthStep.Login,
    val identifier: String = "",
    val password: String = "",
    val phone: String = "",
    val firstName: String = "",
    val lastName: String = "",
    val code: String = "",
    val challenge: Challenge? = null,
    val visiblePassword: Boolean = false,
) {
    override fun toString() = "AuthState($step)"

    val maskedEmail: String
        get() {
            val parts = identifier.trim().split('@')
            if (parts.size != 2 || parts.any { it.isBlank() }) return ""
            val name = parts.first()
            return name.substring(0, name.offsetByCodePoints(0, 1)) + "•••@" + parts.last()
        }

    fun open(page: AuthStep) =
        AuthState(
            step = page,
            identifier = identifier,
            phone = phone,
            firstName = firstName,
            lastName = lastName,
        )

    fun previous(): AuthState =
        open(
            when (step) {
                AuthStep.VerifyEmail -> AuthStep.Register
                AuthStep.ResetSent -> AuthStep.Forgot
                AuthStep.VerifyLogin -> AuthStep.PhoneLogin
                AuthStep.VerifyRegister -> AuthStep.PhoneRegister
                AuthStep.PhoneRegister -> AuthStep.Register
                AuthStep.Login, AuthStep.Register, AuthStep.PhoneLogin, AuthStep.Forgot -> AuthStep.Login
            },
        )
}

internal sealed interface AuthAction {
    class Edit(
        val value: AuthState,
    ) : AuthAction

    class Navigate(
        val step: AuthStep,
    ) : AuthAction

    data object CheckPhone : AuthAction

    data object Submit : AuthAction

    data object Resend : AuthAction
}
