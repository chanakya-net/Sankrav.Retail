package com.sankrav.retail.features.dashboard

import androidx.annotation.DrawableRes
import androidx.annotation.StringRes
import androidx.compose.animation.AnimatedVisibility
import androidx.compose.animation.core.animateFloatAsState
import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.MutableIntState
import androidx.compose.runtime.getValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.draw.rotate
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.collapse
import androidx.compose.ui.semantics.expand
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.style.TextOverflow
import com.sankrav.retail.R
import com.sankrav.retail.RetailState
import com.sankrav.retail.ShellAction
import com.sankrav.retail.theme.LocalBrand
import com.sankrav.retail.theme.Scale

private data class MenuGroup(
    @StringRes val title: Int,
    @DrawableRes val icon: Int,
    val items: List<Int>,
)

private val groups =
    listOf(
        MenuGroup(R.string.nav_sales, R.drawable.ic_sales, listOf(R.string.nav_sales_history, R.string.nav_credit_notes)),
        MenuGroup(R.string.nav_inventory, R.drawable.ic_inventory, listOf(R.string.nav_stock_batches, R.string.nav_stock_adjustments)),
        MenuGroup(
            R.string.nav_purchasing,
            R.drawable.ic_purchasing,
            listOf(R.string.nav_purchase_orders, R.string.nav_suppliers, R.string.nav_supplier_returns),
        ),
        MenuGroup(
            R.string.nav_finance,
            R.drawable.ic_finance,
            listOf(R.string.nav_expenses, R.string.nav_bank_accounts, R.string.nav_profit_loss),
        ),
        MenuGroup(R.string.nav_shop_settings, R.drawable.ic_shop_settings, listOf(R.string.nav_discount_rules, R.string.nav_subscription)),
    )

@Composable
internal fun DashboardMenu(
    state: RetailState,
    @StringRes destination: Int,
    expanded: MutableIntState,
    select: (Int) -> Unit,
    shell: (ShellAction) -> Unit,
    close: (() -> Unit)?,
) {
    val colors = LocalBrand.current
    Column(Modifier.fillMaxSize().background(colors.surface)) {
        MenuHeader(state.account?.activeShop?.shopName, close)
        HorizontalDivider(color = colors.border)
        Column(
            modifier = Modifier.verticalScroll(rememberScrollState()).padding(Scale.field),
            verticalArrangement = Arrangement.spacedBy(Scale.xs),
        ) {
            MenuRow(R.string.dashboard_title, R.drawable.ic_dashboard, selected = destination == R.string.dashboard_title) {
                expanded.intValue = 0
                select(R.string.dashboard_title)
            }
            groups.forEach { group ->
                val open = group.title == expanded.intValue
                MenuRow(group.title, group.icon, selected = destination in group.items && !open, open = open) {
                    expanded.intValue = if (open) 0 else group.title
                }
                AnimatedVisibility(open) {
                    Column(Modifier.padding(start = Scale.wide)) {
                        group.items.forEach { item ->
                            MenuRow(item, icon = null, selected = destination == item) { select(item) }
                        }
                    }
                }
            }
            HorizontalDivider(Modifier.padding(vertical = Scale.sm), color = colors.border)
            MenuRow(R.string.appearance, R.drawable.preferences) { shell(ShellAction.Settings) }
            if ((state.account?.shops?.size ?: 0) > 1) {
                MenuRow(R.string.switch_shop, R.drawable.ic_switch_shop) { shell(ShellAction.Switch) }
            }
            MenuRow(R.string.logout, R.drawable.ic_logout, modifier = Modifier.testTag("logout")) { shell(ShellAction.Logout) }
        }
    }
}

@Composable
private fun MenuHeader(
    shop: String?,
    close: (() -> Unit)?,
) {
    Row(
        modifier = Modifier.fillMaxWidth().padding(start = Scale.gutter, end = Scale.sm, top = Scale.gap, bottom = Scale.gap),
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.spacedBy(Scale.field),
    ) {
        Image(painterResource(R.drawable.brand_symbol), null, Modifier.size(Scale.symbol))
        Column(Modifier.weight(1f)) {
            Text(
                text = shop ?: stringResource(R.string.app_name),
                color = LocalBrand.current.ink,
                style = MaterialTheme.typography.titleSmall,
                maxLines = 2,
                overflow = TextOverflow.Ellipsis,
            )
            if (shop != null) {
                Text(stringResource(R.string.app_name), style = MaterialTheme.typography.bodySmall, color = LocalBrand.current.ink2)
            }
        }
        if (close != null) {
            IconButton(onClick = close, modifier = Modifier.size(Scale.target)) {
                Icon(painterResource(R.drawable.ic_close), stringResource(R.string.nav_close), tint = LocalBrand.current.ink2)
            }
        }
    }
}

@Composable
private fun MenuRow(
    @StringRes label: Int,
    @DrawableRes icon: Int?,
    modifier: Modifier = Modifier,
    selected: Boolean? = null,
    open: Boolean? = null,
    click: () -> Unit,
) {
    val colors = LocalBrand.current
    val highlighted = selected == true
    val active = highlighted || open == true
    val ink = if (active) colors.primaryInk else colors.ink
    val tint = if (active) colors.primaryInk else colors.ink2
    val interaction =
        when {
            open != null -> Modifier.disclosure(open, click)
            selected != null -> Modifier.selectable(selected, role = Role.Tab, onClick = click)
            else -> Modifier.clickable(role = Role.Button, onClick = click)
        }
    Row(
        modifier =
            modifier
                .fillMaxWidth()
                .clip(Scale.corner)
                .background(if (highlighted) colors.primarySoft else colors.surface)
                .then(interaction)
                .heightIn(min = Scale.target)
                .padding(horizontal = Scale.field, vertical = Scale.sm),
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.spacedBy(Scale.field),
    ) {
        if (icon != null) Icon(painterResource(icon), null, Modifier.size(Scale.iconLg), tint)
        Text(
            text = stringResource(label),
            modifier = Modifier.weight(1f),
            color = if (icon == null) tint else ink,
            style = if (icon == null && !highlighted) MaterialTheme.typography.bodyMedium else MaterialTheme.typography.labelLarge,
        )
        if (open != null) {
            val rotation by animateFloatAsState(if (open) 90f else 0f)
            Icon(painterResource(R.drawable.ic_chevron_right), null, Modifier.size(Scale.icon).rotate(rotation), tint)
        }
    }
}

private fun Modifier.disclosure(
    open: Boolean,
    toggle: () -> Unit,
): Modifier =
    clickable(role = Role.Button, onClick = toggle).semantics {
        val change = {
            toggle()
            true
        }
        if (open) collapse(action = change) else expand(action = change)
    }
