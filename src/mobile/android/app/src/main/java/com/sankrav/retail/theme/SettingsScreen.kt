package com.sankrav.retail.theme

import android.app.LocaleConfig
import android.app.LocaleManager
import android.os.LocaleList
import androidx.activity.compose.BackHandler
import androidx.annotation.StringRes
import androidx.compose.foundation.isSystemInDarkTheme
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.WindowInsets
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.selection.selectableGroup
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.ListItem
import androidx.compose.material3.ListItemDefaults
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.RadioButton
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.material3.TopAppBar
import androidx.compose.material3.TopAppBarDefaults
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.key
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.produceState
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalConfiguration
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.LocalResources
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.Role
import com.sankrav.retail.R
import com.sankrav.retail.core.ui.LocalBusy
import com.sankrav.retail.core.ui.SegmentedChoice
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext

private enum class PreferencePage(
    @StringRes val title: Int,
) {
    Appearance(R.string.appearance),
    Language(R.string.language),
    License(R.string.font_licenses),
}

@Composable
internal fun SettingsScreen(
    appearance: Appearance,
    update: (Appearance) -> Unit,
    dismiss: () -> Unit,
    deleteAccount: (() -> Unit)?,
) {
    var page by rememberSaveable { mutableStateOf(PreferencePage.Appearance) }
    val home = { page = PreferencePage.Appearance }
    BackHandler(page != PreferencePage.Appearance, home)
    val colors = LocalBrand.current
    Column(Modifier.fillMaxWidth(), horizontalAlignment = Alignment.CenterHorizontally) {
        TopAppBar(
            title = { Text(stringResource(page.title), style = MaterialTheme.typography.titleLarge) },
            navigationIcon = {
                if (page != PreferencePage.Appearance) {
                    IconButton(onClick = home) {
                        Icon(painterResource(R.drawable.ic_arrow_back), stringResource(R.string.back))
                    }
                }
            },
            actions = {
                TextButton(onClick = dismiss) { Text(stringResource(R.string.done), color = colors.primaryInk) }
            },
            colors = TopAppBarDefaults.topAppBarColors(containerColor = colors.bg, titleContentColor = colors.ink),
            windowInsets = WindowInsets(0),
        )
        HorizontalDivider(color = colors.border)
        key(page) {
            Column(
                modifier =
                    Modifier
                        .widthIn(max = Scale.form)
                        .fillMaxWidth()
                        .verticalScroll(rememberScrollState())
                        .padding(Scale.gap),
                verticalArrangement = Arrangement.spacedBy(Scale.field),
            ) {
                when (page) {
                    PreferencePage.Appearance -> AppearanceOptions(appearance, update, deleteAccount) { page = it }
                    PreferencePage.Language -> Languages()
                    PreferencePage.License -> FontLicense()
                }
            }
        }
    }
}

@Composable
private fun AppearanceOptions(
    appearance: Appearance,
    update: (Appearance) -> Unit,
    deleteAccount: (() -> Unit)?,
    open: (PreferencePage) -> Unit,
) {
    val colors = LocalBrand.current
    val language = LocalConfiguration.current.locales[0]
    val modes = listOf(Brightness.System, Brightness.Light, Brightness.Dark)
    val dark =
        when (appearance.mode) {
            Brightness.System -> isSystemInDarkTheme()
            Brightness.Light -> false
            Brightness.Dark -> true
        }
    Text(stringResource(R.string.theme), style = MaterialTheme.typography.titleSmall, color = colors.ink2)
    SegmentedChoice(modes.map { stringResource(it.label) }, modes.indexOf(appearance.mode)) { index ->
        update(appearance.copy(mode = modes[index]))
    }
    PreferenceLink(PreferencePage.Language, language.getDisplayLanguage(language), open)
    Text(stringResource(R.string.palette), style = MaterialTheme.typography.titleSmall, color = colors.ink2)
    Surface(shape = Scale.card, color = colors.surface) {
        Column(Modifier.selectableGroup()) {
            WebTokens.palettes.entries.forEachIndexed { index, (id, name) ->
                if (index > 0) HorizontalDivider(color = colors.border)
                val preview = WebTokens.resolve(id, dark)
                PreferenceOption(
                    title = if (id == "ib-default") stringResource(R.string.palette_default) else name,
                    selected = appearance.palette == id,
                    onClick = { update(appearance.copy(palette = id)) },
                ) { ColorSwatch(primary = preview.primary, surface = preview.bg) }
            }
        }
    }
    PreferenceLink(PreferencePage.License, "${WebTokens.fontDisplay} · ${WebTokens.fontBody} · SIL OFL", open)
    if (deleteAccount != null) {
        HorizontalDivider(Modifier.padding(top = Scale.sm), color = colors.border)
        Text(stringResource(R.string.settings_account), style = MaterialTheme.typography.titleSmall, color = colors.ink2)
        TextButton(onClick = deleteAccount, modifier = Modifier.heightIn(min = Scale.target)) {
            Text(stringResource(R.string.delete_account), color = colors.dangerFg)
        }
    }
}

