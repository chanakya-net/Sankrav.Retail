package com.sankrav.retail.features.dashboard

import androidx.annotation.DrawableRes
import androidx.annotation.StringRes
import androidx.compose.animation.AnimatedVisibility
import androidx.compose.animation.core.animateFloatAsState
import androidx.compose.foundation.Image
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.IntrinsicSize
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.selection.selectable
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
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

internal enum class MenuAccess { AnyMember, OwnerOrManager, OwnerOnly }

internal data class MenuItemSpec(
    @param:StringRes val label: Int,
    @param:DrawableRes val icon: Int,
    val access: MenuAccess = MenuAccess.AnyMember,
)

internal data class MenuGroupSpec(
    @param:StringRes val title: Int,
    @param:DrawableRes val icon: Int,
    val items: List<MenuItemSpec>,
)

internal val allMenuGroups =
    listOf(
        MenuGroupSpec(
            R.string.nav_sales,
            R.drawable.ic_sales,
            listOf(
                MenuItemSpec(R.string.nav_sales_history, R.drawable.ic_sales),
                MenuItemSpec(R.string.nav_credit_notes, R.drawable.ic_file_text),
                MenuItemSpec(R.string.nav_customers, R.drawable.ic_users, MenuAccess.OwnerOrManager),
                MenuItemSpec(R.string.nav_offline_sales, R.drawable.ic_refresh),
            ),
        ),
        MenuGroupSpec(
            R.string.nav_inventory,
            R.drawable.ic_inventory,
            listOf(
                MenuItemSpec(R.string.nav_products, R.drawable.ic_inventory, MenuAccess.OwnerOrManager),
                MenuItemSpec(R.string.nav_services, R.drawable.ic_briefcase, MenuAccess.OwnerOrManager),
                MenuItemSpec(R.string.nav_receive_stock, R.drawable.ic_package_plus, MenuAccess.OwnerOrManager),
                MenuItemSpec(R.string.nav_stock_batches, R.drawable.ic_layers, MenuAccess.OwnerOrManager),
                MenuItemSpec(R.string.nav_stock_adjustments, R.drawable.ic_clock),
            ),
        ),
        MenuGroupSpec(
            R.string.nav_purchasing,
            R.drawable.ic_purchasing,
            listOf(
                MenuItemSpec(R.string.nav_purchase_orders, R.drawable.ic_clipboard_list),
                MenuItemSpec(R.string.nav_supplier_bills, R.drawable.ic_file_check, MenuAccess.OwnerOrManager),
                MenuItemSpec(R.string.nav_suppliers, R.drawable.ic_truck, MenuAccess.OwnerOnly),
                MenuItemSpec(R.string.nav_supplier_returns, R.drawable.ic_rotate_ccw, MenuAccess.OwnerOnly),
            ),
        ),
        MenuGroupSpec(
            R.string.nav_finance,
            R.drawable.ic_finance,
            listOf(
                MenuItemSpec(R.string.nav_tills, R.drawable.ic_banknote),
                MenuItemSpec(R.string.nav_expenses, R.drawable.ic_wallet, MenuAccess.OwnerOrManager),
                MenuItemSpec(R.string.nav_bank_accounts, R.drawable.ic_finance, MenuAccess.OwnerOnly),
                MenuItemSpec(R.string.nav_profit_loss, R.drawable.ic_trending_up, MenuAccess.OwnerOrManager),
                MenuItemSpec(R.string.nav_gst_returns, R.drawable.ic_file_spreadsheet, MenuAccess.OwnerOrManager),
                MenuItemSpec(R.string.nav_tally_export, R.drawable.ic_file_output, MenuAccess.OwnerOrManager),
            ),
        ),
        MenuGroupSpec(
            R.string.nav_shop_settings,
            R.drawable.ic_shop_settings,
            listOf(
                MenuItemSpec(R.string.nav_discount_rules, R.drawable.ic_percent, MenuAccess.OwnerOrManager),
                MenuItemSpec(R.string.nav_audit_log, R.drawable.ic_history, MenuAccess.OwnerOnly),
                MenuItemSpec(R.string.nav_subscription, R.drawable.ic_credit_card),
            ),
        ),
    )

