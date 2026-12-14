package com.sankrav.retail.features.parties

import androidx.activity.compose.BackHandler
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.lazy.grid.GridCells
import androidx.compose.foundation.lazy.grid.LazyVerticalGrid
import androidx.compose.foundation.lazy.grid.items
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.ExtendedFloatingActionButton
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.key
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.input.KeyboardType
import com.sankrav.retail.R
import com.sankrav.retail.core.ui.Action
import com.sankrav.retail.core.ui.ChoiceChips
import com.sankrav.retail.core.ui.Detail
import com.sankrav.retail.core.ui.Heading
import com.sankrav.retail.core.ui.Input
import com.sankrav.retail.core.ui.LocalBusy
import com.sankrav.retail.core.ui.Notice
import com.sankrav.retail.core.ui.Style
import com.sankrav.retail.core.ui.Tone
import com.sankrav.retail.theme.AdaptiveColumns
import com.sankrav.retail.theme.DashboardType
import com.sankrav.retail.theme.LocalBrand
import com.sankrav.retail.theme.Scale
import com.sankrav.retail.theme.SectionCard

@Composable
internal fun SuppliersScreen(
    state: PartiesState,
    isOwner: Boolean,
    wideBody: Boolean,
    onAction: (PartyAction) -> Unit,
) {
    if (state.addingSupplier && isOwner) {
        AddSupplierView(state, wideBody, onAction)
    } else {
        SupplierDirectoryView(state, isOwner, wideBody, onAction)
    }
}

@Composable
private fun SupplierDirectoryView(
    state: PartiesState,
    isOwner: Boolean,
    wideBody: Boolean,
    onAction: (PartyAction) -> Unit,
) {
    val colors = LocalBrand.current
    Box(Modifier.fillMaxSize()) {
        Column(Modifier.fillMaxSize()) {
            SupplierDirectoryHeader(state.suppliersLoading, onAction)
            if (state.suppliersLoading) LinearProgressIndicator(Modifier.fillMaxWidth())
            Column(Modifier.padding(horizontal = Scale.field)) {
                state.error?.let { Notice(it.messageId, Tone.Error) }
                if (state.pending == null) {
                    Input(R.string.common_search, state.supplierSearch, tag = "supplier-search") {
                        onAction(PartyAction.SearchSuppliers(it))
                    }
                } else {
                    Text(stringResource(R.string.party_save_unknown))
                }
            }
            LazyVerticalGrid(
                columns = GridCells.Fixed(if (wideBody) 2 else 1),
                modifier = Modifier.weight(1f),
                contentPadding = PaddingValues(Scale.field),
                horizontalArrangement = Arrangement.spacedBy(Scale.field),
                verticalArrangement = Arrangement.spacedBy(Scale.field),
            ) {
                if (state.showEmptySuppliers) {
                    item {
                        Column {
                            Text(stringResource(R.string.supplier_empty))
                            if (state.pending == null && state.supplierSearch.isBlank()) {
                                Text(stringResource(R.string.supplier_empty_desc))
                            }
                        }
                    }
                }
                items(state.suppliers, key = { it.supplierId }) { SupplierRowCard(it) }
                directoryActions(state, PartyKind.Supplier, onAction)
                item { Spacer(Modifier.size(Scale.fabClearance)) }
            }
        }
        if (isOwner && state.pending == null) {
            ExtendedFloatingActionButton(
                onClick = { onAction(PartyAction.OpenAddSupplier) },
                modifier = Modifier.align(Alignment.BottomEnd).padding(Scale.gap).testTag("add-supplier-button"),
                containerColor = colors.primary,
                contentColor = colors.primaryFg,
                icon = { Icon(painterResource(R.drawable.ic_add), null, Modifier.size(Scale.icon)) },
                text = { Text(stringResource(R.string.supplier_add), style = DashboardType.bodyStrong) },
            )
        }
    }
}

@Composable
private fun SupplierDirectoryHeader(
    loading: Boolean,
    onAction: (PartyAction) -> Unit,
) {
    val colors = LocalBrand.current
    Column {
        Surface(color = colors.surface) {
            Row(
                modifier = Modifier.fillMaxWidth().padding(horizontal = Scale.field, vertical = Scale.sm),
                verticalAlignment = Alignment.CenterVertically,
                horizontalArrangement = Arrangement.spacedBy(Scale.sm),
            ) {
                Column(Modifier.weight(1f)) { Heading(R.string.nav_suppliers) }
                IconButton(
                    onClick = { onAction(PartyAction.RefreshSuppliers) },
                    enabled = !loading,
                    modifier = Modifier.size(Scale.target).testTag("suppliers-refresh"),
                ) {
                    Icon(painterResource(R.drawable.ic_refresh), stringResource(R.string.refresh), tint = colors.ink)
                }
            }
        }
        HorizontalDivider(color = colors.border)
    }
}