@Composable
private fun PreferenceLink(
    page: PreferencePage,
    value: String,
    open: (PreferencePage) -> Unit,
) {
    val colors = LocalBrand.current
    Surface(shape = Scale.card, color = colors.surface) {
        ListItem(
            onClick = { open(page) },
            modifier = Modifier.testTag("settings-${page.name}"),
            supportingContent = { Text(value, color = colors.muted) },
            trailingContent = { Icon(painterResource(R.drawable.ic_chevron_right), null, Modifier.size(Scale.icon), colors.muted) },
            colors = ListItemDefaults.colors(containerColor = colors.surface),
        ) {
            Text(stringResource(page.title), color = colors.ink, style = MaterialTheme.typography.titleSmall)
        }
    }
}

@Composable
private fun PreferenceOption(
    title: String,
    selected: Boolean,
    onClick: () -> Unit,
    trailing: @Composable () -> Unit = {},
) {
    val colors = LocalBrand.current
    Row(
        modifier =
            Modifier
                .fillMaxWidth()
                .selectable(selected, !LocalBusy.current, Role.RadioButton, onClick = onClick)
                .heightIn(min = Scale.control)
                .padding(horizontal = Scale.gap, vertical = Scale.sm),
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.spacedBy(Scale.field),
    ) {
        RadioButton(selected, onClick = null)
        Text(title, modifier = Modifier.weight(1f), style = MaterialTheme.typography.bodyLarge, color = colors.ink)
        trailing()
    }
}

@Composable
private fun Languages() {
    val app = LocalContext.current
    val locales by produceState(emptyList<java.util.Locale>(), app) {
        value =
            withContext(Dispatchers.IO) {
                val supported = LocaleConfig(app).supportedLocales ?: LocaleList.getEmptyLocaleList()
                List(supported.size()) { supported[it] }.sortedBy { it.language }
            }
    }
    val current = LocalConfiguration.current.locales[0]
    val colors = LocalBrand.current
    Surface(shape = Scale.card, color = colors.surface) {
        Column(Modifier.selectableGroup()) {
            locales.forEachIndexed { index, locale ->
                if (index > 0) HorizontalDivider(color = colors.border)
                val selected = current.language == locale.language
                PreferenceOption(
                    title = locale.getDisplayLanguage(locale),
                    selected = selected,
                    onClick = { app.getSystemService(LocaleManager::class.java).applicationLocales = LocaleList(locale) },
                )
            }
        }
    }
}

@Composable
private fun FontLicense() {
    val resources = LocalResources.current
    val license by produceState("", resources) {
        value =
            withContext(Dispatchers.IO) {
                resources.openRawResource(R.raw.font_license).bufferedReader().use { it.readText() }
            }
    }
    Text(license, style = MaterialTheme.typography.bodyMedium, color = LocalBrand.current.ink2)
}
