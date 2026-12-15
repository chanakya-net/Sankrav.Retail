package com.sankrav.retail.features.products

import androidx.compose.foundation.horizontalScroll
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.lazy.grid.GridCells
import androidx.compose.foundation.lazy.grid.GridItemSpan
import androidx.compose.foundation.lazy.grid.LazyVerticalGrid
import androidx.compose.foundation.lazy.grid.itemsIndexed
import androidx.compose.foundation.rememberScrollState
import androidx.compose.material3.ExtendedFloatingActionButton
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
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.CustomAccessibilityAction
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.compose.ui.semantics.customActions
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.semantics.text
import androidx.compose.ui.text.AnnotatedString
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
import com.sankrav.retail.theme.LocalBrand
import com.sankrav.retail.theme.Scale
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
            ProductGrid(state, wide, send)
        }
        if (!state.pending && !state.cooling) CatalogueActions(send)
    }
}

@Composable
private fun CatalogueActions(send: (ProductAction) -> Unit) {
    val colors = LocalBrand.current
    Row(
        modifier = Modifier.fillMaxWidth().padding(horizontal = Scale.gap, vertical = Scale.sm),
        horizontalArrangement = Arrangement.SpaceBetween,
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Surface(shape = Scale.pill, color = colors.primarySoft, contentColor = colors.primaryInk) {
            ScanButton(enabled = true, send = send)
        }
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
    state: ProductsState,
    send: (ProductAction) -> Unit,
) {
    val colors = LocalBrand.current
    Surface(color = colors.surface) {
        Column(Modifier.fillMaxWidth().padding(horizontal = Scale.gap, vertical = Scale.sm)) {
            Row(
                modifier = Modifier.padding(vertical = Scale.xs),
                verticalAlignment = Alignment.CenterVertically,
                horizontalArrangement = Arrangement.spacedBy(Scale.sm),
            ) {
                Heading(R.string.nav_products)
                state.total?.let {
                    Surface(shape = Scale.pill, color = colors.primarySoft, contentColor = colors.primaryInk) {
                        Text(
                            NumberFormat.getIntegerInstance().format(it),
                            Modifier.padding(horizontal = Scale.field, vertical = Scale.xs),
                            style = MaterialTheme.typography.labelLarge,
                        )
                    }
                }
            }
            if (!state.pending) {
                CompositionLocalProvider(LocalBusy provides state.cooling) {
                    key(state.barcodeRevision) {
                        Input(R.string.product_name_or_barcode, state.search, tag = "product-search") {
                            send(ProductAction.Search(it))
                        }
                    }
                    Row(Modifier.padding(top = Scale.sm).horizontalScroll(rememberScrollState())) {
                        ChoiceChips(ProductFilter.entries.map { stringResource(it.label) }, state.filter.ordinal) {
                            send(ProductAction.Filter(ProductFilter.entries[it]))
                        }
                    }
                }
            }
        }
    }
    HorizontalDivider(color = colors.border)
}

@Composable
private fun ProductGrid(
    state: ProductsState,
    wide: Boolean,
    send: (ProductAction) -> Unit,
) {
    LazyVerticalGrid(
        columns = GridCells.Fixed(if (wide) 2 else 1),
        modifier = Modifier.fillMaxSize().testTag("catalogue"),
        contentPadding = PaddingValues(bottom = Scale.field),
        horizontalArrangement = Arrangement.spacedBy(Scale.field),
        verticalArrangement = Arrangement.spacedBy(Scale.sm),
    ) {
        item(span = { GridItemSpan(maxLineSpan) }) { Column { CatalogueHeader(state, send) } }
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
            state.edit?.draft?.let { Text(it.name + " · " + it.barcode, color = LocalBrand.current.ink) }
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
        if (state.total == 0 && state.error == null) {
            val empty = state.search.isBlank() && state.filter == ProductFilter.All
            Notice(if (empty) R.string.product_no_items_found else R.string.product_empty)
        }
    }
}

@Composable
private fun ProductFooter(
    state: ProductsState,
    send: (ProductAction) -> Unit,
) {
    Column(Modifier.padding(horizontal = Scale.field)) {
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
            if (!state.hasNext) Action(R.string.party_review_retry) { send(ProductAction.Review) }
        }
    }
}

@Composable
private fun ProductCard(product: Product) {
    val colors = LocalBrand.current
    var expanded by rememberSaveable { mutableStateOf(false) }
    Surface(onClick = { expanded = !expanded }, shape = Scale.card, color = colors.surface, contentColor = colors.ink) {
        Column(Modifier.padding(Scale.cardPad), verticalArrangement = Arrangement.spacedBy(Scale.field)) {
            Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(Scale.field)) {
                Surface(Modifier.size(Scale.badge), shape = Scale.corner, color = colors.primarySoft, contentColor = colors.primaryInk) {
                    Box(contentAlignment = Alignment.Center) {
                        Icon(painterResource(R.drawable.ic_inventory), null, Modifier.size(Scale.iconLg))
                    }
                }
                Column(Modifier.weight(1f)) {
                    Text(product.name, style = MaterialTheme.typography.titleSmall)
                    Text(product.barcode, style = MaterialTheme.typography.bodySmall, color = colors.muted)
                }
                product.unitPrice?.let {
                    val price = NumberFormat.getCurrencyInstance(Locale.forLanguageTag("en-IN")).format(it)
                    val priceLabel = stringResource(R.string.product_unit_price)
                    Text(
                        price,
                        style = MaterialTheme.typography.titleSmall,
                        color = colors.primaryInk,
                        modifier = Modifier.weight(0.6f).spokenValue(priceLabel, price),
                        textAlign = androidx.compose.ui.text.style.TextAlign.End,
                    )
                }
            }
            Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(Scale.sm)) {
                val quantity = product.currentStock.stripTrailingZeros().toPlainString() + " " + product.uom
                val stockLabel = stringResource(R.string.product_current_stock)
                Text(
                    quantity,
                    Modifier.weight(1f).spokenValue(stockLabel, quantity),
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