@Composable
private fun SupplierRowCard(supplier: SupplierDto) {
    val colors = LocalBrand.current
    val location = listOfNotNull(supplier.city, supplier.pin).filter { it.isNotBlank() }.joinToString(", ")
    SectionCard {
        Row(
            modifier = Modifier.fillMaxWidth(),
            verticalAlignment = Alignment.CenterVertically,
            horizontalArrangement = Arrangement.spacedBy(Scale.sm),
        ) {
            Column(Modifier.weight(1f)) {
                Text(supplier.name, style = DashboardType.sectionTitle, color = colors.ink)
                if (location.isNotBlank()) Text(location, style = DashboardType.body, color = colors.muted)
            }
            if (supplier.isPreferred) PartyBadge(R.string.supplier_preferred, active = true, primary = true)
            PartyBadge(if (supplier.isActive) R.string.common_active else R.string.common_inactive, supplier.isActive)
        }
        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween) {
            Text(
                text =
                    supplier.gstin?.ifBlank { null }
                        ?: SupplierRegType.entries.firstOrNull { it.wire == supplier.registrationType }?.let { stringResource(it.label) }
                        ?: stringResource(R.string.supplier_gst_unregistered),
                style = DashboardType.micro,
                color = colors.ink2,
            )
            Detail(R.string.supplier_balance_due, formatPartyAmount(supplier.balanceDue))
        }
    }
}

@Composable
private fun AddSupplierView(
    state: PartiesState,
    wideBody: Boolean,
    onAction: (PartyAction) -> Unit,
) {
    val draft = state.supplierDraft
    BackHandler { if (!state.writing) onAction(PartyAction.CloseAddSupplier) }
    Column(Modifier.fillMaxSize()) {
        PartyFormHeader(R.string.supplier_add, R.string.supplier_add_desc, enabled = !state.writing) {
            onAction(PartyAction.CloseAddSupplier)
        }
        PartyStepStrip(onStepTwo = draft.step == PartyGstStep.Form, stepTwoLabel = R.string.supplier_info)
        if (state.submitting) LinearProgressIndicator(Modifier.fillMaxWidth())
        val operation = if (draft.step == PartyGstStep.Lookup) PartyOperation.SupplierLookup else PartyOperation.SupplierSave
        state.throttled[operation]?.let { until ->
            Text(stringResource(R.string.throttled) + " " + retryTime(until))
        }
        if (draft.step != PartyGstStep.Form) {
            SupplierGstStepBody(state, draft, wideBody, onAction)
            return@Column
        }
        key(draft.prefillVersion) {
            CompositionLocalProvider(LocalBusy provides (state.writing || LocalBusy.current)) {
                SupplierFormBody(state, draft, onAction)
            }
        }
    }
}

@Composable
private fun SupplierGstStepBody(
    state: PartiesState,
    draft: SupplierDraft,
    wideBody: Boolean,
    onAction: (PartyAction) -> Unit,
) {
    val props =
        PartyGstStepProps(
            draft.step,
            draft.registeredChoice,
            draft.lookupGstin,
            draft.lookupExpired,
            state.submitting,
            PartyOperation.SupplierLookup in state.throttled,
        )
    val callbacks =
        PartyGstCallbacks(
            onSelectChoice = {
                onAction(
                    PartyAction.EditSupplier(draft.copy(registeredChoice = it, lookupGstin = if (it) draft.lookupGstin else "")),
                )
            },
            onContinueChoice = {
                val next = if (draft.registeredChoice == true) draft.copy(step = PartyGstStep.Lookup) else draft.manual()
                onAction(PartyAction.EditSupplier(next))
            },
            onBackToChoice = { onAction(PartyAction.EditSupplier(draft.copy(step = PartyGstStep.Choice))) },
            onEditGstin = { onAction(PartyAction.EditSupplier(draft.copy(lookupGstin = it))) },
            onLookup = { onAction(PartyAction.LookupSupplierGst) },
            onSkipManual = {
                onAction(PartyAction.EditSupplier(draft.manual()))
            },
            onCancel = { onAction(PartyAction.CloseAddSupplier) },
        )
    PartyGstStartSection(props, state.error?.messageId, wideBody, callbacks)
}

@Composable
private fun SupplierFormBody(
    state: PartiesState,
    draft: SupplierDraft,
    onAction: (PartyAction) -> Unit,
) {
    Column(Modifier.fillMaxSize()) {
        Column(
            modifier = Modifier.weight(1f).verticalScroll(rememberScrollState()).padding(Scale.field),
            verticalArrangement = Arrangement.spacedBy(Scale.field),
        ) {
            SupplierFormNotices(state, draft, onAction)
            AdaptiveColumns(
                first = { SupplierInfoCard(draft, onAction) },
                second = { SupplierGstCard(draft, onAction) },
            )
        }
        PartyFooterBar(
            submitLabel = R.string.supplier_add,
            submitTag = "submit-supplier",
            submitting = state.submitting,
            canSubmit = !draft.lookupExpired && PartyOperation.SupplierSave !in state.throttled,
            onCancel = { onAction(PartyAction.CloseAddSupplier) },
            onSubmit = { onAction(PartyAction.SubmitSupplier) },
        )
    }
}

