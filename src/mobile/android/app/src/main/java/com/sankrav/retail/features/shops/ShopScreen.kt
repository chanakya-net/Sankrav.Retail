package com.sankrav.retail.features.shops

import androidx.annotation.DrawableRes
import androidx.annotation.StringRes
import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.selection.selectableGroup
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.Icon
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.material3.ListItem
import androidx.compose.material3.ListItemDefaults
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedButton
import androidx.compose.material3.OutlinedCard
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.rotate
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.selected
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.semantics.stateDescription
import androidx.compose.ui.text.input.KeyboardType
import com.sankrav.retail.R
import com.sankrav.retail.core.session.Shop
import com.sankrav.retail.core.ui.Action
import com.sankrav.retail.core.ui.Detail
import com.sankrav.retail.core.ui.FactList
import com.sankrav.retail.core.ui.Heading
import com.sankrav.retail.core.ui.Input
import com.sankrav.retail.core.ui.LocalBusy
import com.sankrav.retail.core.ui.Notice
import com.sankrav.retail.core.ui.Option
import com.sankrav.retail.core.ui.Style
import com.sankrav.retail.core.ui.Tone
import com.sankrav.retail.theme.AdaptiveColumns
import com.sankrav.retail.theme.AdaptiveGrid
import com.sankrav.retail.theme.LocalBrand
import com.sankrav.retail.theme.MonogramBadge
import com.sankrav.retail.theme.Scale
import com.sankrav.retail.theme.SectionCard

@Composable
internal fun ShopScreen(
    state: ShopState,
    send: (ShopAction) -> Unit,
    activeShopId: String?,
) {
    if (state.busyRefusal) Notice(R.string.sub_authority_busy, Tone.Warning)
    state.step.phase?.let { ShopProgress(it) }
    when (state.step) {
        ShopStep.Picker -> Picker(state.choices, activeShopId, send)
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
    activeShopId: String?,
    send: (ShopAction) -> Unit,
) {
    Heading(if (activeShopId == null) R.string.select_shop else R.string.switch_shop)
    AdaptiveGrid(columns = 2) {
        choices.forEach { shop ->
            ShopChoiceCard(shop, shop.shopId == activeShopId) { send(ShopAction.Select(shop.shopId)) }
        }
    }
}

@Composable
private fun ShopChoiceCard(
    shop: Shop,
    current: Boolean,
    onClick: () -> Unit,
) {
    val colors = LocalBrand.current
    val currentLabel = stringResource(R.string.current_shop)
    val role =
        when (shop.role) {
            "Owner" -> R.string.shop_role_owner
            "Manager" -> R.string.shop_role_manager
            else -> R.string.shop_role_staff
        }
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
                    .clickable(enabled = !LocalBusy.current && !current, onClick = onClick)
                    .semantics {
                        selected = current
                        if (current) stateDescription = currentLabel
                    }.heightIn(min = Scale.control)
                    .padding(Scale.field),
            verticalAlignment = Alignment.CenterVertically,
            horizontalArrangement = Arrangement.spacedBy(Scale.field),
        ) {
            MonogramBadge(shop.shopName)
            Column(modifier = Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(Scale.xs)) {
                Text(shop.shopName, style = MaterialTheme.typography.titleMedium, color = colors.ink)
                Text(stringResource(role), style = MaterialTheme.typography.bodyMedium, color = colors.muted)
                if (current) Text(currentLabel, style = MaterialTheme.typography.labelLarge, color = colors.primaryInk)
            }
            Icon(
                painter = painterResource(if (current) R.drawable.ic_check_circle else R.drawable.ic_chevron_right),
                contentDescription = null,
                modifier = Modifier.size(Scale.icon),
                tint = if (current) colors.primaryInk else colors.muted,
            )
        }
    }
}

@Composable
internal fun ShopOutline(current: ShopPhase) {
    val colors = LocalBrand.current
    ShopPhase.entries.forEach { phase ->
        Row(
            horizontalArrangement = Arrangement.spacedBy(Scale.sm),
            verticalAlignment = Alignment.CenterVertically,
            modifier = Modifier.semantics(mergeDescendants = true) { selected = phase == current },
        ) {
            if (phase < current) {
                Icon(painterResource(R.drawable.ic_check_circle), null, Modifier.size(Scale.icon), colors.success)
            } else {
                Text((phase.ordinal + 1).toString(), color = if (phase == current) colors.primaryInk else colors.muted)
            }
            Text(
                stringResource(phase.label),
                style = if (phase == current) MaterialTheme.typography.titleSmall else MaterialTheme.typography.bodyMedium,
                color = if (phase == current) colors.primaryInk else colors.muted,
            )
        }
    }
}

