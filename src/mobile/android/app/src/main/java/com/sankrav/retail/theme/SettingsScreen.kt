package com.sankrav.retail.theme

import android.app.LocaleConfig
import android.app.LocaleManager
import android.os.LocaleList
import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.isSystemInDarkTheme
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.selection.selectableGroup
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.RadioButton
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.produceState
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalConfiguration
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.Role
import com.sankrav.retail.R
import com.sankrav.retail.core.ui.Action
import com.sankrav.retail.core.ui.LocalBusy
import com.sankrav.retail.core.ui.Option
import com.sankrav.retail.core.ui.SegmentedChoice
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext

@Composable
internal fun SettingsScreen(
    appearance: Appearance,
    update: (Appearance) -> Unit,
) {
    val app = LocalContext.current
    val locales by produceState(LocaleList.getEmptyLocaleList(), app) {
        value = withContext(Dispatchers.IO) { LocaleConfig(app).supportedLocales ?: LocaleList.getEmptyLocaleList() }
    }
    val current = LocalConfiguration.current.locales[0]
    val dark =
        when (appearance.mode) {
            Brightness.System -> isSystemInDarkTheme()
            Brightness.Light -> false
            Brightness.Dark -> true
        }
    AdaptiveColumns(
        first = { AppearanceCard(appearance, dark, update) },
        second = {
            SectionCard(title = R.string.language) {
                Column(Modifier.selectableGroup(), verticalArrangement = Arrangement.spacedBy(Scale.sm)) {
                    repeat(locales.size()) { index ->
                        val locale = locales[index]
                        Option(locale.getDisplayLanguage(locale), current.language == locale.language) {
                            app.getSystemService(LocaleManager::class.java).applicationLocales = LocaleList(locale)
                        }
                    }
                }
            }
        },
    )
    FontLicense()
}

@Composable
private fun AppearanceCard(
    appearance: Appearance,
    dark: Boolean,
    update: (Appearance) -> Unit,
) {
    val colors = LocalBrand.current
    val modes = Brightness.entries
    SectionCard(title = R.string.appearance) {
        Text(stringResource(R.string.theme), style = MaterialTheme.typography.labelLarge, color = colors.ink2)
        SegmentedChoice(
            options = modes.map { stringResource(it.label) },
            selectedIndex = modes.indexOf(appearance.mode).coerceAtLeast(0),
            onSelect = { index -> update(appearance.copy(mode = modes[index])) },
        )
        Text(stringResource(R.string.palette), style = MaterialTheme.typography.labelLarge, color = colors.ink2)
        Column(Modifier.selectableGroup(), verticalArrangement = Arrangement.spacedBy(Scale.sm)) {
            WebTokens.palettes.forEach { (id, name) ->
                val preview = WebTokens.resolve(id, dark)
                PaletteOption(
                    name = name,
                    preview = preview,
                    selected = appearance.palette == id,
                ) { update(appearance.copy(palette = id)) }
            }
        }
    }
}

@Composable
private fun PaletteOption(
    name: String,
    preview: WebColors,
    selected: Boolean,
    onClick: () -> Unit,
) {
    val colors = LocalBrand.current
    Surface(
        modifier = Modifier.fillMaxWidth(),
        shape = Scale.corner,
        color = if (selected) colors.primarySoft else colors.surface,
        contentColor = if (selected) colors.primaryInk else colors.ink,
        border = BorderStroke(if (selected) Scale.strokeStrong else Scale.stroke, if (selected) colors.primary else colors.border),
    ) {
        Row(
            modifier =
                Modifier
                    .fillMaxWidth()
                    .selectable(selected, !LocalBusy.current, Role.RadioButton, onClick = onClick)
                    .heightIn(min = Scale.control)
                    .padding(horizontal = Scale.field, vertical = Scale.sm),
            verticalAlignment = Alignment.CenterVertically,
            horizontalArrangement = Arrangement.spacedBy(Scale.field),
        ) {
            RadioButton(selected, onClick = null)
            Text(
                text = name,
                modifier = Modifier.weight(1f),
                style = MaterialTheme.typography.bodyLarge,
                color = if (selected) colors.primaryInk else colors.ink,
            )
            ColorSwatch(primary = preview.primary, surface = preview.bg)
        }
    }
}

@Composable
private fun FontLicense() {
    val resources = androidx.compose.ui.platform.LocalResources.current
    val colors = LocalBrand.current
    var visible by rememberSaveable { mutableStateOf(false) }
    SectionCard {
        if (visible) {
            val license by produceState("", resources) {
                value =
                    withContext(Dispatchers.IO) {
                        resources
                            .openRawResource(R.raw.font_license)
                            .bufferedReader()
                            .use { it.readText() }
                    }
            }
            Text(license, style = MaterialTheme.typography.bodySmall, color = colors.ink2)
            Action(R.string.close) { visible = false }
        } else {
            OutlinedButton(
                onClick = { visible = true },
                modifier = Modifier.fillMaxWidth().heightIn(min = Scale.target),
                shape = Scale.pill,
                border = BorderStroke(Scale.stroke, colors.borderStrong),
            ) {
                val names = "${WebTokens.fontDisplay} · ${WebTokens.fontBody} · SIL OFL"
                Text(names, modifier = Modifier.weight(1f), color = colors.ink)
                Icon(
                    painter = painterResource(R.drawable.ic_chevron_right),
                    contentDescription = null,
                    modifier = Modifier.size(Scale.icon),
                    tint = colors.muted,
                )
            }
        }
    }
}
