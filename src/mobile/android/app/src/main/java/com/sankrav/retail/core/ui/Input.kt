package com.sankrav.retail.core.ui

import androidx.annotation.StringRes
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.text.input.TextFieldLineLimits
import androidx.compose.foundation.text.input.TextFieldState
import androidx.compose.foundation.text.input.TextObfuscationMode
import androidx.compose.material3.FilledTonalIconButton
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButtonDefaults
import androidx.compose.material3.OutlinedSecureTextField
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.OutlinedTextFieldDefaults
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberUpdatedState
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.runtime.snapshotFlow
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.focus.FocusRequester
import androidx.compose.ui.focus.focusRequester
import androidx.compose.ui.focus.onFocusChanged
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.TextRange
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardType
import com.sankrav.retail.R
import com.sankrav.retail.theme.LocalBrand
import com.sankrav.retail.theme.Scale

private class InputBinding(
    val state: TextFieldState,
    val modifier: Modifier,
)

@Composable
private fun rememberInputBinding(
    caption: String,
    text: String,
    tag: String?,
    change: (String) -> Unit,
): InputBinding {
    val focus = remember { FocusRequester() }
    // Persist only focus and selection. Passwords and one-time codes never enter the saved instance state.
    var start by rememberSaveable { mutableIntStateOf(text.length) }
    var end by rememberSaveable { mutableIntStateOf(text.length) }
    var wasFocused by rememberSaveable { mutableIntStateOf(0) }
    val restoreFocus = remember { wasFocused != 0 }
    val selection = TextRange(start.coerceIn(0, text.length), end.coerceIn(0, text.length))
    val identifier = if (tag == null) Modifier else Modifier.testTag(tag)
    LaunchedEffect(focus) {
        if (restoreFocus) focus.requestFocus()
    }
    val input = remember { TextFieldState(text, selection) }
    val onChange by rememberUpdatedState(change)
    val currentText by rememberUpdatedState(text)
    LaunchedEffect(input) {
        snapshotFlow { input.text.toString() to input.selection }.collect { (value, cursor) ->
            start = cursor.start
            end = cursor.end
            if (value != currentText) onChange(value)
        }
    }
    val modifier =
        identifier
            .heightIn(min = Scale.control)
            .focusRequester(focus)
            .onFocusChanged { wasFocused = if (it.isFocused) 1 else 0 }
            .semantics { contentDescription = caption }
    return InputBinding(input, modifier)
}

@Composable
private fun fieldColors() =
    with(LocalBrand.current) {
        OutlinedTextFieldDefaults.colors(
            focusedBorderColor = primary,
            unfocusedBorderColor = borderStrong,
            focusedLabelColor = primaryInk,
            unfocusedLabelColor = muted,
            focusedContainerColor = surface,
            unfocusedContainerColor = surface,
            cursorColor = primary,
        )
    }

@Composable
internal fun Input(
    @StringRes label: Int,
    text: String,
    kind: KeyboardType = KeyboardType.Text,
    tag: String? = null,
    masked: Boolean = false,
    change: (String) -> Unit,
) {
    val caption = stringResource(label)
    val binding = rememberInputBinding(caption, text, tag, change)
    val colors = fieldColors()
    if (kind == KeyboardType.Password || kind == KeyboardType.NumberPassword) {
        OutlinedSecureTextField(
            state = binding.state,
            modifier = binding.modifier.fillMaxWidth(),
            enabled = !LocalBusy.current,
            label = { Text(caption, modifier = Modifier.clearAndSetSemantics {}) },
            textObfuscationMode = if (masked) TextObfuscationMode.Hidden else TextObfuscationMode.Visible,
            shape = Scale.corner,
            colors = colors,
            keyboardOptions = KeyboardOptions(keyboardType = kind, autoCorrectEnabled = false, imeAction = ImeAction.Done),
        )
    } else {
        OutlinedTextField(
            state = binding.state,
            modifier = binding.modifier.fillMaxWidth(),
            enabled = !LocalBusy.current,
            label = { Text(caption, modifier = Modifier.clearAndSetSemantics {}) },
            shape = Scale.corner,
            colors = colors,
            lineLimits = TextFieldLineLimits.SingleLine,
            keyboardOptions = KeyboardOptions(keyboardType = kind, imeAction = ImeAction.Next),
        )
    }
}

@Composable
internal fun PrefixedInput(
    @StringRes label: Int,
    text: String,
    prefix: String,
    kind: KeyboardType = KeyboardType.Decimal,
    tag: String? = null,
    change: (String) -> Unit,
) {
    val caption = stringResource(label)
    val binding = rememberInputBinding(caption, text, tag, change)
    val muted = LocalBrand.current.muted
    OutlinedTextField(
        state = binding.state,
        modifier = binding.modifier.fillMaxWidth(),
        enabled = !LocalBusy.current,
        label = { Text(caption, modifier = Modifier.clearAndSetSemantics {}) },
        prefix = { Text(prefix, color = muted) },
        shape = Scale.corner,
        colors = fieldColors(),
        lineLimits = TextFieldLineLimits.SingleLine,
        keyboardOptions = KeyboardOptions(keyboardType = kind, imeAction = ImeAction.Next),
    )
}

@Composable
internal fun PasswordInput(
    @StringRes label: Int,
    text: String,
    masked: Boolean,
    tag: String? = null,
    onToggle: () -> Unit,
    change: (String) -> Unit,
) {
    val caption = stringResource(label)
    val binding = rememberInputBinding(caption, text, tag, change)
    val colors = LocalBrand.current
    val toggleLabel = stringResource(if (masked) R.string.show_password else R.string.hide_password)
    Row(
        modifier = Modifier.fillMaxWidth(),
        horizontalArrangement = Arrangement.spacedBy(Scale.sm),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        OutlinedSecureTextField(
            state = binding.state,
            modifier = binding.modifier.weight(1f),
            enabled = !LocalBusy.current,
            label = { Text(caption, modifier = Modifier.clearAndSetSemantics {}) },
            textObfuscationMode = if (masked) TextObfuscationMode.Hidden else TextObfuscationMode.Visible,
            shape = Scale.corner,
            colors = fieldColors(),
            keyboardOptions =
                KeyboardOptions(
                    keyboardType = KeyboardType.Password,
                    autoCorrectEnabled = false,
                    imeAction = ImeAction.Done,
                ),
        )
        FilledTonalIconButton(
            onClick = onToggle,
            enabled = !LocalBusy.current,
            modifier = Modifier.size(Scale.control),
            shape = Scale.corner,
            colors =
                IconButtonDefaults.filledTonalIconButtonColors(
                    containerColor = colors.surface2,
                    contentColor = colors.ink,
                ),
        ) {
            Icon(
                painter = painterResource(if (masked) R.drawable.ic_visibility else R.drawable.ic_visibility_off),
                contentDescription = toggleLabel,
            )
        }
    }
}