@Composable
private fun ShopProgress(phase: ShopPhase) {
    val colors = LocalBrand.current
    val label = stringResource(phase.label)
    LinearProgressIndicator(
        progress = { (phase.ordinal + 1f) / ShopPhase.entries.size },
        modifier = Modifier.fillMaxWidth().semantics { contentDescription = label },
        color = colors.primary,
        trackColor = colors.surface3,
    )
}

@Composable
private fun Kind(send: (ShopAction) -> Unit) {
    Heading(R.string.gst_question)
    RegistrationChoice(
        R.string.gst_registered,
        R.string.shop_registered_hint,
        R.drawable.ic_file_check,
        "registered",
    ) { send(ShopAction.Registered) }
    RegistrationChoice(
        R.string.gst_unregistered,
        R.string.shop_unregistered_hint,
        R.drawable.ic_clipboard_list,
        "unregistered",
    ) { send(ShopAction.Unregistered) }
}

@Composable
private fun RegistrationChoice(
    @StringRes title: Int,
    @StringRes hint: Int,
    @DrawableRes icon: Int,
    tag: String,
    onClick: () -> Unit,
) {
    val colors = LocalBrand.current
    OutlinedCard(
        onClick = onClick,
        modifier = Modifier.fillMaxWidth().testTag(tag),
        enabled = !LocalBusy.current,
        shape = Scale.card,
        border = BorderStroke(Scale.stroke, colors.border),
    ) {
        ListItem(
            leadingContent = { Icon(painterResource(icon), null, tint = colors.primaryInk) },
            supportingContent = { Text(stringResource(hint), color = colors.muted) },
            trailingContent = { Icon(painterResource(R.drawable.ic_chevron_right), null, Modifier.size(Scale.icon)) },
            colors = ListItemDefaults.colors(containerColor = colors.surface),
        ) {
            Text(stringResource(title), style = MaterialTheme.typography.titleSmall, color = colors.ink)
        }
    }
}

