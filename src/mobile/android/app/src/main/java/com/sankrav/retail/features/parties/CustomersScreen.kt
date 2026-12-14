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
import com.sankrav.retail.core.ui.PrefixedInput
import com.sankrav.retail.core.ui.SegmentedChoice
import com.sankrav.retail.core.ui.Style
import com.sankrav.retail.core.ui.Tone
import com.sankrav.retail.theme.AdaptiveColumns
import com.sankrav.retail.theme.DashboardType
import com.sankrav.retail.theme.LocalBrand
import com.sankrav.retail.theme.Scale
import com.sankrav.retail.theme.SectionCard

@Composable
internal fun CustomersScreen(
    state: PartiesState,
    isOwner: Boolean,
    canManageCredit: Boolean,
    wideBody: Boolean,
    onAction: (PartyAction) -> Unit,
) {
    if (state.addingCustomer) {
        AddCustomerView(state, isOwner, canManageCredit, wideBody, onAction)
    } else {
        CustomerDirectoryView(state, wideBody, onAction)
    }
}

@Composable
private fun CustomerDirectoryView(
    state: PartiesState,
    wideBody: Boolean,
    onAction: (PartyAction) -> Unit,
) {
    val colors = LocalBrand.current
    Box(Modifier.fillMaxSize()) {
        Column(Modifier.fillMaxSize()) {
            CustomerDirectoryHeader(state.customersLoading, onAction)
            if (state.customersLoading) LinearProgressIndicator(Modifier.fillMaxWidth())
            Column(Modifier.padding(horizontal = Scale.field)) {
                state.error?.let { Notice(it.messageId, Tone.Error) }
                if (state.pending == null) {
                    Input(R.string.common_search, state.customerSearch, tag = "customer-search") {
                        onAction(PartyAction.SearchCustomers(it))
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
                if (state.customers.isEmpty() && !state.customersLoading && state.error == null) {
                    item {
                        Column {
                            Text(stringResource(R.string.customer_empty))
                            if (state.pending == null && state.customerSearch.isBlank()) {
                                Text(stringResource(R.string.customer_empty_desc))
                            }
                        }
                    }
                }
                items(state.customers, key = { it.customerId }) { CustomerRowCard(it) }
                directoryActions(state, PartyKind.Customer, onAction)
                item { Spacer(Modifier.size(Scale.fabClearance)) }
            }
        }
        if (state.pending == null) {
            ExtendedFloatingActionButton(
                onClick = { onAction(PartyAction.OpenAddCustomer) },
                modifier = Modifier.align(Alignment.BottomEnd).padding(Scale.gap).testTag("add-customer-button"),
                containerColor = colors.primary,
                contentColor = colors.primaryFg,
                icon = { Icon(painterResource(R.drawable.ic_add), null, Modifier.size(Scale.icon)) },
                text = { Text(stringResource(R.string.customer_add), style = DashboardType.bodyStrong) },
            )
        }
    }
}

@Composable
private fun CustomerDirectoryHeader(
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
                Column(Modifier.weight(1f)) { Heading(R.string.nav_customers) }
                IconButton(
                    onClick = { onAction(PartyAction.RefreshCustomers) },
                    enabled = !loading,
                    modifier = Modifier.size(Scale.target).testTag("customers-refresh"),
                ) {
                    Icon(painterResource(R.drawable.ic_refresh), stringResource(R.string.refresh), tint = colors.ink)
                }
            }
        }
        HorizontalDivider(color = colors.border)
    }
}

@Composable
private fun CustomerRowCard(customer: CustomerDto) {
    val colors = LocalBrand.current
    val taxSummary =
        customer.gstin?.ifBlank { null }
            ?: customer.uin?.ifBlank { null }
            ?: stringResource(R.string.supplier_gst_unregistered)
    SectionCard {
        Row(
            modifier = Modifier.fillMaxWidth(),
            verticalAlignment = Alignment.CenterVertically,
            horizontalArrangement = Arrangement.spacedBy(Scale.sm),
        ) {
            Column(Modifier.weight(1f)) {
                Text(customer.name, style = DashboardType.sectionTitle, color = colors.ink)
                Text(customer.phoneNumber, style = DashboardType.body, color = colors.muted)
            }
            PartyBadge(if (customer.isActive) R.string.common_active else R.string.common_inactive, customer.isActive)
        }
        Text(taxSummary, style = DashboardType.micro, color = colors.ink2)
        HorizontalDivider(color = colors.border)
        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween) {
            Detail(R.string.customer_credit_limit, formatPartyAmount(customer.creditLimit))
            Detail(R.string.dashboard_customer_due, formatPartyAmount(customer.outstandingDue))
        }
    }
}

