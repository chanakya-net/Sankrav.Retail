package com.sankrav.retail.features.dashboard

import androidx.annotation.DrawableRes
import androidx.annotation.StringRes
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.WindowInsets
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Badge
import androidx.compose.material3.BadgedBox
import androidx.compose.material3.DrawerState
import androidx.compose.material3.ExtendedFloatingActionButton
import androidx.compose.material3.FloatingActionButton
import androidx.compose.material3.FloatingActionButtonDefaults
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.ModalDrawerSheet
import androidx.compose.material3.ModalNavigationDrawer
import androidx.compose.material3.NavigationBar
import androidx.compose.material3.NavigationBarItem
import androidx.compose.material3.NavigationBarItemDefaults
import androidx.compose.material3.NavigationRail
import androidx.compose.material3.NavigationRailItem
import androidx.compose.material3.NavigationRailItemDefaults
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.Dp
import com.sankrav.retail.R
import com.sankrav.retail.ShellAction
import com.sankrav.retail.theme.DashboardType
import com.sankrav.retail.theme.LocalBrand
import com.sankrav.retail.theme.MonogramBadge
import com.sankrav.retail.theme.Scale
import kotlinx.coroutines.launch

internal data class CompactChrome(
    val drawer: DrawerState,
    val width: Dp,
    val shop: String,
    val subtitle: String,
    @param:StringRes val destination: Int,
    val loading: Boolean,
    val role: String? = null,
    val attention: AttentionLevel = AttentionLevel.None,
    val hideBottomBar: Boolean = false,
)

private data class RailDestination(
    @param:StringRes val label: Int,
    @param:DrawableRes val icon: Int,
    val group: Int?,
    val shellAction: ShellAction? = null,
)

private val railItems =
    listOf(
        RailDestination(R.string.dashboard_title, R.drawable.ic_dashboard, group = 0),
        RailDestination(R.string.nav_sales, R.drawable.ic_sales, group = R.string.nav_sales),
        RailDestination(R.string.nav_inventory, R.drawable.ic_inventory, group = R.string.nav_inventory),
        RailDestination(R.string.nav_purchasing, R.drawable.ic_purchasing, group = R.string.nav_purchasing),
        RailDestination(R.string.nav_finance, R.drawable.ic_finance, group = R.string.nav_finance),
        RailDestination(R.string.nav_shop_settings, R.drawable.ic_shop_settings, group = R.string.nav_shop_settings),
        RailDestination(R.string.appearance, R.drawable.preferences, group = null, shellAction = ShellAction.Settings),
    )

internal data class RailCallbacks(
    val onNewSale: () -> Unit,
    val onHome: () -> Unit,
    val onExpandGroup: (Int) -> Unit,
    val onShell: (ShellAction) -> Unit,
)

@Composable
internal fun DashboardNavigationRail(
    @StringRes destination: Int,
    attention: AttentionLevel,
    callbacks: RailCallbacks,
) {
    val colors = LocalBrand.current
    val activeGroup = groupForDestination(destination)
    val itemColors =
        NavigationRailItemDefaults.colors(
            selectedIconColor = colors.primaryInk,
            selectedTextColor = colors.primaryInk,
            indicatorColor = colors.primarySoft,
            unselectedIconColor = colors.muted,
            unselectedTextColor = colors.muted,
        )
    NavigationRail(
        modifier = Modifier.fillMaxSize(),
        containerColor = colors.rail,
        windowInsets = WindowInsets(0),
        header = {
            FloatingActionButton(
                onClick = callbacks.onNewSale,
                modifier = Modifier.padding(top = Scale.sm).size(Scale.railFab).testTag("dashboard-new-sale"),
                shape = Scale.tile,
                containerColor = colors.primary,
                contentColor = colors.primaryFg,
                elevation = FloatingActionButtonDefaults.elevation(defaultElevation = Scale.none),
            ) {
                Icon(
                    painter = painterResource(R.drawable.ic_add),
                    contentDescription = stringResource(R.string.dashboard_action_new_sale),
                    modifier = Modifier.size(Scale.iconLg),
                )
            }
        },
    ) {
        Column(
            modifier = Modifier.fillMaxSize().verticalScroll(rememberScrollState()),
            horizontalAlignment = Alignment.CenterHorizontally,
        ) {
            railItems.forEach { item ->
                val selected = item.group != null && item.group == activeGroup
                val dot = if (item.group == R.string.nav_shop_settings) attention else AttentionLevel.None
                NavigationRailItem(
                    selected = selected,
                    onClick = {
                        val shell = item.shellAction
                        when {
                            shell != null -> callbacks.onShell(shell)
                            item.group == 0 -> callbacks.onHome()
                            item.group != null -> callbacks.onExpandGroup(item.group)
                        }
                    },
                    icon = { BadgedNavIcon(item.icon, null, dot) },
                    label = {
                        Text(
                            text = stringResource(item.label),
                            style = if (selected) DashboardType.microStrong else DashboardType.micro,
                            textAlign = TextAlign.Center,
                            maxLines = 2,
                            overflow = TextOverflow.Ellipsis,
                        )
                    },
                    colors = itemColors,
                )
            }
        }
    }
}