@Composable
private fun SupplierFormNotices(
    state: PartiesState,
    draft: SupplierDraft,
    onAction: (PartyAction) -> Unit,
) {
    state.error?.let { Notice(it.messageId, Tone.Error) }
    if (draft.lookupExpired) {
        Notice(R.string.gst_expired, Tone.Warning)
        Action(R.string.gst_keep_manual, Style.Secondary) {
            onAction(PartyAction.EditSupplier(draft.copy(lookupId = null, lookupExpired = false)))
        }
    } else if (draft.lookupId != null) {
        if (draft.lookupStatus.equals("Active", ignoreCase = true)) {
            Notice(R.string.gst_fetched, Tone.Success)
            Detail(R.string.gst_status, stringResource(R.string.common_active))
        } else {
            Notice(R.string.gst_check_status, Tone.Warning)
            draft.lookupStatus?.let { Detail(R.string.gst_status, it) }
        }
    }
}

@Composable
private fun SupplierInfoCard(
    draft: SupplierDraft,
    onAction: (PartyAction) -> Unit,
) {
    SectionCard {
        PartyCardHeader(R.string.supplier_info, R.string.party_gst_find) {
            onAction(PartyAction.EditSupplier(draft.copy(step = PartyGstStep.Lookup, registeredChoice = true, lookupGstin = draft.gstin)))
        }
        Input(R.string.supplier_name, draft.name, tag = "supplier-name") { onAction(PartyAction.EditSupplier(draft.copy(name = it))) }
        AdaptiveColumns(
            first = {
                Input(R.string.supplier_contact, draft.contactPersonName, tag = "supplier-contact") {
                    onAction(PartyAction.EditSupplier(draft.copy(contactPersonName = it)))
                }
            },
            second = {
                Input(R.string.supplier_phone, draft.contactPersonPhone, KeyboardType.Phone, tag = "supplier-phone") {
                    onAction(PartyAction.EditSupplier(draft.copy(contactPersonPhone = it)))
                }
            },
        )
        Input(R.string.supplier_address, draft.address, tag = "supplier-address") {
            onAction(PartyAction.EditSupplier(draft.copy(address = it)))
        }
        AdaptiveColumns(
            first = {
                Input(R.string.supplier_city, draft.city, tag = "supplier-city") {
                    onAction(PartyAction.EditSupplier(draft.copy(city = it)))
                }
            },
            second = {
                Input(R.string.supplier_pin, draft.pin, KeyboardType.Number, tag = "supplier-pin") {
                    onAction(PartyAction.EditSupplier(draft.copy(pin = it)))
                }
            },
        )
    }
}

@Composable
private fun SupplierGstCard(
    draft: SupplierDraft,
    onAction: (PartyAction) -> Unit,
) {
    val isOverseas = draft.registrationType == SupplierRegType.Overseas
    SectionCard {
        PartyCardHeader(R.string.supplier_gst_title)
        val regTypes = SupplierRegType.entries
        Text(stringResource(R.string.supplier_gst_type), style = MaterialTheme.typography.labelLarge, color = LocalBrand.current.ink2)
        ChoiceChips(regTypes.map { stringResource(it.label) }, regTypes.indexOf(draft.registrationType)) { index ->
            onAction(PartyAction.EditSupplier(draft.withType(regTypes[index])))
        }
        if (draft.registrationType.requiresGstin) {
            Input(R.string.gstin, draft.gstin, tag = "supplier-gstin") { value ->
                onAction(PartyAction.EditSupplier(draft.withTaxNumber(value)))
            }
        }
        if (isOverseas) {
            Detail(R.string.supplier_state, stringResource(R.string.supplier_gst_foreign))
        } else {
            PartyStatePicker(R.string.supplier_state, draft.stateCode, R.string.supplier_gst_choose_state) {
                onAction(PartyAction.EditSupplier(draft.copy(stateCode = it)))
            }
            key(draft.registrationType, draft.gstin.take(12)) {
                Input(R.string.supplier_gst_pan, draft.pan, tag = "supplier-pan") {
                    onAction(PartyAction.EditSupplier(draft.copy(pan = it.trim().uppercase())))
                }
            }
        }
        Input(R.string.supplier_gst_legal_name, draft.legalName, tag = "supplier-legal-name") {
            onAction(PartyAction.EditSupplier(draft.copy(legalName = it)))
        }
        if (!isOverseas) {
            PartyCrossCheckRow(R.string.party_also_customer, draft.alsoAddAsCustomer) {
                onAction(PartyAction.EditSupplier(draft.copy(alsoAddAsCustomer = !draft.alsoAddAsCustomer)))
            }
        }
        PartyToggleRow(R.string.supplier_is_active, draft.isActive) {
            onAction(PartyAction.EditSupplier(draft.copy(isActive = !draft.isActive)))
        }
        PartyToggleRow(R.string.supplier_is_preferred, draft.isPreferred) {
            onAction(PartyAction.EditSupplier(draft.copy(isPreferred = !draft.isPreferred)))
        }
    }
}
