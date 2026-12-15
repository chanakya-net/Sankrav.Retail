package com.sankrav.retail.features.auth

import androidx.annotation.StringRes
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalConfiguration
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.input.KeyboardType
import com.sankrav.retail.R
import com.sankrav.retail.core.ui.Action
import com.sankrav.retail.core.ui.Input
import com.sankrav.retail.core.ui.LocalBusy
import com.sankrav.retail.core.ui.Notice
import com.sankrav.retail.core.ui.PasswordInput
import com.sankrav.retail.core.ui.Style
import com.sankrav.retail.core.ui.Tone
import com.sankrav.retail.theme.LocalBrand
import com.sankrav.retail.theme.Scale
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
        AuthStep.Login -> Login(state, available, send)
        AuthStep.Register, AuthStep.Forgot -> Email(state, available, send)
        AuthStep.VerifyEmail, AuthStep.ResetSent -> Inbox(state, send)
        AuthStep.PhoneLogin, AuthStep.PhoneRegister -> Phone(state, send)
        AuthStep.VerifyLogin, AuthStep.VerifyRegister -> Verify(state, send)
    }
}

@Composable
private fun Login(
    form: AuthState,
    available: Boolean,
    send: (AuthAction) -> Unit,
) {
    Input(R.string.identifier, form.identifier, KeyboardType.Email, tag = "identifier") {
        send(AuthAction.Edit(form.copy(identifier = it)))
    }
    PasswordInput(
        label = R.string.password,
        text = form.password,
        masked = !form.visiblePassword,
        tag = "password",
        onToggle = { send(AuthAction.Edit(form.copy(visiblePassword = !form.visiblePassword))) },
    ) {
        send(AuthAction.Edit(form.copy(password = it)))
    }
    Action(R.string.login, tag = "sign-in", submit = true) { send(AuthAction.Submit) }
    if (available) {
        Action(R.string.phone_login, Style.Link) { send(AuthAction.Navigate(AuthStep.PhoneLogin)) }
    }
    Action(R.string.signup, Style.Outlined, tag = "register") { send(AuthAction.Navigate(AuthStep.Register)) }
    Action(R.string.forgot_password, Style.Link, tag = "forgot") { send(AuthAction.Navigate(AuthStep.Forgot)) }
}

@Composable
private fun Email(
    form: AuthState,
    available: Boolean,
    send: (AuthAction) -> Unit,
) {
    val register = form.step == AuthStep.Register
    Text(
        text = stringResource(if (register) R.string.email_description else R.string.reset_description),
        style = MaterialTheme.typography.bodyLarge,
        color = LocalBrand.current.ink2,
    )
    Input(R.string.email, form.identifier, KeyboardType.Email, tag = "email") {
        send(AuthAction.Edit(form.copy(identifier = it)))
    }
    Action(if (register) R.string.verify_email else R.string.send_reset, submit = true) { send(AuthAction.Submit) }
    if (register && available) {
        Action(R.string.phone_signup, Style.Link) { send(AuthAction.Navigate(AuthStep.PhoneRegister)) }
    }
}

@Composable
private fun DestinationRow(
    @StringRes label: Int,
    destination: String,
    onEdit: () -> Unit,
) {
    FlowRow(
        modifier = Modifier.fillMaxWidth(),
        horizontalArrangement = Arrangement.SpaceBetween,
        itemVerticalAlignment = Alignment.CenterVertically,
    ) {
        Column(verticalArrangement = Arrangement.spacedBy(Scale.xs)) {
            Text(stringResource(label), style = MaterialTheme.typography.bodyMedium, color = LocalBrand.current.muted)
            Text(destination, style = MaterialTheme.typography.titleMedium, color = LocalBrand.current.ink)
        }
        TextButton(onClick = onEdit, enabled = !LocalBusy.current, modifier = Modifier.heightIn(min = Scale.target)) {
            Text(stringResource(R.string.edit), color = LocalBrand.current.primaryInk)
        }
    }
}