@Composable
private fun BadgedNavIcon(
    @DrawableRes icon: Int,
    contentDescription: String?,
    dot: AttentionLevel,
) {
    val colors = LocalBrand.current
    BadgedBox(
        badge = {
            if (dot != AttentionLevel.None) {
                Badge(containerColor = if (dot == AttentionLevel.Danger) colors.danger else colors.warn)
            }
        },
    ) {
        Icon(painter = painterResource(icon), contentDescription = contentDescription, modifier = Modifier.size(Scale.icon))
    }
}

@Composable
internal fun CompactDashboard(
    chrome: CompactChrome,
    menu: @Composable () -> Unit,
    onRefresh: () -> Unit,
    onNavigate: (Int) -> Unit,
    content: @Composable () -> Unit,
) {
    val scope = rememberCoroutineScope()
    val colors = LocalBrand.current
    val showDashboardBar = chrome.destination == R.string.dashboard_title
    ModalNavigationDrawer(
        drawerState = chrome.drawer,
        drawerContent = {
            ModalDrawerSheet(
                drawerState = chrome.drawer,
                modifier = Modifier.width((chrome.width - Scale.target).coerceIn(Scale.none, Scale.compact)),
                windowInsets = WindowInsets(0),
                drawerContainerColor = colors.rail,
            ) { menu() }
        },
    ) {
        Scaffold(
            containerColor = colors.bg,
            contentWindowInsets = WindowInsets(0),
            topBar = {
                if (showDashboardBar) {
                    DashboardBar(chrome.shop, chrome.subtitle, chrome.loading, onRefresh)
                }
            },
            bottomBar = {
                if (!chrome.hideBottomBar) {
                    CompactBottomBar(
                        chrome = chrome,
                        onNavigate = onNavigate,
                        onOpenMenu = { scope.launch { chrome.drawer.open() } },
                    )
                }
            },
            floatingActionButton = {
                if (showDashboardBar) {
                    ExtendedFloatingActionButton(
                        onClick = { onNavigate(R.string.dashboard_action_new_sale) },
                        modifier = Modifier.testTag("dashboard-new-sale"),
                        containerColor = colors.primary,
                        contentColor = colors.primaryFg,
                        icon = { Icon(painterResource(R.drawable.ic_sales), null, Modifier.size(Scale.icon)) },
                        text = { Text(stringResource(R.string.dashboard_action_new_sale), style = DashboardType.bodyStrong) },
                    )
                }
            },
        ) { innerPadding ->
            Column(Modifier.fillMaxSize().padding(innerPadding)) {
                content()
            }
        }
    }
}

private data class BottomNavTab(
    @param:StringRes val label: Int,
    @param:DrawableRes val icon: Int,
    @param:StringRes val destination: Int?,
    val dot: AttentionLevel = AttentionLevel.None,
    val tag: String? = null,
)

private fun bottomNavTabs(
    role: String?,
    attention: AttentionLevel,
): List<BottomNavTab> {
    val isOwner = role.equals("Owner", ignoreCase = true)
    val isManager = isOwner || role.equals("Manager", ignoreCase = true)
    val second =
        if (isManager) {
            BottomNavTab(R.string.nav_customers, R.drawable.ic_users, R.string.nav_customers)
        } else {
            BottomNavTab(R.string.nav_sales_history, R.drawable.ic_sales, R.string.nav_sales_history)
        }
    val third =
        if (isOwner) {
            BottomNavTab(R.string.nav_suppliers, R.drawable.ic_truck, R.string.nav_suppliers)
        } else {
            BottomNavTab(R.string.nav_tills, R.drawable.ic_banknote, R.string.nav_tills)
        }
    return listOf(
        BottomNavTab(R.string.dashboard_title, R.drawable.ic_dashboard, R.string.dashboard_title),
        second,
        third,
        BottomNavTab(R.string.nav_subscription, R.drawable.ic_credit_card, R.string.nav_subscription, attention),
        BottomNavTab(R.string.nav_more, R.drawable.ic_menu, null, tag = "dashboard-menu"),
    )
}

