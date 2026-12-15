package com.sankrav.retail.features.parties

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.lazy.grid.GridCells
import androidx.compose.foundation.lazy.grid.GridItemSpan
import androidx.compose.foundation.lazy.grid.LazyGridScope
import androidx.compose.foundation.lazy.grid.LazyVerticalGrid
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.material3.pulltorefresh.PullToRefreshBox
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.CustomAccessibilityAction
import androidx.compose.ui.semantics.customActions
import androidx.compose.ui.semantics.semantics
import com.sankrav.retail.R
import com.sankrav.retail.core.ui.Action
import com.sankrav.retail.core.ui.Detail
import com.sankrav.retail.core.ui.Notice
import com.sankrav.retail.core.ui.Style
import com.sankrav.retail.core.ui.Tone
import com.sankrav.retail.theme.Scale

internal const val PARTY_COMPACT_TEXT_LIMIT = 1.3f

@Composable
internal fun PartyResults(
    kind: PartyKind,
    state: PartiesState,
    wideBody: Boolean,
    modifier: Modifier,
    onAction: (PartyAction) -> Unit,
    content: LazyGridScope.() -> Unit,
) {
    val loading = if (kind == PartyKind.Customer) state.customersLoading else state.suppliersLoading
    val refresh = if (kind == PartyKind.Customer) PartyAction.RefreshCustomers else PartyAction.RefreshSuppliers
    val canRefresh = !loading && !state.writing
    val refreshLabel = stringResource(R.string.refresh)
    PullToRefreshBox(
        isRefreshing = loading,
        enabled = canRefresh,
        onRefresh = { onAction(refresh) },
        modifier =
            modifier.semantics {
                if (canRefresh) {
                    customActions =
                        listOf(
                            CustomAccessibilityAction(refreshLabel) {
                                onAction(refresh)
                                true
                            },
                        )
                }
            },
    ) {
        LazyVerticalGrid(
            columns = GridCells.Fixed(if (wideBody) 2 else 1),
            modifier = Modifier.fillMaxSize(),
            contentPadding = PaddingValues(Scale.field),
            horizontalArrangement = Arrangement.spacedBy(Scale.field),
            verticalArrangement = Arrangement.spacedBy(Scale.field),
        ) {
            if (state.pending != null) {
                item(span = { GridItemSpan(maxLineSpan) }) {
                    RecoveryHeader(kind, state)
                }
            }
            content()
            directoryActions(state, kind, onAction)
            item { Spacer(Modifier.size(Scale.fabClearance)) }
        }
    }
}

private fun PartiesState.hasMatches(kind: PartyKind) = if (kind == PartyKind.Customer) customers.isNotEmpty() else suppliers.isNotEmpty()

@Composable
private fun RecoveryHeader(
    kind: PartyKind,
    state: PartiesState,
) {
    Column(verticalArrangement = Arrangement.spacedBy(Scale.sm)) {
        Notice(R.string.party_save_unknown, Tone.Warning)
        if (state.pending == kind) {
            val name = if (kind == PartyKind.Customer) state.customerDraft.name else state.supplierDraft.name
            Detail(R.string.recovery_draft, name)
            if (state.hasMatches(kind)) {
                Text(stringResource(R.string.recovery_matches), style = MaterialTheme.typography.titleSmall)
            }
        }
    }
}

private fun LazyGridScope.directoryActions(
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
            val matches = state.hasMatches(kind)
            RecoveryActions(matches, hasNext, state.canResolve(kind)) { resume ->
                onAction(PartyAction.Resolve(kind, resume))
            }
        }
    }
}

@Composable
private fun RecoveryActions(
    matches: Boolean,
    hasNext: Boolean,
    enabled: Boolean,
    resolve: (Boolean) -> Unit,
) {
    Column(verticalArrangement = Arrangement.spacedBy(Scale.sm)) {
        if (matches) {
            Action(R.string.party_found, enabled = enabled) { resolve(false) }
        }
        if (!hasNext) {
            Action(
                R.string.party_review_retry,
                style = if (matches) Style.Outlined else Style.Primary,
                enabled = enabled,
            ) { resolve(true) }
        }
    }
}