@Composable
private fun Inbox(
    state: AuthState,
    send: (AuthAction) -> Unit,
) {
    val reset = state.step == AuthStep.ResetSent
    DestinationRow(R.string.email, state.maskedEmail) {
        send(AuthAction.Navigate(if (reset) AuthStep.Forgot else AuthStep.Register))
    }
    Text(
        text = stringResource(if (reset) R.string.reset_sent else R.string.verification_sent),
        style = MaterialTheme.typography.bodyLarge,
        color = LocalBrand.current.ink,
    )
    Text(
        text = stringResource(R.string.browser_handoff),
        style = MaterialTheme.typography.bodyMedium,
        color = LocalBrand.current.ink2,
    )
    Action(R.string.back_to_login) { send(AuthAction.Navigate(AuthStep.Login)) }
    Action(if (reset) R.string.resend_reset else R.string.resend, Style.Outlined, submit = true) { send(AuthAction.Resend) }
}

@Composable
private fun Phone(
    state: AuthState,
    send: (AuthAction) -> Unit,
) {
    Text(stringResource(R.string.phone_hint), style = MaterialTheme.typography.bodyLarge, color = LocalBrand.current.ink2)
    Input(R.string.phone, state.phone, KeyboardType.Phone, tag = "phone") { send(AuthAction.Edit(state.copy(phone = it))) }
    Action(R.string.send_code, enabled = state.phone.isNotBlank(), submit = true) { send(AuthAction.Submit) }
    Action(R.string.back_to_login, Style.Link) { send(AuthAction.Navigate(AuthStep.Login)) }
}

@Composable
private fun Verify(
    state: AuthState,
    send: (AuthAction) -> Unit,
) {
    val challenge = state.challenge ?: return
    val registering = state.step == AuthStep.VerifyRegister
    DestinationRow(R.string.code_sent_to, challenge.maskedDestination) {
        send(AuthAction.Navigate(if (registering) AuthStep.PhoneRegister else AuthStep.PhoneLogin))
    }
    var now by remember(challenge) { mutableStateOf(Instant.now()) }
    LaunchedEffect(challenge) {
        while (now < challenge.expiresAt || now < challenge.resendAllowedAt) {
            val waiting = now < challenge.resendAllowedAt
            val target = if (waiting) challenge.resendAllowedAt else challenge.expiresAt
            val remaining = Duration.between(now, target).toMillis().coerceAtLeast(1)
            delay(if (waiting) remaining.coerceAtMost(1_000) else remaining)
            now = Instant.now()
        }
    }
    val expired = now >= challenge.expiresAt
    if (expired) {
        Notice(R.string.code_expired, Tone.Warning)
    } else {
        Input(R.string.code_label, state.code, KeyboardType.NumberPassword, tag = "verification-code", masked = true) {
            send(AuthAction.Edit(state.copy(code = it)))
        }
        if (registering) {
            Input(R.string.first_name, state.firstName) { send(AuthAction.Edit(state.copy(firstName = it))) }
            Input(R.string.last_name, state.lastName) { send(AuthAction.Edit(state.copy(lastName = it))) }
        }
        Action(if (registering) R.string.register_account else R.string.verify_code, submit = true) { send(AuthAction.Submit) }
    }
    ResendCode(challenge, now) { send(AuthAction.Resend) }
    Action(R.string.use_email, Style.Link) { send(AuthAction.Navigate(AuthStep.Login)) }
}

@Composable
private fun ResendCode(
    challenge: Challenge,
    now: Instant,
    onResend: () -> Unit,
) {
    if (now < challenge.resendAllowedAt) {
        val locale = LocalConfiguration.current.locales[0]
        val seconds = (Duration.between(now, challenge.resendAllowedAt).toMillis() + 999) / 1_000
        FlowRow(
            modifier = Modifier.fillMaxWidth(),
            horizontalArrangement = Arrangement.spacedBy(Scale.sm, Alignment.CenterHorizontally),
        ) {
            Text(stringResource(R.string.phone_resend_in), color = LocalBrand.current.muted, style = MaterialTheme.typography.bodyMedium)
            Text(String.format(locale, "%02d:%02d", seconds / 60, seconds % 60), style = MaterialTheme.typography.labelLarge)
        }
    } else {
        val style = if (now >= challenge.expiresAt) Style.Primary else Style.Outlined
        Action(R.string.resend_code, style, submit = true, onClick = onResend)
    }
}
