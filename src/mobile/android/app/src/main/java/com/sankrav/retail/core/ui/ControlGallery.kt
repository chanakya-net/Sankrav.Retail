package com.sankrav.retail.core.ui

import android.content.res.Configuration
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Surface
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.tooling.preview.Preview
import com.sankrav.retail.R
import com.sankrav.retail.theme.LocalBrand
import com.sankrav.retail.theme.RetailTheme
import com.sankrav.retail.theme.Scale
import com.sankrav.retail.theme.SectionCard

@Composable
internal fun ControlGallery() {
    Surface(color = LocalBrand.current.bg) {
        Column(
            modifier = Modifier.verticalScroll(rememberScrollState()).padding(Scale.gutter),
            verticalArrangement = Arrangement.spacedBy(Scale.field),
        ) {
            SectionCard {
                Heading(R.string.login_title)
                Input(R.string.identifier, "") {}
                PasswordInput(R.string.password, "", masked = true, onToggle = {}) {}
                SegmentedChoice(
                    options = listOf(stringResource(R.string.system), stringResource(R.string.dark), stringResource(R.string.light)),
                    selectedIndex = 0,
                ) {}
                Confirm(R.string.trial_accept, false) {}
                Action(R.string.login) {}
                Action(R.string.signup, Style.Secondary) {}
                Action(R.string.cancel, Style.Outlined) {}
            }
            SectionCard {
                Notice(R.string.trial_applied, Tone.Success)
                Notice(R.string.trial_pending)
                Notice(R.string.offline_not_ready, Tone.Warning)
                Notice(R.string.invalid_credentials, Tone.Error)
            }
        }
    }
}

@Preview(widthDp = 360, heightDp = 844)
@Preview(widthDp = 930, heightDp = 730, uiMode = Configuration.UI_MODE_NIGHT_YES)
@Preview(widthDp = 320, heightDp = 640, locale = "ml-rIN", fontScale = 2f)
@Composable
private fun GalleryPreview() {
    RetailTheme { ControlGallery() }
}
