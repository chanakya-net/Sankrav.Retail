package com.sankrav.retail.features.shops

import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.selection.selectableGroup
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.input.KeyboardType
import com.sankrav.retail.R
import com.sankrav.retail.core.session.Shop
import com.sankrav.retail.core.ui.Action
import com.sankrav.retail.core.ui.ChoiceChips
import com.sankrav.retail.core.ui.Detail
import com.sankrav.retail.core.ui.FactList
import com.sankrav.retail.core.ui.Heading
import com.sankrav.retail.core.ui.Input
import com.sankrav.retail.core.ui.LocalBusy
import com.sankrav.retail.core.ui.Notice
import com.sankrav.retail.core.ui.Option
import com.sankrav.retail.core.ui.SegmentedChoice
import com.sankrav.retail.core.ui.Style
import com.sankrav.retail.core.ui.Tone
import com.sankrav.retail.theme.AdaptiveColumns
import com.sankrav.retail.theme.AdaptiveGrid
import com.sankrav.retail.theme.LocalBrand
import com.sankrav.retail.theme.MonogramBadge
import com.sankrav.retail.theme.Scale
import com.sankrav.retail.theme.SectionCard
import com.sankrav.retail.theme.StepProgressBar

@Composable
internal fun ShopScreen(
    state: ShopState,
    send: (ShopAction) -> Unit,
) {
    if (state.busyRefusal) Notice(R.string.sub_authority_busy, Tone.Warning)
    when (state.step) {
        ShopStep.Picker -> Picker(state.choices, send)
        ShopStep.Kind -> Kind(send)
        ShopStep.Lookup -> Lookup(state, send)
        ShopStep.Details -> Details(state.draft, send)
        ShopStep.Tax -> Tax(state.draft, send)
        ShopStep.Review -> Review(state.draft, send)
        ShopStep.Support, ShopStep.Reconcile -> Recovery(state.step, send)
    }
}

@Composable
private fun Picker(
    choices: List<Shop>,
    send: (ShopAction) -> Unit,
) {
    Heading(R.string.select_shop)
    AdaptiveGrid(columns = 2) {
        choices.forEach { shop ->
            ShopChoiceCard(shop) { send(ShopAction.Select(shop.shopId)) }
        }
    }
}

@Composable
private fun ShopChoiceCard(
    shop: Shop,
    onClick: () -> Unit,
) {
    val colors = LocalBrand.current
    Surface(
        modifier = Modifier.fillMaxWidth(),
        shape = Scale.card,
        color = colors.surface,
        contentColor = colors.ink,
        border = BorderStroke(Scale.stroke, colors.border),
    ) {
        Row(
            modifier =
                Modifier
                    .fillMaxWidth()
                    .clickable(enabled = !LocalBusy.current, onClick = onClick)
                    .heightIn(min = Scale.control)
                    .padding(Scale.field),
            verticalAlignment = Alignment.CenterVertically,
            horizontalArrangement = Arrangement.spacedBy(Scale.field),
        ) {
            MonogramBadge(shop.shopName)
            Column(modifier = Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(Scale.xs)) {
                Text(shop.shopName, style = MaterialTheme.typography.titleMedium, color = colors.ink)
                Text(shop.role, style = MaterialTheme.typography.bodySmall, color = colors.muted)
            }
            Icon(
                painter = painterResource(R.drawable.ic_chevron_right),
                contentDescription = null,
                modifier = Modifier.size(Scale.icon),
                tint = colors.muted,
            )
        }
    }
}

@Composable
private fun Kind(send: (ShopAction) -> Unit) {
    SectionCard {
        StepProgressBar(current = 0, total = 4)
        Heading(R.string.gst_question)
        AdaptiveColumns(
            first = { Action(R.string.gst_registered, tag = "registered") { send(ShopAction.Registered) } },
            second = { Action(R.string.gst_unregistered, Style.Secondary, tag = "unregistered") { send(ShopAction.Unregistered) } },
        )
    }
}