@Composable
private fun Lookup(
    state: ShopState,
    send: (ShopAction) -> Unit,
) {
    Heading(R.string.shop_lookup_title)
    Text(stringResource(R.string.shop_lookup_hint), style = MaterialTheme.typography.bodyMedium, color = LocalBrand.current.muted)
    SectionCard {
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
                val manual = if (state.expired) R.string.gst_keep_manual else R.string.gst_manual
                Action(manual, Style.Outlined, tag = "manual-shop") {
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
    Heading(R.string.shop_business)
    SectionCard {
        if (draft.lookupId != null) {
            if (draft.status.equals("Active", ignoreCase = true)) {
                Notice(R.string.gst_fetched, Tone.Success)
            } else {
                Notice(R.string.gst_check_status, Tone.Warning)
            }
            draft.status?.let { Detail(R.string.gst_status, it) }
            Text(stringResource(R.string.review_shop), style = MaterialTheme.typography.bodyMedium, color = LocalBrand.current.ink2)
        }
        Input(R.string.shop_name, draft.name, tag = "shop-name") { send(ShopAction.Edit(draft.copy(name = it))) }
        Input(R.string.address, draft.address, tag = "address") { send(ShopAction.Edit(draft.copy(address = it))) }
        AdaptiveColumns(
            first = { Input(R.string.city, draft.city, tag = "city") { send(ShopAction.Edit(draft.copy(city = it))) } },
            second = {
                Input(R.string.pincode, draft.pincode, KeyboardType.Number, tag = "pincode") {
                    send(ShopAction.Edit(draft.copy(pincode = it)))
                }
            },
        )
        StateOrGstDetails(draft, send)
    }
    SectionCard {
        AdaptiveColumns(
            first = { Input(R.string.contact, draft.contact) { send(ShopAction.Edit(draft.copy(contact = it))) } },
            second = {
                Input(R.string.mobile_number, draft.mobile, KeyboardType.Phone) {
                    send(ShopAction.Edit(draft.copy(mobile = it)))
                }
            },
        )
    }
    Action(R.string.next, tag = "details-next") { send(ShopAction.Next) }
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
    Text(stringResource(R.string.state), style = MaterialTheme.typography.labelLarge, color = colors.ink2)
    Box {
        OutlinedButton(
            onClick = { open = true },
            modifier = Modifier.fillMaxWidth().heightIn(min = Scale.control).testTag("state-picker"),
            enabled = !LocalBusy.current,
            shape = Scale.corner,
            border = BorderStroke(Scale.stroke, colors.borderStrong),
        ) {
            Text(
                text = if (code.isEmpty()) stringResource(R.string.shop_state_placeholder) else stateName(code),
                modifier = Modifier.weight(1f),
                color = if (code.isEmpty()) colors.muted else colors.ink,
            )
            Icon(painterResource(R.drawable.ic_chevron_right), null, Modifier.size(Scale.icon).rotate(90f), colors.muted)
        }
        DropdownMenu(expanded = open && !LocalBusy.current, onDismissRequest = { open = false }) {
            gstStates.keys.forEach { value ->
                DropdownMenuItem(
                    text = { Text(stateName(value)) },
                    modifier = Modifier.semantics { selected = code == value },
                    trailingIcon = {
                        if (code == value) Icon(painterResource(R.drawable.ic_check_circle), null, tint = colors.primaryInk)
                    },
                    onClick = {
                        open = false
                        select(value)
                    },
                )
            }
        }
    }
}

@Composable
private fun Tax(
    draft: ShopDraft,
    send: (ShopAction) -> Unit,
) {
    Heading(R.string.shop_tax)
    if (draft.registered) {
        SectionCard(title = R.string.gst_regime) { RegisteredTaxOptions(draft, send) }
    } else {
        Text(stringResource(R.string.shop_not_registered), color = LocalBrand.current.ink2)
    }
    SectionCard {
        Input(R.string.legal_name, draft.legalName) { send(ShopAction.Edit(draft.copy(legalName = it))) }
        AdaptiveColumns(
            first = { Input(R.string.series, draft.series) { send(ShopAction.Edit(draft.copy(series = it))) } },
            second = { Input(R.string.credit_series, draft.creditSeries) { send(ShopAction.Edit(draft.copy(creditSeries = it))) } },
        )
    }
    Action(R.string.next, tag = "tax-next") { send(ShopAction.Next) }
}

@Composable
private fun RegisteredTaxOptions(
    draft: ShopDraft,
    send: (ShopAction) -> Unit,
) {
    Column(Modifier.selectableGroup(), verticalArrangement = Arrangement.spacedBy(Scale.sm)) {
        listOf(Regime.Regular, Regime.Composition).forEach { regime ->
            Option(stringResource(regime.label), draft.regime == regime) {
                if (draft.regime != regime) send(ShopAction.Edit(draft.copy(regime = regime, eInvoice = null)))
            }
        }
    }
    if (draft.regime == Regime.Regular) {
        Text(stringResource(R.string.einvoice), style = MaterialTheme.typography.labelLarge, color = LocalBrand.current.ink2)
        Column(Modifier.selectableGroup(), verticalArrangement = Arrangement.spacedBy(Scale.sm)) {
            EInvoice.entries.forEach { status ->
                Option(stringResource(status.label), draft.eInvoice == status) {
                    send(ShopAction.Edit(draft.copy(eInvoice = status)))
                }
            }
        }
        if (draft.eInvoice == EInvoice.Required) Notice(R.string.einvoice_warning, Tone.Warning)
    }
}

@Composable
private fun Review(
    draft: ShopDraft,
    send: (ShopAction) -> Unit,
) {
    Heading(R.string.gst_review)
    val address = listOf(draft.address, draft.city, stateName(draft.stateCode), draft.pincode)
    val identity =
        listOf(
            R.string.shop_name to draft.name,
            R.string.address to address.filter(String::isNotBlank).joinToString(", "),
            R.string.shop_review_contact to draft.contact,
            R.string.shop_review_phone to draft.mobile,
        )
    val tax =
        buildList {
            add(R.string.gstin to draft.gstin)
            add(R.string.shop_review_legal to draft.legalName)
            draft.regime?.let {
                val label = if (it == Regime.Unregistered) R.string.shop_not_registered else it.label
                add(R.string.gst_regime to stringResource(label))
            }
            draft.eInvoice?.let { add(R.string.einvoice to stringResource(it.label)) }
            add(R.string.shop_review_series to draft.series)
            add(R.string.shop_review_credit to draft.creditSeries)
        }
    AdaptiveColumns(
        first = { SectionCard(title = R.string.shop_business) { FactList(identity) } },
        second = { SectionCard(title = R.string.shop_tax) { FactList(tax) } },
    )
    AdaptiveColumns(
        firstWeight = 0.64f,
        secondWeight = 0.36f,
        first = { Action(R.string.create_shop, tag = "create-shop", submit = true) { send(ShopAction.Submit) } },
        second = { Action(R.string.edit, Style.Outlined) { send(ShopAction.EditDetails) } },
    )
}

@Composable
private fun Recovery(
    step: ShopStep,
    send: (ShopAction) -> Unit,
) {
    Heading(if (step == ShopStep.Reconcile) R.string.shop_check else R.string.shop_help)
    if (step == ShopStep.Reconcile) {
        Text(stringResource(R.string.shop_unknown), style = MaterialTheme.typography.bodyLarge, color = LocalBrand.current.ink)
    }
    Text(stringResource(R.string.review_shops), style = MaterialTheme.typography.bodyLarge, color = LocalBrand.current.ink2)
    Action(R.string.refresh, submit = true) { send(ShopAction.Refresh) }
}
