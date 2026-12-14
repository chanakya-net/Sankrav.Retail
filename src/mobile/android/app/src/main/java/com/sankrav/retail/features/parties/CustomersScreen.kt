package com.sankrav.retail.features.parties

import androidx.activity.compose.BackHandler
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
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
import com.sankrav.retail.core.ui.Notice
import com.sankrav.retail.core.ui.PrefixedInput
import com.sankrav.retail.core.ui.SegmentedChoice
import com.sankrav.retail.core.ui.Style
import com.sankrav.retail.core.ui.Tone
import com.sankrav.retail.theme.AdaptiveColumns
import com.sankrav.retail.theme.AdaptiveGrid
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
    val query = state.customerSearch.trim().lowercase()
    val filtered =
        state.customers.filter { customer ->
            query.isEmpty() ||
                customer.name.lowercase().contains(query) ||
                customer.phoneNumber.lowercase().contains(query) ||
                customer.gstin
                    .orEmpty()
                    .lowercase()
                    .contains(query)
        }
    Box(Modifier.fillMaxSize()) {
        Column(Modifier.fillMaxSize()) {
            CustomerDirectoryHeader(state.customersLoading, onAction)
            if (state.customersLoading) LinearProgressIndicator(Modifier.fillMaxWidth())
            Column(
                modifier =
                    Modifier
                        .fillMaxSize()
                        .verticalScroll(rememberScrollState())
                        .padding(
                            start = Scale.field,
                            top = Scale.field,
                            end = Scale.field,
                            bottom = Scale.fabClearance,
                        ),
                verticalArrangement = Arrangement.spacedBy(Scale.field),
            ) {
                state.error?.let { Notice(it.messageId, Tone.Error) }
                Input(R.string.common_search, state.customerSearch, tag = "customer-search") {
                    onAction(PartyAction.SearchCustomers(it))
                }
                if (filtered.isEmpty() && !state.customersLoading) {
                    SectionCard {
                        Text(stringResource(R.string.customer_empty), style = MaterialTheme.typography.titleSmall, color = colors.ink)
                        Text(
                            text = stringResource(R.string.customer_empty_desc),
                            style = MaterialTheme.typography.bodyMedium,
                            color = colors.muted,
                        )
                        Action(R.string.customer_add, tag = "add-customer-empty") { onAction(PartyAction.OpenAddCustomer) }
                    }
                } else if (wideBody) {
                    AdaptiveGrid(columns = 2) { filtered.forEach { CustomerRowCard(it) } }
                } else {
                    filtered.forEach { CustomerRowCard(it) }
                }
            }
        }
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
            Detail(R.string.dashboard_customer_due, formatPartyAmount(customer.outstandingDue ?: 0.0))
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
    BackHandler { onAction(PartyAction.CloseAddCustomer) }
    Column(Modifier.fillMaxSize()) {
        PartyFormHeader(R.string.customer_add, R.string.customer_add_desc) { onAction(PartyAction.CloseAddCustomer) }
        PartyStepStrip(onStepTwo = draft.step == PartyGstStep.Form, stepTwoLabel = R.string.customer_form_title)
        if (state.submitting) LinearProgressIndicator(Modifier.fillMaxWidth())
        if (draft.step != PartyGstStep.Form) {
            CustomerGstStepBody(state, draft, wideBody, onAction)
            return@Column
        }
        key(draft.prefillVersion) {
            if (wideBody) {
                WideCustomerFormBody(state, draft, isOwner, canManageCredit, onAction)
            } else {
                CompactCustomerFormBody(state, draft, isOwner, canManageCredit, onAction)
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
    val props = PartyGstStepProps(draft.step, draft.registeredChoice, draft.lookupGstin, draft.lookupExpired, state.submitting)
    val callbacks =
        PartyGstCallbacks(
            onSelectChoice = { onAction(PartyAction.EditCustomer(draft.copy(registeredChoice = it))) },
            onContinueChoice = {
                val next = if (draft.registeredChoice == true) PartyGstStep.Lookup else PartyGstStep.Form
                onAction(PartyAction.EditCustomer(draft.copy(step = next)))
            },
            onBackToChoice = { onAction(PartyAction.EditCustomer(draft.copy(step = PartyGstStep.Choice))) },
            onEditGstin = { onAction(PartyAction.EditCustomer(draft.copy(lookupGstin = it))) },
            onLookup = { onAction(PartyAction.LookupCustomerGst) },
            onSkipManual = {
                onAction(PartyAction.EditCustomer(draft.copy(step = PartyGstStep.Form, lookupId = null, lookupExpired = false)))
            },
            onCancel = { onAction(PartyAction.CloseAddCustomer) },
        )
    PartyGstStartSection(props, state.error?.messageId, wideBody, callbacks)
}

@Composable
private fun CompactCustomerFormBody(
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
            CustomerIdentityCard(draft, isOwner, onAction)
            CustomerCreditCard(draft, isOwner, canManageCredit, onAction)
        }
        PartyFooterBar(
            submitLabel = R.string.customer_add,
            submitTag = "submit-customer",
            submitting = state.submitting,
            onCancel = { onAction(PartyAction.CloseAddCustomer) },
            onSubmit = { onAction(PartyAction.SubmitCustomer) },
        )
    }
}

@Composable
private fun WideCustomerFormBody(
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
            Row(
                modifier = Modifier.fillMaxWidth(),
                horizontalArrangement = Arrangement.spacedBy(Scale.hingeGap),
                verticalAlignment = Alignment.Top,
            ) {
                Column(Modifier.weight(1f)) { CustomerIdentityCard(draft, isOwner, onAction) }
                Column(Modifier.weight(1f)) { CustomerCreditCard(draft, isOwner, canManageCredit, onAction) }
            }
        }
        PartyFooterBar(
            submitLabel = R.string.customer_add,
            submitTag = "submit-customer",
            submitting = state.submitting,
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
        Notice(R.string.gst_fetched, Tone.Success)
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
            onAction(PartyAction.EditCustomer(draft.copy(step = PartyGstStep.Lookup, lookupGstin = draft.gstin)))
        }
        Input(R.string.customer_name, draft.name, tag = "customer-name") { onAction(PartyAction.EditCustomer(draft.copy(name = it))) }
        Input(R.string.customer_phone, draft.phoneNumber, KeyboardType.Phone, tag = "customer-phone") {
            onAction(PartyAction.EditCustomer(draft.copy(phoneNumber = it)))
        }
        Input(R.string.customer_address, draft.address, tag = "customer-address") {
            onAction(PartyAction.EditCustomer(draft.copy(address = it)))
        }
        Input(if (isUin) R.string.customer_uin else R.string.customer_gstin_opt, draft.gstin, tag = "customer-gstin") { value ->
            val normalized = value.trim().uppercase()
            val inferredState = if (draft.stateCode.isEmpty() && normalized.length >= 2) normalized.take(2) else draft.stateCode
            onAction(PartyAction.EditCustomer(draft.copy(gstin = normalized, stateCode = inferredState)))
        }
        if (draft.gstin.isNotBlank()) {
            val regTypes = CustomerRegType.entries
            Text(stringResource(R.string.customer_gst_type), style = MaterialTheme.typography.labelLarge, color = LocalBrand.current.ink2)
            ChoiceChips(regTypes.map { stringResource(it.label) }, regTypes.indexOf(draft.registrationType)) { index ->
                onAction(PartyAction.EditCustomer(draft.copy(registrationType = regTypes[index])))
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
