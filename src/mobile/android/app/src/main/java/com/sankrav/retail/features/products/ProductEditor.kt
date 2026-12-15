package com.sankrav.retail.features.products

import androidx.activity.compose.BackHandler
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.selection.toggleable
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.FilledTonalButton
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.Switch
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.key
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.focus.FocusRequester
import androidx.compose.ui.focus.focusRequester
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.input.KeyboardType
import com.sankrav.retail.R
import com.sankrav.retail.core.ui.Action
import com.sankrav.retail.core.ui.ChoiceChips
import com.sankrav.retail.core.ui.Detail
import com.sankrav.retail.core.ui.Heading
import com.sankrav.retail.core.ui.Input
import com.sankrav.retail.core.ui.LocalBusy
import com.sankrav.retail.core.ui.Notice
import com.sankrav.retail.core.ui.Tone
import com.sankrav.retail.theme.AdaptiveColumns
import com.sankrav.retail.theme.LocalBrand
import com.sankrav.retail.theme.Scale
import com.sankrav.retail.theme.SectionCard

@Composable
internal fun ProductEditor(
    state: ProductsState,
    send: (ProductAction) -> Unit,
) {
    val draft = state.edit?.draft ?: return
    val busy = state.saving || state.loading
    val colors = LocalBrand.current
    state.replacementBarcode?.let { BarcodeConfirmation(draft.barcode, it, send) }
    BackHandler { if (!state.saving) send(ProductAction.Cancel) }
    CompositionLocalProvider(LocalBusy provides busy) {
        Column(Modifier.fillMaxSize()) {
            Surface(color = colors.surface) {
                Row(Modifier.fillMaxWidth().padding(Scale.sm), verticalAlignment = Alignment.CenterVertically) {
                    IconButton(
                        enabled = !state.saving,
                        onClick = { send(ProductAction.Cancel) },
                        modifier = Modifier.testTag("product-back"),
                    ) {
                        Icon(painterResource(R.drawable.ic_arrow_back), stringResource(R.string.back))
                    }
                    Heading(R.string.product_add_new_product)
                }
            }
            HorizontalDivider(color = colors.border)
            if (busy) LinearProgressIndicator(Modifier.fillMaxWidth())
            Column(Modifier.weight(1f).verticalScroll(rememberScrollState()).padding(Scale.field)) {
                AdaptiveColumns(
                    first = { IdentityCard(state, draft, send) },
                    second = {
                        UnitCard(draft, send)
                        if (state.mode != null && state.mode != SalesMode.NoGst) TaxCard(draft, send)
                    },
                )
            }
            Surface(color = colors.surface) {
                Column(Modifier.padding(Scale.field), verticalArrangement = Arrangement.spacedBy(Scale.sm)) {
                    state.error?.let { Notice(it.messageId, Tone.Error) }
                    if (state.mode == null && !busy) {
                        Action(R.string.retry, enabled = !state.cooling) { send(ProductAction.Refresh) }
                    } else {
                        Action(R.string.product_save_product, enabled = !state.cooling, tag = "product-save", submit = true) {
                            send(ProductAction.Save)
                        }
                    }
                }
            }
        }
    }
}

@Composable
private fun IdentityCard(
    state: ProductsState,
    draft: ProductDraft,
    send: (ProductAction) -> Unit,
) {
    SectionCard {
        Input(R.string.product_name, draft.name, tag = "product-name") { send(ProductAction.Edit { d -> d.copy(name = it) }) }
        val barcode = remember { FocusRequester() }
        Column(Modifier.focusRequester(barcode), verticalArrangement = Arrangement.spacedBy(Scale.sm)) {
            key(state.barcodeRevision) {
                Input(R.string.product_barcode, draft.barcode, tag = "product-barcode") {
                    send(ProductAction.Edit { d -> d.copy(barcode = it) })
                }
            }
            BarcodeActions(
                enabled = !LocalBusy.current && !state.cooling && state.mode != null,
                send = send,
                manual = { barcode.requestFocus() },
            )
        }
        Input(R.string.product_description, draft.description, tag = "product-description") {
            send(ProductAction.Edit { d -> d.copy(description = it) })
        }
        Row(
            Modifier.fillMaxWidth().toggleable(draft.active, enabled = !LocalBusy.current, role = Role.Switch) { checked ->
                send(ProductAction.Edit { d -> d.copy(active = checked) })
            },
            verticalAlignment = Alignment.CenterVertically,
        ) {
            Text(stringResource(R.string.common_active), Modifier.weight(1f), style = MaterialTheme.typography.titleSmall)
            Switch(checked = draft.active, enabled = !LocalBusy.current, onCheckedChange = null)
        }
    }
}

