package com.sankrav.retail.features.auth

import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableLongStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.platform.LocalConfiguration
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.input.KeyboardType
import com.sankrav.retail.R
import com.sankrav.retail.core.ui.Action
import com.sankrav.retail.core.ui.Detail
import com.sankrav.retail.core.ui.Heading
import com.sankrav.retail.core.ui.Input
import com.sankrav.retail.core.ui.Notice
import com.sankrav.retail.core.ui.PasswordInput
import com.sankrav.retail.core.ui.Style
import com.sankrav.retail.core.ui.Tone
import com.sankrav.retail.theme.AdaptiveColumns
import com.sankrav.retail.theme.LocalBrand
import com.sankrav.retail.theme.SectionCard
import kotlinx.coroutines.delay
import java.time.Duration
import java.time.Instant

@Composable
internal fun AuthScreen(
    state: AuthState,
    available: Boolean,
    send: (AuthAction) -> Unit,
) {
    when (state.step) {
        AuthStep.Login -> Password(state, available, send)
        AuthStep.Register, AuthStep.Forgot -> Email(state, available, send)
        AuthStep.VerifyEmail, AuthStep.ResetSent -> Inbox(state, send)
        AuthStep.PhoneLogin, AuthStep.PhoneRegister -> Phone(state, send)
        AuthStep.VerifyLogin, AuthStep.VerifyRegister -> Verify(state, send)
    }
    if (state.step != AuthStep.Login) {
        val label = if (state.challenge == null) R.string.back_to_login else R.string.use_email
        Action(label, Style.Link) { send(AuthAction.Navigate(AuthStep.Login)) }
    }
}

@Composable
private fun Password(
    state: AuthState,
    available: Boolean,
    send: (AuthAction) -> Unit,
) {
    SectionCard {
        Heading(state.step.title)
        Input(R.string.identifier, state.identifier, KeyboardType.Email, tag = "identifier") {
            send(AuthAction.Edit(state.copy(identifier = it)))
        }
        PasswordInput(
            label = R.string.password,
            text = state.password,
            masked = !state.visiblePassword,
            tag = "password",
            onToggle = { send(AuthAction.Edit(state.copy(visiblePassword = !state.visiblePassword))) },
        ) {
            send(AuthAction.Edit(state.copy(password = it)))
        }
        Action(R.string.login, tag = "sign-in", submit = true) { send(AuthAction.Submit) }
        if (available) {
            Action(R.string.phone_login, Style.Outlined) { send(AuthAction.Navigate(AuthStep.PhoneLogin)) }
        }
    }
    AdaptiveColumns(
        first = { Action(R.string.signup, Style.Secondary, tag = "register") { send(AuthAction.Navigate(AuthStep.Register)) } },
        second = { Action(R.string.forgot_password, Style.Link, tag = "forgot") { send(AuthAction.Navigate(AuthStep.Forgot)) } },
    )
}

@Composable
private fun Email(
    state: AuthState,
    available: Boolean,
    send: (AuthAction) -> Unit,
) {
    val register = state.step == AuthStep.Register
    SectionCard {
        Heading(state.step.title)
        if (register) {
            Text(
                text = stringResource(R.string.email_description),
                style = MaterialTheme.typography.bodyMedium,
                color = LocalBrand.current.ink2,
            )
        }
        Input(R.string.email, state.identifier, KeyboardType.Email, tag = "email") {
            send(AuthAction.Edit(state.copy(identifier = it)))
        }
        Action(if (register) R.string.verify_email else R.string.send_reset, submit = true) { send(AuthAction.Submit) }
        if (register && available) {
            Action(R.string.phone_signup, Style.Secondary) { send(AuthAction.Navigate(AuthStep.PhoneRegister)) }
        }
    }
}

@Composable
private fun Inbox(
    state: AuthState,
    send: (AuthAction) -> Unit,
) {
    val reset = state.step == AuthStep.ResetSent
    SectionCard {
        Heading(state.step.title)
        Notice(if (reset) R.string.reset_sent else R.string.verification_sent, Tone.Success)
        Detail(R.string.email, state.identifier.trim())
        Text(
            text = stringResource(R.string.browser_handoff),
            style = MaterialTheme.typography.bodyMedium,
            color = LocalBrand.current.ink2,
        )
        Action(if (reset) R.string.send_reset else R.string.resend, Style.Secondary, submit = true) { send(AuthAction.Resend) }
    }
}

@Composable
private fun Phone(
    state: AuthState,
    send: (AuthAction) -> Unit,
) {
    SectionCard {
        Heading(state.step.title)
        Text(
            text = stringResource(R.string.phone_hint),
            style = MaterialTheme.typography.bodyMedium,
            color = LocalBrand.current.ink2,
        )
        Input(R.string.phone, state.phone, KeyboardType.Phone) { send(AuthAction.Edit(state.copy(phone = it))) }
        Action(R.string.send_code, submit = true) { send(AuthAction.Submit) }
    }
}

@Composable
private fun Verify(
    state: AuthState,
    send: (AuthAction) -> Unit,
) {
    val challenge = state.challenge ?: return
    SectionCard {
        Heading(state.step.title)
        Detail(R.string.phone, challenge.maskedDestination)
        Input(R.string.code_label, state.code, KeyboardType.NumberPassword, tag = "verification-code", masked = true) {
            send(AuthAction.Edit(state.copy(code = it)))
        }
        if (state.step == AuthStep.VerifyRegister) {
            AdaptiveColumns(
                first = { Input(R.string.first_name, state.firstName) { send(AuthAction.Edit(state.copy(firstName = it))) } },
                second = { Input(R.string.last_name, state.lastName) { send(AuthAction.Edit(state.copy(lastName = it))) } },
            )
        }
        Action(R.string.verify_code, submit = true) { send(AuthAction.Submit) }
        ResendCountdown(challenge) { send(AuthAction.Resend) }
    }
}

@Composable
private fun ResendCountdown(
    challenge: Challenge,
    onResend: () -> Unit,
) {
    var remaining by remember(challenge) { mutableLongStateOf(1) }
    LaunchedEffect(challenge) {
        while (remaining > 0) {
            remaining = Duration.between(Instant.now(), challenge.resendAllowedAt).toMillis().coerceAtLeast(0)
            delay(remaining.coerceAtMost(1_000))
        }
    }
    if (remaining > 0) {
        val locale = LocalConfiguration.current.locales[0]
        val seconds = (remaining + 999) / 1_000
        Detail(R.string.phone_resend_in, String.format(locale, "%02d:%02d", seconds / 60, seconds % 60))
    }
    Action(R.string.resend_code, Style.Secondary, enabled = remaining == 0L, submit = true, onClick = onResend)
}
