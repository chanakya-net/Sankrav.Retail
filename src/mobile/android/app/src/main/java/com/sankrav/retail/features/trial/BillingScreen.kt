package com.sankrav.retail.features.trial

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.selection.selectableGroup
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import com.sankrav.retail.R
import com.sankrav.retail.core.ui.Action
import com.sankrav.retail.core.ui.FactList
import com.sankrav.retail.core.ui.Heading
import com.sankrav.retail.core.ui.Input
import com.sankrav.retail.core.ui.Notice
import com.sankrav.retail.core.ui.Option
import com.sankrav.retail.core.ui.Style
import com.sankrav.retail.core.ui.Tone
import com.sankrav.retail.theme.AdaptiveColumns
import com.sankrav.retail.theme.LocalBrand
import com.sankrav.retail.theme.Scale
import com.sankrav.retail.theme.SectionCard
import com.sankrav.retail.theme.StepProgressBar

@Composable
internal fun BillingScreen(
    state: BillingState,
    shop: String?,
    send: (BillingAction) -> Unit,
) {
    val step = state.draft.step
    StepProgressBar(current = billingProgress(step), total = 5)
    Heading(step.title)
    if (step == LinkStep.Choose) {
        ChooseAccount(state, send)
        return
    }
    SectionCard {
        if (step != LinkStep.Create) Notice(R.string.affiliation_none)
        val facts =
            buildList {
                add(R.string.billing_account to state.draft.name)
                (state.consent?.shopName ?: shop)?.let { add(R.string.shop_name to it) }
                state.consent?.let {
                    add(R.string.affiliation_consent to it.ownerName)
                }
            }
        FactList(facts)
        StepActions(step, send)
    }
}

@Composable
private fun ChooseAccount(
    state: BillingState,
    send: (BillingAction) -> Unit,
) {
    if (state.accounts.isEmpty()) {
        SectionCard {
            Notice(R.string.trial_affiliation)
            CreateBillingForm(state.draft.name, send)
        }
    } else {
        AdaptiveColumns(
            firstWeight = 0.52f,
            secondWeight = 0.48f,
            first = {
                SectionCard(title = R.string.billing_account) {
                    Text(
                        text = stringResource(R.string.trial_affiliation),
                        style = MaterialTheme.typography.bodyMedium,
                        color = LocalBrand.current.ink2,
                    )
                    Column(Modifier.selectableGroup(), verticalArrangement = Arrangement.spacedBy(Scale.sm)) {
                        state.accounts.forEach { account ->
                            Option(account.name, false) { send(BillingAction.Choose(account)) }
                        }
                    }
                }
            },
            second = {
                SectionCard(title = R.string.billing_create) {
                    CreateBillingForm(state.draft.name, send)
                }
            },
        )
    }
}

@Composable
private fun CreateBillingForm(
    name: String,
    send: (BillingAction) -> Unit,
) {
    Input(R.string.billing_name, name, tag = "billing-name") { send(BillingAction.Name(it)) }
    Action(R.string.billing_create, enabled = name.isNotBlank(), submit = true) { send(BillingAction.Submit) }
}

@Composable
private fun StepActions(
    step: LinkStep,
    send: (BillingAction) -> Unit,
) {
    when (step) {
        LinkStep.Request -> {
            Action(R.string.affiliation_request, submit = true) { send(BillingAction.Submit) }
        }

        LinkStep.Create -> {
            Action(R.string.billing_create, submit = true) { send(BillingAction.Submit) }
        }

        LinkStep.Grant -> {
            Action(R.string.affiliation_grant, submit = true) { send(BillingAction.Submit) }
        }

        LinkStep.Accept -> {
            AdaptiveColumns(
                first = { Action(R.string.affiliation_accept, submit = true) { send(BillingAction.Submit) } },
                second = { Action(R.string.affiliation_revoke, Style.Secondary, submit = true) { send(BillingAction.Revoke) } },
            )
        }

        LinkStep.Revoke -> {
            Action(R.string.affiliation_revoke, submit = true) { send(BillingAction.Submit) }
        }

        LinkStep.Review -> {
            Notice(R.string.affiliation_review, Tone.Warning)
        }

        else -> {
            Refresh(send)
            return
        }
    }
    Refresh(send)
}

@Composable
private fun Refresh(send: (BillingAction) -> Unit) {
    Action(R.string.affiliation_refresh, Style.Link, submit = true) { send(BillingAction.Refresh) }
}

private fun billingProgress(step: LinkStep): Int =
    when (step) {
        LinkStep.Choose -> 0
        LinkStep.Create, LinkStep.Request -> 1
        LinkStep.Grant, LinkStep.Read -> 2
        LinkStep.Accept, LinkStep.Revoke, LinkStep.Review -> 3
        LinkStep.Pending, LinkStep.Applied -> 4
    }