@Composable
private fun BarcodeActions(
    enabled: Boolean,
    send: (ProductAction) -> Unit,
    manual: () -> Unit,
) {
    val generateLabel = stringResource(R.string.product_generate_barcode)
    FlowRow(
        modifier = Modifier.fillMaxWidth(),
        horizontalArrangement = Arrangement.spacedBy(Scale.gap, Alignment.CenterHorizontally),
        verticalArrangement = Arrangement.spacedBy(Scale.sm),
    ) {
        ScanButton(enabled = enabled, send = send, manual = manual)
        FilledTonalButton(
            enabled = enabled,
            onClick = { send(ProductAction.Generate) },
            modifier = Modifier.heightIn(min = Scale.control).testTag("product-generate").semantics { contentDescription = generateLabel },
            contentPadding = PaddingValues(horizontal = Scale.field, vertical = Scale.sm),
        ) {
            Icon(painterResource(R.drawable.ic_generate_barcode), null, Modifier.size(Scale.icon))
            Text(stringResource(R.string.product_generate_short), modifier = Modifier.padding(start = Scale.sm))
        }
    }
}

@Composable
private fun BarcodeConfirmation(
    current: String,
    code: String,
    send: (ProductAction) -> Unit,
) {
    val keep = { send(ProductAction.KeepBarcode) }
    AlertDialog(
        onDismissRequest = keep,
        title = { Text(stringResource(R.string.replace_barcode)) },
        text = {
            Column(Modifier.verticalScroll(rememberScrollState()), verticalArrangement = Arrangement.spacedBy(Scale.field)) {
                Detail(R.string.current_barcode, current)
                Detail(R.string.new_barcode, code)
            }
        },
        dismissButton = {
            TextButton(onClick = keep, modifier = Modifier.testTag("keep-barcode")) {
                Text(stringResource(R.string.keep_barcode))
            }
        },
        confirmButton = {
            TextButton(onClick = { send(ProductAction.ReplaceBarcode) }, modifier = Modifier.testTag("replace-barcode")) {
                Text(stringResource(R.string.replace_code))
            }
        },
    )
}

@Composable
private fun UnitCard(
    draft: ProductDraft,
    send: (ProductAction) -> Unit,
) {
    val units = listOf("PCS", "KG", "L", "PKT", "BOX")
    val levels = listOf(R.string.precision_0, R.string.precision_1, R.string.precision_2, R.string.precision_3)
    SectionCard {
        val selection = rememberSaveable { mutableIntStateOf(0) }
        key(selection.intValue) {
            Input(R.string.product_unit, draft.unit, tag = "product-unit") { send(ProductAction.Edit { d -> d.copy(unit = it) }) }
        }
        ChoiceChips(units, units.indexOf(draft.normalizedUnit)) {
            selection.intValue++
            send(ProductAction.Edit { d -> d.copy(unit = units[it]) })
        }
        val fixed = draft.fixedScale
        if (fixed == null) {
            Text(stringResource(R.string.product_scale), style = MaterialTheme.typography.labelLarge)
            ChoiceChips(levels.map { stringResource(it) }, draft.precision) { send(ProductAction.Edit { d -> d.copy(precision = it) }) }
        } else {
            Text(stringResource(levels[fixed]), style = MaterialTheme.typography.bodySmall, color = LocalBrand.current.muted)
        }
    }
}

@Composable
private fun TaxCard(
    draft: ProductDraft,
    send: (ProductAction) -> Unit,
) {
    SectionCard(title = R.string.supply_label) {
        ChoiceChips(Supply.entries.map { stringResource(it.label) }, draft.supply.ordinal) {
            send(ProductAction.Edit { d -> d.copy(supply = Supply.entries[it]) })
        }
        Input(R.string.product_hsn, draft.hsn, KeyboardType.Number, "product-hsn") {
            send(ProductAction.Edit { d -> d.copy(hsn = it) })
        }
        if (draft.supply == Supply.Taxable) {
            Input(R.string.product_tax_rate_percent, draft.rate, KeyboardType.Decimal, "product-rate") {
                send(ProductAction.Edit { d -> d.copy(rate = it) })
            }
        }
    }
}
