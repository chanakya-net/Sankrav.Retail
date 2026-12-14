package com.sankrav.retail.features.parties

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.lazy.grid.GridItemSpan
import androidx.compose.foundation.lazy.grid.LazyGridScope
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import com.sankrav.retail.R

internal fun LazyGridScope.directoryActions(
    state: PartiesState,
    kind: PartyKind,
    onAction: (PartyAction) -> Unit,
) {
    val customer = kind == PartyKind.Customer
    val page = if (customer) state.customerPage else state.supplierPage
    val loading = if (customer) state.customersLoading else state.suppliersLoading
    val hasNext = if (customer) state.customerHasNext else state.supplierHasNext

    fun navigate(number: Int) {
        onAction(if (customer) PartyAction.CustomerPage(number) else PartyAction.SupplierPage(number))
    }
    if (page > 1 || hasNext) {
        item(span = { GridItemSpan(maxLineSpan) }) {
            Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween) {
                TextButton(enabled = page > 1 && !loading, onClick = { navigate(page - 1) }) {
                    Text(stringResource(R.string.dashboard_prev))
                }
                TextButton(enabled = hasNext && !loading, onClick = { navigate(page + 1) }) {
                    Text(stringResource(R.string.dashboard_next))
                }
            }
        }
    }
    if (state.pending == kind) {
        item(span = { GridItemSpan(maxLineSpan) }) {
            Column {
                Text(if (customer) state.customerDraft.name else state.supplierDraft.name)
                TextButton(
                    enabled = state.canResolve(kind),
                    onClick = { onAction(PartyAction.Resolve(kind, false)) },
                ) { Text(stringResource(R.string.party_found)) }
                TextButton(
                    enabled = state.canResolve(kind) && !hasNext,
                    onClick = { onAction(PartyAction.Resolve(kind, true)) },
                ) { Text(stringResource(R.string.party_review_retry)) }
            }
        }
    }
}