@Composable
private fun AddCustomerView(
    state: PartiesState,
    isOwner: Boolean,
    canManageCredit: Boolean,
    wideBody: Boolean,
    onAction: (PartyAction) -> Unit,
) {
    val draft = state.customerDraft
    BackHandler { if (!state.writing) onAction(PartyAction.CloseAddCustomer) }
    Column(Modifier.fillMaxSize()) {
        PartyFormHeader(R.string.customer_add, R.string.customer_add_desc, enabled = !state.writing) {
            onAction(PartyAction.CloseAddCustomer)
        }
        PartyStepStrip(onStepTwo = draft.step == PartyGstStep.Form, stepTwoLabel = R.string.customer_form_title)
        if (state.submitting) LinearProgressIndicator(Modifier.fillMaxWidth())
        val operation = if (draft.step == PartyGstStep.Lookup) PartyOperation.CustomerLookup else PartyOperation.CustomerSave
        state.throttled[operation]?.let { until ->
            Text(stringResource(R.string.throttled) + " " + retryTime(until))
        }
        if (draft.step != PartyGstStep.Form) {
            CustomerGstStepBody(state, draft, wideBody, onAction)
            return@Column
        }
        key(draft.prefillVersion) {
            CompositionLocalProvider(LocalBusy provides (state.writing || LocalBusy.current)) {
                CustomerFormBody(state, draft, isOwner, canManageCredit, onAction)
            }
        }
    }
}

@Composable
private fun CustomerGstStepBody(
    state: PartiesState,
    draft: CustomerDraft,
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
            PartyOperation.CustomerLookup in state.throttled,
        )
    val callbacks =
        PartyGstCallbacks(
            onSelectChoice = {
                onAction(
                    PartyAction.EditCustomer(draft.copy(registeredChoice = it, lookupGstin = if (it) draft.lookupGstin else "")),
                )
            },
            onContinueChoice = {
                val next = if (draft.registeredChoice == true) draft.copy(step = PartyGstStep.Lookup) else draft.manual()
                onAction(PartyAction.EditCustomer(next))
            },
            onBackToChoice = { onAction(PartyAction.EditCustomer(draft.copy(step = PartyGstStep.Choice))) },
            onEditGstin = { onAction(PartyAction.EditCustomer(draft.copy(lookupGstin = it))) },
            onLookup = { onAction(PartyAction.LookupCustomerGst) },
            onSkipManual = {
                onAction(PartyAction.EditCustomer(draft.manual()))
            },
            onCancel = { onAction(PartyAction.CloseAddCustomer) },
        )
    PartyGstStartSection(props, state.error?.messageId, wideBody, callbacks)
}

@Composable
private fun CustomerFormBody(
    state: PartiesState,
    draft: CustomerDraft,
    isOwner: Boolean,
    canManageCredit: Boolean,
    onAction: (PartyAction) -> Unit,
) {
    Column(Modifier.fillMaxSize()) {
        Column(
            modifier = Modifier.weight(1f).verticalScroll(rememberScrollState()).padding(Scale.field),
            verticalArrangement = Arrangement.spacedBy(Scale.field),
        ) {
            CustomerFormNotices(state, draft, onAction)
            AdaptiveColumns(
                first = { CustomerIdentityCard(draft, isOwner, onAction) },
                second = { CustomerCreditCard(draft, isOwner, canManageCredit, onAction) },
            )
        }
        PartyFooterBar(
            submitLabel = R.string.customer_add,
            submitTag = "submit-customer",
            submitting = state.submitting,
            canSubmit = !draft.lookupExpired && PartyOperation.CustomerSave !in state.throttled,
            onCancel = { onAction(PartyAction.CloseAddCustomer) },
            onSubmit = { onAction(PartyAction.SubmitCustomer) },
        )
    }
}