internal fun visibleMenuGroups(role: String?): List<MenuGroupSpec> {
    val isOwner = role.equals("Owner", ignoreCase = true)
    val isManager = isOwner || role.equals("Manager", ignoreCase = true)
    return allMenuGroups.mapNotNull { group ->
        val filtered =
            group.items.filter { item ->
                when (item.access) {
                    MenuAccess.AnyMember -> true
                    MenuAccess.OwnerOrManager -> isManager
                    MenuAccess.OwnerOnly -> isOwner
                }
            }
        if (filtered.isEmpty()) null else group.copy(items = filtered)
    }
}

internal fun availableMenuGroups(role: String?): List<MenuGroupSpec> {
    val available = setOf(R.string.nav_products, R.string.nav_customers, R.string.nav_suppliers, R.string.nav_subscription)
    return visibleMenuGroups(role).mapNotNull { group ->
        val items = group.items.filter { it.label in available }
        if (items.isEmpty()) null else group.copy(items = items)
    }
}

internal fun menuIconFor(
    @StringRes destination: Int,
): Int =
    allMenuGroups.firstNotNullOfOrNull { group -> group.items.firstOrNull { it.label == destination }?.icon }
        ?: R.drawable.ic_dashboard

internal fun groupForDestination(
    @StringRes destination: Int,
): Int =
    if (destination == R.string.dashboard_title) {
        0
    } else {
        allMenuGroups.firstOrNull { group -> group.items.any { it.label == destination } }?.title ?: 0
    }

internal enum class AttentionLevel { None, Warning, Danger }

internal data class MenuChrome(
    @param:StringRes val destination: Int,
    val expanded: MutableIntState,
    val attention: AttentionLevel = AttentionLevel.None,
    val onCollapse: (() -> Unit)? = null,
)