@Composable
private fun Lookup(
    state: ShopState,
    send: (ShopAction) -> Unit,
) {
    SectionCard {
        StepProgressBar(current = 1, total = 5)
        Heading(R.string.gstin)
        if (state.expired) Notice(R.string.gst_expired, Tone.Warning)
        Input(R.string.gstin, state.draft.gstin, tag = "gstin") { value ->
            val normalized = value.trim().uppercase()
            if (normalized != state.draft.gstin) send(ShopAction.Edit(ShopDraft(gstin = normalized)))
        }
        AdaptiveColumns(
            firstWeight = 0.56f,
            secondWeight = 0.44f,
            first = { Action(R.string.gst_lookup, submit = true) { send(ShopAction.Lookup) } },
            second = {
                Action(if (state.expired) R.string.gst_keep_manual else R.string.gst_manual, Style.Secondary) {
                    send(ShopAction.Manual)
                }
            },
        )
    }
}

@Composable
private fun Details(
    draft: ShopDraft,
    send: (ShopAction) -> Unit,
) {
    val total = if (draft.registered) 5 else 4
    val stepIndex = if (draft.registered) 2 else 1
    SectionCard {
        StepProgressBar(current = stepIndex, total = total)
        Heading(R.string.first_shop)
        if (draft.lookupId != null) {
            if (draft.status.equals("Active", ignoreCase = true)) {
                Notice(R.string.gst_fetched, Tone.Success)
            } else {
                Notice(R.string.gst_check_status, Tone.Warning)
            }
            draft.status?.let { Detail(R.string.gst_status, it) }
            Text(stringResource(R.string.review_shop), style = MaterialTheme.typography.bodyMedium, color = LocalBrand.current.ink2)
        }
        AdaptiveColumns(
            firstWeight = 0.62f,
            secondWeight = 0.38f,
            first = { Input(R.string.shop_name, draft.name, tag = "shop-name") { send(ShopAction.Edit(draft.copy(name = it))) } },
            second = {
                Input(R.string.pincode, draft.pincode, KeyboardType.Number, tag = "pincode") {
                    send(ShopAction.Edit(draft.copy(pincode = it)))
                }
            },
        )
        Input(R.string.address, draft.address, tag = "address") { send(ShopAction.Edit(draft.copy(address = it))) }
        AdaptiveColumns(
            first = { Input(R.string.city, draft.city, tag = "city") { send(ShopAction.Edit(draft.copy(city = it))) } },
            second = { StateOrGstDetails(draft, send) },
        )
        AdaptiveColumns(
            first = { Input(R.string.contact, draft.contact) { send(ShopAction.Edit(draft.copy(contact = it))) } },
            second = {
                Input(R.string.mobile_number, draft.mobile, KeyboardType.Phone) {
                    send(ShopAction.Edit(draft.copy(mobile = it)))
                }
            },
        )
        Action(R.string.next, tag = "details-next") { send(ShopAction.Next) }
    }
}

@Composable
private fun StateOrGstDetails(
    draft: ShopDraft,
    send: (ShopAction) -> Unit,
) {
    if (draft.registered) {
        FactList(listOf(R.string.gstin to draft.gstin, R.string.gst_state to stateName(draft.stateCode)))
    } else {
        StatePicker(draft.stateCode) { code ->
            send(ShopAction.Edit(draft.copy(stateCode = code, state = gstStates.getValue(code))))
        }
    }
}

private fun stateName(code: String): String = gstStates[code]?.let { "$it ($code)" }.orEmpty()

@Composable
private fun StatePicker(
    code: String,
    select: (String) -> Unit,
) {
    val colors = LocalBrand.current
    var open by rememberSaveable { mutableStateOf(false) }
    Text(stringResource(R.string.gst_state), style = MaterialTheme.typography.labelLarge, color = colors.ink2)
    OutlinedButton(
        onClick = { open = !open },
        modifier = Modifier.fillMaxWidth().heightIn(min = Scale.control).testTag("state-picker"),
        enabled = !LocalBusy.current,
        shape = Scale.corner,
        border = BorderStroke(Scale.stroke, colors.borderStrong),
    ) {
        Text(
            text = if (code.isEmpty()) stringResource(R.string.state) else stateName(code),
            modifier = Modifier.weight(1f),
            color = colors.ink,
        )
        Icon(
            painter = painterResource(R.drawable.ic_chevron_right),
            contentDescription = null,
            modifier = Modifier.size(Scale.icon),
            tint = colors.muted,
        )
    }
    if (open) {
        Column(Modifier.selectableGroup(), verticalArrangement = Arrangement.spacedBy(Scale.sm)) {
            gstStates.keys.forEach { value ->
                Option(stateName(value), code == value) {
                    select(value)
                    open = false
                }
            }
        }
    }
}

