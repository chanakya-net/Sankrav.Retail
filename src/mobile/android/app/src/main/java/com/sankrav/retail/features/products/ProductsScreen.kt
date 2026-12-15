package com.sankrav.retail.features.products

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.lazy.grid.GridCells
import androidx.compose.foundation.lazy.grid.GridItemSpan
import androidx.compose.foundation.lazy.grid.LazyGridState
import androidx.compose.foundation.lazy.grid.LazyVerticalGrid
import androidx.compose.foundation.lazy.grid.itemsIndexed
import androidx.compose.foundation.lazy.grid.rememberLazyGridState
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.ExtendedFloatingActionButton
import androidx.compose.material3.FilledTonalButton
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.material3.pulltorefresh.PullToRefreshBox
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.key
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.rotate
import androidx.compose.ui.focus.FocusRequester
import androidx.compose.ui.focus.focusRequester
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.CustomAccessibilityAction
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.customActions
import androidx.compose.ui.semantics.selected
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.semantics.stateDescription
import androidx.compose.ui.semantics.text
import androidx.compose.ui.text.AnnotatedString
import com.sankrav.retail.R
import com.sankrav.retail.core.ui.Action
import com.sankrav.retail.core.ui.Detail
import com.sankrav.retail.core.ui.Heading
import com.sankrav.retail.core.ui.Input
import com.sankrav.retail.core.ui.LocalBusy
import com.sankrav.retail.core.ui.Notice
import com.sankrav.retail.core.ui.Style
import com.sankrav.retail.core.ui.Tone
import com.sankrav.retail.theme.LocalBrand
import com.sankrav.retail.theme.Scale
import kotlinx.coroutines.launch
import java.text.NumberFormat
import java.util.Locale

@Composable
internal fun ProductsScreen(
    state: ProductsState,
    wide: Boolean,
    send: (ProductAction) -> Unit,
) {
    val initial = if (state.adding) state.mode == null else state.total == null
    LaunchedEffect(initial, state.adding, state.pending) {
        if (initial && !state.loading && !state.saving && state.error == null) send(ProductAction.Refresh)
    }
    if (state.adding) {
        ProductEditor(state, send)
        return
    }
    val grid = rememberLazyGridState()
    val search = remember { FocusRequester() }
    val scope = rememberCoroutineScope()
    val canRefresh = state.canRefresh
    val refreshLabel = stringResource(R.string.refresh)
    Column(Modifier.fillMaxSize()) {
        if (state.loading && state.total == null) LinearProgressIndicator(Modifier.fillMaxWidth())
        PullToRefreshBox(
            isRefreshing = state.loading && state.total != null,
            onRefresh = { send(ProductAction.Refresh) },
            enabled = canRefresh,
            modifier =
                Modifier.weight(1f).semantics {
                    if (canRefresh) {
                        customActions =
                            listOf(
                                CustomAccessibilityAction(refreshLabel) {
                                    send(ProductAction.Refresh)
                                    true
                                },
                            )
                    }
                },
        ) {
            ProductGrid(state, wide, grid, search, send)
        }
        if (!state.pending && !state.cooling) {
            CatalogueActions(send) {
                scope.launch {
                    grid.scrollToItem(0)
                    search.requestFocus()
                }
            }
        }
    }
}

@Composable
private fun CatalogueActions(
    send: (ProductAction) -> Unit,
    manual: () -> Unit,
) {
    val colors = LocalBrand.current
    Row(
        modifier = Modifier.fillMaxWidth().padding(horizontal = Scale.gap, vertical = Scale.sm),
        horizontalArrangement = Arrangement.SpaceBetween,
        verticalAlignment = Alignment.CenterVertically,
    ) {
        ScanButton(enabled = true, send = send, manual = manual, modifier = Modifier.padding(end = Scale.field))
        ExtendedFloatingActionButton(
            onClick = { send(ProductAction.Add) },
            modifier = Modifier.weight(1f, fill = false).testTag("add-product"),
            containerColor = colors.primary,
            contentColor = colors.primaryFg,
            icon = { Icon(painterResource(R.drawable.ic_add), null) },
            text = { Text(stringResource(R.string.product_add_new_product)) },
        )
    }
}