@Composable
internal fun DashboardMenu(
    state: RetailState,
    chrome: MenuChrome,
    select: (Int) -> Unit,
    shell: (ShellAction) -> Unit,
    close: (() -> Unit)?,
) {
    val colors = LocalBrand.current
    val groups = availableMenuGroups(state.account?.activeShop?.role)
    Column(Modifier.fillMaxSize().background(colors.rail)) {
        MenuHeader(state.account?.activeShop?.shopName, close, chrome.onCollapse)
        HorizontalDivider(color = colors.border)
        Column(
            modifier = Modifier.verticalScroll(rememberScrollState()).padding(Scale.field),
            verticalArrangement = Arrangement.spacedBy(Scale.xs),
        ) {
            MenuRow(
                R.string.dashboard_title,
                R.drawable.ic_dashboard,
                rowState = MenuRowState(selected = chrome.destination == R.string.dashboard_title),
            ) {
                chrome.expanded.intValue = 0
                select(R.string.dashboard_title)
            }
            groups.forEach { group ->
                MenuGroupSection(group, chrome.destination, chrome.expanded, chrome.attention, select)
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
private fun MenuGroupSection(
    group: MenuGroupSpec,
    @StringRes destination: Int,
    expanded: MutableIntState,
    attention: AttentionLevel,
    select: (Int) -> Unit,
) {
    val open = group.title == expanded.intValue
    val containsSelected = group.items.any { it.label == destination }
    val groupDot = if (!open && group.title == R.string.nav_shop_settings) attention else AttentionLevel.None
    MenuRow(group.title, group.icon, rowState = MenuRowState(selected = containsSelected && !open, open = open, dot = groupDot)) {
        expanded.intValue = if (open) 0 else group.title
    }
    AnimatedVisibility(open) {
        SubmenuTree(group.items, destination, attention, select)
    }
}

@Composable
private fun SubmenuTree(
    items: List<MenuItemSpec>,
    @StringRes destination: Int,
    attention: AttentionLevel,
    select: (Int) -> Unit,
) {
    val colors = LocalBrand.current
    Row(
        modifier = Modifier.fillMaxWidth().height(IntrinsicSize.Min).padding(start = Scale.treeIndent, top = Scale.xs, bottom = Scale.xs),
        horizontalArrangement = Arrangement.spacedBy(Scale.sm),
    ) {
        Box(Modifier.width(Scale.strokeStrong).fillMaxHeight().background(colors.primaryBorder))
        Column(Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(Scale.xs)) {
            items.forEach { item ->
                val itemDot = if (item.label == R.string.nav_subscription) attention else AttentionLevel.None
                SubmenuRow(item, selected = destination == item.label, dot = itemDot) { select(item.label) }
            }
        }
    }
}

@Composable
private fun SubmenuRow(
    item: MenuItemSpec,
    selected: Boolean,
    dot: AttentionLevel,
    click: () -> Unit,
) {
    val colors = LocalBrand.current
    val rowBg = if (selected) colors.primarySoft else colors.rail
    val tileBg = if (selected) colors.primary else colors.primarySoft
    val tileInk = if (selected) colors.primaryFg else colors.primaryInk
    val labelColor = if (selected) colors.primaryInk else colors.ink2
    Row(
        modifier =
            Modifier
                .fillMaxWidth()
                .clip(Scale.corner)
                .background(rowBg)
                .selectable(selected, role = Role.Tab, onClick = click)
                .heightIn(min = Scale.target)
                .padding(horizontal = Scale.sm, vertical = Scale.xs),
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.spacedBy(Scale.sm),
    ) {
        if (selected) {
            Box(
                Modifier
                    .width(Scale.indicatorWidth)
                    .height(Scale.icon)
                    .clip(Scale.pill)
                    .background(colors.navActiveIndicator),
            )
        }
        Surface(modifier = Modifier.size(Scale.iconTile), shape = Scale.iconTileShape, color = tileBg) {
            Box(contentAlignment = Alignment.Center) {
                Icon(painterResource(item.icon), null, Modifier.size(Scale.iconSm), tileInk)
            }
        }
        Text(
            text = stringResource(item.label),
            modifier = Modifier.weight(1f),
            color = labelColor,
            style = if (selected) MaterialTheme.typography.labelLarge else MaterialTheme.typography.bodyMedium,
            maxLines = 2,
            overflow = TextOverflow.Ellipsis,
        )
        AttentionDot(dot)
    }
}

@Composable
internal fun AttentionDot(level: AttentionLevel) {
    if (level == AttentionLevel.None) return
    val colors = LocalBrand.current
    val dotColor = if (level == AttentionLevel.Danger) colors.danger else colors.warn
    Box(Modifier.size(Scale.attentionDot).clip(Scale.pill).background(dotColor))
}

@Composable
private fun MenuHeader(
    shop: String?,
    close: (() -> Unit)?,
    collapse: (() -> Unit)?,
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
        } else if (collapse != null) {
            IconButton(onClick = collapse, modifier = Modifier.size(Scale.target).testTag("collapse-sidebar")) {
                Icon(
                    painter = painterResource(R.drawable.ic_chevron_right),
                    contentDescription = stringResource(R.string.nav_collapse_sidebar),
                    modifier = Modifier.size(Scale.icon).rotate(180f),
                    tint = LocalBrand.current.ink2,
                )
            }
        }
    }
}

private data class MenuRowState(
    val selected: Boolean? = null,
    val open: Boolean? = null,
    val dot: AttentionLevel = AttentionLevel.None,
)

@Composable
private fun MenuRow(
    @StringRes label: Int,
    @DrawableRes icon: Int,
    modifier: Modifier = Modifier,
    rowState: MenuRowState = MenuRowState(),
    click: () -> Unit,
) {
    val colors = LocalBrand.current
    val highlighted = rowState.selected == true
    val active = highlighted || rowState.open == true
    val ink = if (active) colors.primaryInk else colors.ink
    val tint = if (active) colors.primaryInk else colors.ink2
    val interaction =
        when {
            rowState.open != null -> Modifier.disclosure(rowState.open, click)
            rowState.selected != null -> Modifier.selectable(rowState.selected, role = Role.Tab, onClick = click)
            else -> Modifier.clickable(role = Role.Button, onClick = click)
        }
    Row(
        modifier =
            modifier
                .fillMaxWidth()
                .clip(Scale.corner)
                .background(if (highlighted) colors.primarySoft else colors.rail)
                .then(interaction)
                .heightIn(min = Scale.target)
                .padding(horizontal = Scale.field, vertical = Scale.sm),
        verticalAlignment = Alignment.CenterVertically,
        horizontalArrangement = Arrangement.spacedBy(Scale.field),
    ) {
        Icon(painterResource(icon), null, Modifier.size(Scale.iconLg), tint)
        Text(
            text = stringResource(label),
            modifier = Modifier.weight(1f),
            color = ink,
            style = MaterialTheme.typography.labelLarge,
            maxLines = 1,
            overflow = TextOverflow.Ellipsis,
        )
        AttentionDot(rowState.dot)
        if (rowState.open != null) {
            val rotation by animateFloatAsState(if (rowState.open) 90f else 0f)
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