@Composable
private fun CustomerFormNotices(
    state: PartiesState,
    draft: CustomerDraft,
    onAction: (PartyAction) -> Unit,
) {
    state.error?.let { Notice(it.messageId, Tone.Error) }
    if (draft.lookupExpired) {
        Notice(R.string.gst_expired, Tone.Warning)
        Action(R.string.gst_keep_manual, Style.Secondary) {
            onAction(PartyAction.EditCustomer(draft.copy(lookupId = null, lookupExpired = false)))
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
private fun CustomerIdentityCard(
    draft: CustomerDraft,
    isOwner: Boolean,
    onAction: (PartyAction) -> Unit,
) {
    val isUin = draft.registrationType == CustomerRegType.Uin
    val alsoSupplier = isOwner && draft.alsoAddAsSupplier && !isUin
    SectionCard {
        PartyCardHeader(R.string.customer_form_title, R.string.party_gst_find) {
            onAction(PartyAction.EditCustomer(draft.copy(step = PartyGstStep.Lookup, registeredChoice = true, lookupGstin = draft.gstin)))
        }
        Input(R.string.customer_name, draft.name, tag = "customer-name") { onAction(PartyAction.EditCustomer(draft.copy(name = it))) }
        Input(R.string.customer_phone, draft.phoneNumber, KeyboardType.Phone, tag = "customer-phone") {
            onAction(PartyAction.EditCustomer(draft.copy(phoneNumber = it)))
        }
        Input(R.string.customer_address, draft.address, tag = "customer-address") {
            onAction(PartyAction.EditCustomer(draft.copy(address = it)))
        }
        Input(if (isUin) R.string.customer_uin else R.string.customer_gstin_opt, draft.gstin, tag = "customer-gstin") { value ->
            onAction(PartyAction.EditCustomer(draft.withTaxNumber(value)))
        }
        if (draft.gstin.isNotBlank()) {
            val regTypes = CustomerRegType.entries.filter { draft.registeredChoice != true || it != CustomerRegType.Auto }
            Text(stringResource(R.string.customer_gst_type), style = MaterialTheme.typography.labelLarge, color = LocalBrand.current.ink2)
            ChoiceChips(regTypes.map { stringResource(it.label) }, regTypes.indexOf(draft.registrationType)) { index ->
                onAction(
                    PartyAction.EditCustomer(
                        draft.copy(
                            registrationType = regTypes[index],
                            lookupId = null,
                            lookupStatus = null,
                            lookupExpired = false,
                            alsoAddAsSupplier = draft.alsoAddAsSupplier && regTypes[index] != CustomerRegType.Uin,
                        ),
                    ),
                )
            }
        }
        PartyStatePicker(
            label = if (alsoSupplier) R.string.supplier_state else R.string.customer_state_opt,
            code = draft.stateCode,
            placeholder = R.string.supplier_gst_choose_state,
        ) { onAction(PartyAction.EditCustomer(draft.copy(stateCode = it))) }
        if (alsoSupplier) {
            AdaptiveColumns(
                first = {
                    Input(R.string.supplier_city, draft.supplierCity, tag = "customer-supplier-city") {
                        onAction(PartyAction.EditCustomer(draft.copy(supplierCity = it)))
                    }
                },
                second = {
                    Input(R.string.supplier_pin, draft.supplierPin, KeyboardType.Number, tag = "customer-supplier-pin") {
                        onAction(PartyAction.EditCustomer(draft.copy(supplierPin = it)))
                    }
                },
            )
        }
    }
}

@Composable
private fun CustomerCreditCard(
    draft: CustomerDraft,
    isOwner: Boolean,
    canManageCredit: Boolean,
    onAction: (PartyAction) -> Unit,
) {
    val modes = CreditPolicyMode.entries
    SectionCard {
        PartyCardHeader(R.string.customer_credit_policy)
        if (!canManageCredit) {
            Notice(R.string.customer_credit_staff_readonly, Tone.Info)
        } else {
            SegmentedChoice(modes.map { stringResource(it.label) }, modes.indexOf(draft.creditPolicyMode)) { index ->
                onAction(PartyAction.EditCustomer(draft.copy(creditPolicyMode = modes[index])))
            }
            Text(stringResource(draft.creditPolicyMode.hint), style = DashboardType.body, color = LocalBrand.current.muted)
            PrefixedInput(R.string.customer_credit_limit, draft.creditLimit, RUPEE_PREFIX, tag = "customer-credit-limit") {
                onAction(PartyAction.EditCustomer(draft.copy(creditLimit = it)))
            }
            Input(R.string.customer_credit_terms, draft.creditTermsDays, KeyboardType.Number, tag = "customer-credit-terms") {
                onAction(PartyAction.EditCustomer(draft.copy(creditTermsDays = it)))
            }
            Text(stringResource(R.string.customer_credit_terms_hint), style = DashboardType.micro, color = LocalBrand.current.muted)
        }
        if (isOwner && draft.registrationType != CustomerRegType.Uin) {
            PartyCrossCheckRow(R.string.party_also_supplier, draft.alsoAddAsSupplier) {
                onAction(PartyAction.EditCustomer(draft.copy(alsoAddAsSupplier = !draft.alsoAddAsSupplier)))
            }
        }
        PartyToggleRow(R.string.customer_is_active, draft.isActive) {
            onAction(PartyAction.EditCustomer(draft.copy(isActive = !draft.isActive)))
        }
    }
}