@Composable
private fun CompactBottomBar(
    chrome: CompactChrome,
    onNavigate: (Int) -> Unit,
    onOpenMenu: () -> Unit,
) {
    val colors = LocalBrand.current
    val tabs = bottomNavTabs(chrome.role, chrome.attention)
    val hiddenFromA11y = if (chrome.drawer.isOpen) Modifier.clearAndSetSemantics {} else Modifier
    val itemColors =
        NavigationBarItemDefaults.colors(
            selectedIconColor = colors.primaryInk,
            selectedTextColor = colors.primaryInk,
            indicatorColor = colors.primarySoft,
            unselectedIconColor = colors.muted,
            unselectedTextColor = colors.muted,
        )
    Column(hiddenFromA11y) {
        HorizontalDivider(color = colors.border)
        NavigationBar(
            containerColor = colors.surface,
            tonalElevation = Scale.none,
            windowInsets = WindowInsets(0),
        ) {
            tabs.forEach { tab ->
                val selected = tab.destination != null && chrome.destination == tab.destination
                val menuDesc = if (tab.destination == null) stringResource(R.string.nav_menu) else null
                NavigationBarItem(
                    selected = selected,
                    onClick = { if (tab.destination != null) onNavigate(tab.destination) else onOpenMenu() },
                    modifier = if (tab.tag != null) Modifier.testTag(tab.tag) else Modifier,
                    icon = { BadgedNavIcon(tab.icon, menuDesc, tab.dot) },
                    label = {
                        Text(
                            text = stringResource(tab.label),
                            style = if (selected) DashboardType.microStrong else DashboardType.micro,
                            maxLines = 1,
                            overflow = TextOverflow.Ellipsis,
                        )
                    },
                    alwaysShowLabel = true,
                    colors = itemColors,
                )
            }
        }
    }
}

@Composable
private fun DashboardBar(
    shop: String,
    subtitle: String,
    loading: Boolean,
    onRefresh: () -> Unit,
) {
    val colors = LocalBrand.current
    Column {
        Surface(color = colors.surface) {
            Row(
                modifier = Modifier.fillMaxWidth().padding(horizontal = Scale.field, vertical = Scale.sm),
                verticalAlignment = Alignment.CenterVertically,
                horizontalArrangement = Arrangement.spacedBy(Scale.sm),
            ) {
                MonogramBadge(shop)
                Column(Modifier.weight(1f)) {
                    Text(
                        text = shop,
                        style = DashboardType.sectionTitle,
                        color = colors.ink,
                        maxLines = 1,
                        overflow = TextOverflow.Ellipsis,
                    )
                    Text(
                        text = subtitle,
                        style = DashboardType.micro,
                        color = colors.muted,
                        maxLines = 1,
                        overflow = TextOverflow.Ellipsis,
                    )
                }
                IconButton(
                    onClick = onRefresh,
                    enabled = !loading,
                    modifier = Modifier.size(Scale.target).testTag("dashboard-refresh"),
                ) {
                    Icon(painterResource(R.drawable.ic_refresh), stringResource(R.string.refresh), tint = colors.ink)
                }
            }
        }
        HorizontalDivider(color = colors.border)
    }
}

@Composable
internal fun ExpandedDashboardBar(
    shop: String,
    subtitle: String,
    dashboard: DashboardState,
    showPeriod: Boolean,
    onPeriod: (DashboardPeriod) -> Unit,
    onRefresh: () -> Unit,
) {
    val colors = LocalBrand.current
    Column {
        Surface(color = colors.surface) {
            Row(
                modifier = Modifier.fillMaxWidth().padding(horizontal = Scale.cardPad, vertical = Scale.sm),
                verticalAlignment = Alignment.CenterVertically,
                horizontalArrangement = Arrangement.spacedBy(Scale.field),
            ) {
                MonogramBadge(shop)
                Column(Modifier.weight(1f)) {
                    Text(
                        text = shop,
                        style = DashboardType.sectionTitle,
                        color = colors.ink,
                        maxLines = 1,
                        overflow = TextOverflow.Ellipsis,
                    )
                    Text(
                        text = subtitle,
                        style = DashboardType.micro,
                        color = colors.muted,
                        maxLines = 1,
                        overflow = TextOverflow.Ellipsis,
                    )
                }
                if (showPeriod) {
                    PeriodTogglePill(
                        period = dashboard.period,
                        onSelect = onPeriod,
                        modifier = Modifier.width(Scale.periodBarWidth),
                    )
                }
                IconButton(
                    onClick = onRefresh,
                    enabled = !dashboard.loading,
                    modifier = Modifier.size(Scale.target).testTag("dashboard-refresh"),
                ) {
                    Icon(painterResource(R.drawable.ic_refresh), stringResource(R.string.refresh), tint = colors.ink)
                }
            }
        }
        HorizontalDivider(color = colors.border)
    }
}