@Composable
private fun Tax(
    draft: ShopDraft,
    send: (ShopAction) -> Unit,
) {
    val total = if (draft.registered) 5 else 4
    val stepIndex = if (draft.registered) 3 else 2
    SectionCard {
        StepProgressBar(current = stepIndex, total = total)
        Heading(R.string.gst_regime)
        if (draft.registered) {
            RegisteredTaxOptions(draft, send)
        } else {
            Notice(R.string.gst_unregistered, Tone.Info)
        }
        Input(R.string.legal_name, draft.legalName) { send(ShopAction.Edit(draft.copy(legalName = it))) }
        AdaptiveColumns(
            first = { Input(R.string.series, draft.series) { send(ShopAction.Edit(draft.copy(series = it))) } },
            second = { Input(R.string.credit_series, draft.creditSeries) { send(ShopAction.Edit(draft.copy(creditSeries = it))) } },
        )
        Action(R.string.next, tag = "tax-next") { send(ShopAction.Next) }
    }
}

@Composable
private fun RegisteredTaxOptions(
    draft: ShopDraft,
    send: (ShopAction) -> Unit,
) {
    val regimes = listOf(Regime.Regular, Regime.Composition)
    SegmentedChoice(
        options = regimes.map { stringResource(it.label) },
        selectedIndex = regimes.indexOf(draft.regime),
    ) { index ->
        send(ShopAction.Edit(draft.copy(regime = regimes[index], eInvoice = null)))
    }
    if (draft.regime == Regime.Regular) {
        val statuses = EInvoice.entries
        Text(stringResource(R.string.einvoice), style = MaterialTheme.typography.labelLarge, color = LocalBrand.current.ink2)
        ChoiceChips(
            options = statuses.map { stringResource(it.label) },
            selectedIndex = statuses.indexOf(draft.eInvoice),
        ) { index ->
            send(ShopAction.Edit(draft.copy(eInvoice = statuses[index])))
        }
        if (draft.eInvoice == EInvoice.Required) Notice(R.string.einvoice_warning, Tone.Warning)
    }
}

@Composable
private fun Review(
    draft: ShopDraft,
    send: (ShopAction) -> Unit,
) {
    val total = if (draft.registered) 5 else 4
    StepProgressBar(current = total - 1, total = total)
    Heading(R.string.gst_review)
    val identity =
        listOf(
            R.string.shop_name to draft.name,
            R.string.address to draft.address,
            R.string.city to draft.city,
            R.string.gst_state to stateName(draft.stateCode),
            R.string.pincode to draft.pincode,
            R.string.contact to draft.contact,
            R.string.mobile_number to draft.mobile,
        )
    val tax =
        buildList {
            add(R.string.gstin to draft.gstin)
            add(R.string.legal_name to draft.legalName)
            draft.regime?.let { add(R.string.gst_regime to stringResource(it.label)) }
            draft.eInvoice?.let { add(R.string.einvoice to stringResource(it.label)) }
            add(R.string.series to draft.series)
            add(R.string.credit_series to draft.creditSeries)
        }
    if (tax.any { it.second.isNotBlank() }) {
        AdaptiveColumns(
            first = { SectionCard(title = R.string.shop_setup) { FactList(identity) } },
            second = { SectionCard(title = R.string.gst_regime) { FactList(tax) } },
        )
    } else {
        SectionCard(title = R.string.shop_setup) { FactList(identity) }
    }
    AdaptiveColumns(
        firstWeight = 0.36f,
        secondWeight = 0.64f,
        first = { Action(R.string.edit, Style.Outlined) { send(ShopAction.EditDetails) } },
        second = { Action(R.string.create_shop, tag = "create-shop", submit = true) { send(ShopAction.Submit) } },
    )
}

@Composable
private fun Recovery(
    step: ShopStep,
    send: (ShopAction) -> Unit,
) {
    SectionCard {
        Heading(step.title)
        if (step == ShopStep.Reconcile) Notice(R.string.shop_recovery, Tone.Warning)
        Action(R.string.refresh, submit = true) { send(ShopAction.Refresh) }
    }
}
