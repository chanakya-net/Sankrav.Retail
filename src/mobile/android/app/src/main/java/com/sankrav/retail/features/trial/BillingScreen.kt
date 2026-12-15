package com.sankrav.retail.features.trial

import androidx.annotation.StringRes
import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.size
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.ListItem
import androidx.compose.material3.ListItemDefaults
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import com.sankrav.retail.R
import com.sankrav.retail.core.ui.Action
import com.sankrav.retail.core.ui.FactList
import com.sankrav.retail.core.ui.Heading
import com.sankrav.retail.core.ui.Input
import com.sankrav.retail.core.ui.LocalBusy
import com.sankrav.retail.core.ui.Notice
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
    billingProgress(step)?.let { StepProgressBar(current = it, total = 5) }
    if (step == LinkStep.Choose) {
        ChooseAccount(state, send)
        return
    }

    Heading(step.title)
    when (step) {
        LinkStep.Create, LinkStep.Read, LinkStep.Revoke -> Notice(R.string.billing_unconfirmed, Tone.Warning)
        LinkStep.Review -> Notice(R.string.affiliation_review, Tone.Warning)
        LinkStep.Applied -> Notice(R.string.affiliation_applied, Tone.Success)
        else -> Unit
    }
    if (step == LinkStep.Request || step == LinkStep.Grant) {
        Text(
            stringResource(R.string.billing_permission_hint),
            style = MaterialTheme.typography.bodyMedium,
            color = LocalBrand.current.ink2,
        )
    }
    val facts =
        buildList {
            add(R.string.billing_account to (state.consent?.request?.accountName ?: state.draft.name))
            if (step != LinkStep.Create) {
                (state.consent?.shopName ?: shop)?.let { add(R.string.shop_name to it) }
                state.consent?.let { add(R.string.billing_shop_owner to it.ownerName) }
            }
        }
    SectionCard {
        FactList(facts)
        if (step != LinkStep.Create) {
            Text(stringResource(R.string.affiliation_none), style = MaterialTheme.typography.bodyMedium, color = LocalBrand.current.muted)
        }
    }
    StepActions(step, send)
}

@Composable
private fun ChooseAccount(
    state: BillingState,
    send: (BillingAction) -> Unit,
) {
    if (state.accounts.isEmpty()) {
        Heading(R.string.billing_create_title)
        CreateBillingForm(state.draft.name, send)
    } else {
        Heading(R.string.billing_choose)
        AdaptiveColumns(
            first = { Accounts(state.accounts, send) },
            second = { CreateBillingForm(state.draft.name, send, title = R.string.billing_another) },
        )
    }
}

@Composable
private fun Accounts(
    accounts: List<BillingAccount>,
    send: (BillingAction) -> Unit,
) {
    val colors = LocalBrand.current
    Surface(shape = Scale.card, color = colors.surface, border = BorderStroke(Scale.stroke, colors.border)) {
        Column {
            accounts.forEachIndexed { index, account ->
                if (index > 0) HorizontalDivider(color = colors.border)
                val role = if (account.role == "Owner") R.string.billing_owner_role else R.string.billing_manager_role
                ListItem(
                    onClick = { send(BillingAction.Choose(account)) },
                    enabled = !LocalBusy.current,
                    supportingContent = { Text(stringResource(role), color = colors.muted) },
                    trailingContent = { Icon(painterResource(R.drawable.ic_chevron_right), null, Modifier.size(Scale.icon)) },
                    colors = ListItemDefaults.colors(containerColor = colors.surface),
                ) {
                    Text(account.name, style = MaterialTheme.typography.titleSmall, color = colors.ink)
                }
            }
        }
    }
}

@Composable
private fun CreateBillingForm(
    name: String,
    send: (BillingAction) -> Unit,
    @StringRes title: Int? = null,
) {
    SectionCard(title = title) {
        Input(R.string.billing_name, name, tag = "billing-name") { send(BillingAction.Name(it)) }
        Text(stringResource(R.string.billing_create_hint), style = MaterialTheme.typography.bodyMedium, color = LocalBrand.current.muted)
        Action(R.string.billing_create, enabled = name.isNotBlank(), submit = true) { send(BillingAction.Submit) }
    }
}

@Composable
private fun StepActions(
    step: LinkStep,
    send: (BillingAction) -> Unit,
) {
    val primary =
        when (step) {
            LinkStep.Create -> R.string.retry
            LinkStep.Request -> R.string.affiliation_request
            LinkStep.Grant -> R.string.affiliation_grant
            LinkStep.Accept -> R.string.affiliation_accept
            LinkStep.Revoke -> R.string.affiliation_revoke
            LinkStep.Choose, LinkStep.Read, LinkStep.Pending, LinkStep.Review, LinkStep.Applied -> null
        }
    if (primary != null) {
        val style = if (step == LinkStep.Revoke) Style.Outlined else Style.Primary
        Action(primary, style, submit = true) { send(BillingAction.Submit) }
    }
    if (step == LinkStep.Accept) {
        Action(R.string.affiliation_revoke, Style.Outlined, submit = true) { send(BillingAction.Revoke) }
    }
    val refreshStyle = if (primary == null) Style.Primary else Style.Link
    Action(R.string.affiliation_refresh, refreshStyle, submit = true) { send(BillingAction.Refresh) }
}

private fun billingProgress(step: LinkStep): Int? =
    when (step) {
        LinkStep.Choose, LinkStep.Create -> 0
        LinkStep.Request -> 1
        LinkStep.Grant -> 2
        LinkStep.Accept, LinkStep.Pending -> 3
        LinkStep.Applied -> 4
        LinkStep.Review, LinkStep.Read, LinkStep.Revoke -> null
    }
