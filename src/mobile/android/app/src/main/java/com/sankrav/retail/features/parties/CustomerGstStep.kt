package com.sankrav.retail.features.parties

import androidx.compose.runtime.Composable

@Composable
internal fun CustomerGstStepBody(
    state: PartiesState,
    wideBody: Boolean,
    onAction: (PartyAction) -> Unit,
) {
    val draft = state.customerDraft
    val callbacks =
        PartyGstCallbacks(
            onChooseLookup = { onAction(PartyAction.EditCustomer(draft.copy(registeredChoice = true, step = PartyGstStep.Lookup))) },
            onChooseManual = { onAction(PartyAction.EditCustomer(draft.copy(registeredChoice = false, lookupGstin = "").manual())) },
            onBackToChoice = { onAction(PartyAction.EditCustomer(draft.copy(step = PartyGstStep.Choice))) },
            onEditGstin = { onAction(PartyAction.EditCustomer(draft.copy(lookupGstin = it))) },
            onLookup = { onAction(PartyAction.LookupCustomerGst) },
            onSkipManual = { onAction(PartyAction.EditCustomer(draft.manual())) },
            onCancel = { onAction(PartyAction.CloseAddCustomer) },
        )
    val props =
        PartyGstStepProps(
            draft.step,
            draft.lookupGstin,
            draft.lookupExpired,
            state.submitting,
            PartyOperation.CustomerLookup in state.throttled,
        )
    PartyGstStartSection(props, state.error?.messageId, wideBody, callbacks)
}