@Composable
private fun CatalogueHeader(
    search: FocusRequester,
    state: ProductsState,
    send: (ProductAction) -> Unit,
) {
    val colors = LocalBrand.current
    Surface(color = colors.surface) {
        Column(Modifier.fillMaxWidth().padding(horizontal = Scale.gap, vertical = Scale.sm)) {
            FlowRow(
                modifier = Modifier.fillMaxWidth(),
                horizontalArrangement = Arrangement.SpaceBetween,
            ) {
                Row(
                    modifier = Modifier.heightIn(min = Scale.target),
                    verticalAlignment = Alignment.CenterVertically,
                    horizontalArrangement = Arrangement.spacedBy(Scale.sm),
                ) {
                    Heading(R.string.nav_products)
                    state.total?.let {
                        Text(
                            NumberFormat.getIntegerInstance().format(it),
                            style = MaterialTheme.typography.titleMedium,
                            color = colors.muted,
                        )
                    }
                }
                if (!state.pending) CatalogueFilter(state, send)
            }
            if (!state.pending) {
                CompositionLocalProvider(LocalBusy provides state.cooling) {
                    key(state.barcodeRevision) {
                        Box(Modifier.fillMaxWidth().focusRequester(search)) {
                            Input(R.string.product_name_or_barcode, state.search, tag = "product-search") {
                                send(ProductAction.Search(it))
                            }
                        }
                    }
                }
            }
        }
    }
    HorizontalDivider(color = colors.border)
}

@Composable
private fun CatalogueFilter(
    state: ProductsState,
    send: (ProductAction) -> Unit,
) {
    var expanded by rememberSaveable { mutableStateOf(false) }
    val label = stringResource(R.string.product_filters)
    val active = stringResource(state.filter.label)
    Box {
        FilledTonalButton(
            onClick = { expanded = true },
            enabled = !state.cooling,
            modifier =
                Modifier.heightIn(min = Scale.target).testTag("product-filter").semantics {
                    contentDescription = label
                    stateDescription = active
                },
        ) {
            Text(active)
            Icon(
                painterResource(R.drawable.ic_chevron_right),
                contentDescription = null,
                modifier = Modifier.padding(start = Scale.sm).size(Scale.icon).rotate(90f),
            )
        }
        DropdownMenu(expanded = expanded && !state.cooling, onDismissRequest = { expanded = false }) {
            ProductFilter.entries.forEach { option ->
                val current = state.filter == option
                DropdownMenuItem(
                    text = { Text(stringResource(option.label)) },
                    modifier = Modifier.semantics { selected = current },
                    trailingIcon = {
                        if (current) {
                            Icon(painterResource(R.drawable.ic_check_circle), null, tint = LocalBrand.current.primaryInk)
                        }
                    },
                    onClick = {
                        expanded = false
                        if (!current) send(ProductAction.Filter(option))
                    },
                )
            }
        }
    }
}

@Composable
private fun ProductGrid(
    state: ProductsState,
    wide: Boolean,
    grid: LazyGridState,
    search: FocusRequester,
    send: (ProductAction) -> Unit,
) {
    LazyVerticalGrid(
        state = grid,
        columns = GridCells.Fixed(if (wide) 2 else 1),
        modifier = Modifier.fillMaxSize().testTag("catalogue"),
        contentPadding = PaddingValues(bottom = Scale.field),
        horizontalArrangement = Arrangement.spacedBy(Scale.field),
        verticalArrangement = Arrangement.spacedBy(Scale.sm),
    ) {
        item(span = { GridItemSpan(maxLineSpan) }) { Column { CatalogueHeader(search, state, send) } }
        if (state.pending || state.saved != null || state.error != null || state.total == 0) {
            item(span = { GridItemSpan(maxLineSpan) }) {
                ProductNotices(state, send)
            }
        }
        itemsIndexed(state.rows, key = { _, product -> product.id }) { index, product ->
            val left = !wide || index % 2 == 0
            val right = !wide || index % 2 != 0
            val inset = Modifier.padding(start = if (left) Scale.field else Scale.none, end = if (right) Scale.field else Scale.none)
            Box(inset) { ProductCard(product) }
        }
        item(span = { GridItemSpan(maxLineSpan) }) { ProductFooter(state, send) }
    }
}

@Composable
private fun ProductNotices(
    state: ProductsState,
    send: (ProductAction) -> Unit,
) {
    Column(Modifier.padding(horizontal = Scale.field), verticalArrangement = Arrangement.spacedBy(Scale.sm)) {
        if (state.pending) {
            Notice(R.string.party_save_unknown, Tone.Warning)
            state.edit?.draft?.let {
                Detail(R.string.recovery_draft, it.name)
                Text(it.barcode, style = MaterialTheme.typography.bodyMedium, color = LocalBrand.current.ink2)
            }
        }
        if (state.pending && state.rows.isNotEmpty()) {
            Text(stringResource(R.string.recovery_matches), style = MaterialTheme.typography.titleSmall)
        }
        state.saved?.let {
            Notice(R.string.product_saved, Tone.Success)
            Text(it, color = LocalBrand.current.ink)
        }
        state.error?.let {
            Notice(it.messageId, Tone.Error)
            Action(R.string.retry, Style.Secondary, enabled = state.canRefresh, tag = "product-retry") {
                send(ProductAction.Refresh)
            }
        }
        if (state.total == 0 && state.error == null && !state.loading) {
            val empty = state.search.isBlank() && state.filter == ProductFilter.All
            if (state.pending) {
                Text(stringResource(R.string.product_empty))
            } else {
                Notice(if (empty) R.string.product_no_items_found else R.string.product_empty)
            }
        }
    }
}

