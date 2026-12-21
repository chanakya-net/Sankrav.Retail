package com.sankrav.retail.features.auth

import androidx.compose.foundation.Image
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.WindowInsets
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.material3.TopAppBar
import androidx.compose.material3.TopAppBarDefaults
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import com.sankrav.retail.R
import com.sankrav.retail.RetailEvents
import com.sankrav.retail.RetailState
import com.sankrav.retail.ShellAction
import com.sankrav.retail.core.ui.Notice
import com.sankrav.retail.core.ui.Tone
import com.sankrav.retail.theme.LocalBrand
import com.sankrav.retail.theme.Scale

@Composable
internal fun EntryScreen(
    compact: Boolean,
    state: RetailState,
    events: RetailEvents,
    content: @Composable () -> Unit,
) {
    Column(Modifier.fillMaxSize(), horizontalAlignment = Alignment.CenterHorizontally) {
        TopAppBar(
            title = {},
            windowInsets = WindowInsets(0),
            colors = TopAppBarDefaults.topAppBarColors(containerColor = LocalBrand.current.bg),
            actions = {
                IconButton(
                    onClick = { events.shell(ShellAction.Settings) },
                    enabled = !state.busy,
                    modifier = Modifier.size(Scale.target).testTag("preferences"),
                ) {
                    Icon(painterResource(R.drawable.preferences), stringResource(R.string.appearance))
                }
            },
        )
        if (state.busy) LinearProgressIndicator(Modifier.fillMaxWidth())
        Column(
            modifier =
                Modifier
                    .widthIn(max = Scale.form)
                    .fillMaxWidth()
                    .verticalScroll(rememberScrollState())
                    .padding(Scale.section),
            verticalArrangement = Arrangement.spacedBy(Scale.gap),
        ) {
            if (compact) {
                Image(painterResource(R.drawable.brand_symbol), null, Modifier.size(Scale.control))
            }
            Text(
                stringResource(if (compact) R.string.login_title else R.string.login),
                modifier = Modifier.semantics { heading() },
                style = MaterialTheme.typography.headlineMedium,
                color = LocalBrand.current.ink,
            )
            state.problem?.let { Notice(it.messageId, Tone.Error) }
            content()
        }
    }
}