@Composable
private fun ProductFooter(
    state: ProductsState,
    send: (ProductAction) -> Unit,
) {
    Column(Modifier.padding(horizontal = Scale.field), verticalArrangement = Arrangement.spacedBy(Scale.sm)) {
        if (state.page > 1 || state.hasNext) {
            Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.SpaceBetween) {
                TextButton(enabled = state.canRefresh && state.page > 1, onClick = { send(ProductAction.Page(state.page - 1)) }) {
                    Text(stringResource(R.string.product_prev))
                }
                TextButton(enabled = state.canRefresh && state.hasNext, onClick = { send(ProductAction.Page(state.page + 1)) }) {
                    Text(stringResource(R.string.product_next))
                }
            }
        }
        if (state.pending && state.total != null && state.canRefresh && state.error == null) {
            if (state.rows.isNotEmpty()) Action(R.string.party_found) { send(ProductAction.Found) }
            if (!state.hasNext) {
                val style = if (state.rows.isEmpty()) Style.Primary else Style.Outlined
                Action(R.string.party_review_retry, style) { send(ProductAction.Review) }
            }
        }
    }
}

@Composable
private fun ProductCard(product: Product) {
    val colors = LocalBrand.current
    var expanded by rememberSaveable { mutableStateOf(false) }
    Surface(onClick = { expanded = !expanded }, shape = Scale.card, color = colors.surface, contentColor = colors.ink) {
        Column(Modifier.padding(Scale.cardPad), verticalArrangement = Arrangement.spacedBy(Scale.sm)) {
            val largeText = LocalDensity.current.fontScale > 1.3f
            FlowRow(
                modifier = Modifier.fillMaxWidth(),
                horizontalArrangement = Arrangement.SpaceBetween,
                verticalArrangement = Arrangement.spacedBy(Scale.xs),
                maxItemsInEachRow = if (largeText) 1 else 2,
            ) {
                Text(product.name, style = MaterialTheme.typography.titleSmall)
                product.unitPrice?.let {
                    val price = NumberFormat.getCurrencyInstance(Locale.forLanguageTag("en-IN")).format(it)
                    val priceLabel = stringResource(R.string.product_unit_price)
                    Text(
                        price,
                        style = MaterialTheme.typography.titleSmall,
                        color = colors.primaryInk,
                        modifier = Modifier.spokenValue(priceLabel, price),
                    )
                }
            }
            Text(product.barcode, style = MaterialTheme.typography.bodySmall, color = colors.ink2)
            FlowRow(
                modifier = Modifier.fillMaxWidth(),
                horizontalArrangement = Arrangement.SpaceBetween,
                verticalArrangement = Arrangement.spacedBy(Scale.xs),
            ) {
                val quantity = product.currentStock.stripTrailingZeros().toPlainString() + " " + product.uom
                val stockLabel = stringResource(R.string.product_current_stock)
                Text(
                    quantity,
                    Modifier.align(Alignment.CenterVertically).spokenValue(stockLabel, quantity),
                    style = MaterialTheme.typography.labelLarge,
                )
                StockPill(product)
            }
            if (expanded) {
                HorizontalDivider(color = colors.border)
                Detail(R.string.product_unit, product.uom)
                Detail(R.string.product_hsn, product.hsnCode.orEmpty())
                Detail(R.string.product_description, product.description.orEmpty())
            }
        }
    }
}

// Use text semantics so the clickable card merges the values with the product name and barcode.
private fun Modifier.spokenValue(
    label: String,
    value: String,
) = clearAndSetSemantics { text = AnnotatedString("$label, $value") }

@Composable
private fun StockPill(product: Product) {
    val colors = LocalBrand.current
    val (label, background, foreground) =
        when {
            !product.isActive -> Triple(R.string.common_inactive, colors.surface2, colors.ink2)
            product.stockStatus == "critical" -> Triple(R.string.product_out_of_stock, colors.dangerBg, colors.dangerFg)
            product.stockStatus == "runningLow" -> Triple(R.string.product_low_stock, colors.warnBg, colors.warnFg)
            else -> Triple(R.string.product_in_stock, colors.successBg, colors.successFg)
        }
    Surface(shape = Scale.pill, color = background, contentColor = foreground) {
        Text(
            stringResource(label),
            Modifier.padding(horizontal = Scale.field, vertical = Scale.xs),
            style = MaterialTheme.typography.labelMedium,
        )
    }
}
