package com.sankrav.retail.features.dashboard

import androidx.annotation.DrawableRes
import androidx.annotation.StringRes
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.WindowInsets
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.DrawerState
import androidx.compose.material3.ExtendedFloatingActionButton
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.ModalDrawerSheet
import androidx.compose.material3.ModalNavigationDrawer
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.Role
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
        RailDestination(R.string.appearance, R.drawable.preferences, group = null, shellAction = ShellAction.Settings),
    )

@Composable
internal fun DashboardNavigationRail(
    onNewSale: () -> Unit,
    onExpandGroup: (Int) -> Unit,
    onShell: (ShellAction) -> Unit,
) {
    val colors = LocalBrand.current
    Column(
        modifier =
            Modifier
                .fillMaxSize()
                .background(colors.rail)
                .verticalScroll(rememberScrollState())
                .padding(horizontal = Scale.xs, vertical = Scale.field),
        horizontalAlignment = Alignment.CenterHorizontally,
        verticalArrangement = Arrangement.spacedBy(Scale.sm),
    ) {
        Surface(
            modifier = Modifier.size(Scale.railFab).testTag("dashboard-new-sale"),
            shape = Scale.tile,
            color = colors.primary,
            contentColor = colors.primaryFg,
            onClick = onNewSale,
        ) {
            Box(contentAlignment = Alignment.Center) {
                Icon(
                    painter = painterResource(R.drawable.ic_add),
                    contentDescription = stringResource(R.string.dashboard_action_new_sale),
                    modifier = Modifier.size(Scale.iconLg),
                )
            }
        }
        railItems.forEachIndexed { index, item ->
            val selected = index == 0
            RailButton(
                label = item.label,
                icon = item.icon,
                selected = selected,
                onClick = {
                    val shell = item.shellAction
                    if (shell != null) {
                        onShell(shell)
                    } else if (item.group != null && item.group != 0) {
                        onExpandGroup(item.group)
                    }
                },
            )
        }
    }
}

@Composable
private fun RailButton(
    @StringRes label: Int,
    @DrawableRes icon: Int,
    selected: Boolean,
    onClick: () -> Unit,
) {
    val colors = LocalBrand.current
    val tint = if (selected) colors.primaryInk else colors.muted
    Column(
        modifier =
            Modifier
                .fillMaxWidth()
                .clip(Scale.corner)
                .clickable(role = Role.Tab, onClick = onClick)
                .padding(vertical = Scale.xs),
        horizontalAlignment = Alignment.CenterHorizontally,
        verticalArrangement = Arrangement.spacedBy(Scale.pillPad),
    ) {
        Box(
            modifier =
                Modifier
                    .width(Scale.railPillWidth)
                    .height(Scale.railPillHeight)
                    .clip(Scale.pill)
                    .background(if (selected) colors.primarySoft else colors.rail),
            contentAlignment = Alignment.Center,
        ) {
            Icon(
                painter = painterResource(icon),
                contentDescription = null,
                modifier = Modifier.size(Scale.icon),
                tint = tint,
            )
        }
        Text(
            text = stringResource(label),
            style = if (selected) DashboardType.microStrong else DashboardType.micro,
            color = tint,
            maxLines = 1,
            overflow = TextOverflow.Ellipsis,
        )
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
    ModalNavigationDrawer(
        drawerState = chrome.drawer,
        drawerContent = {
            ModalDrawerSheet(
                drawerState = chrome.drawer,
                modifier = Modifier.width((chrome.width - Scale.target).coerceIn(Scale.none, Scale.compact)),
                windowInsets = WindowInsets(0),
                drawerContainerColor = colors.surface,
            ) { menu() }
        },
    ) {
        Scaffold(
            containerColor = colors.bg,
            contentWindowInsets = WindowInsets(0),
            topBar = {
                DashboardBar(
                    shop = chrome.shop,
                    subtitle = chrome.subtitle,
                    loading = chrome.loading,
                    open = { scope.launch { chrome.drawer.open() } },
                    onRefresh = onRefresh,
                )
            },
            floatingActionButton = {
                if (chrome.destination == R.string.dashboard_title) {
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
            Box(Modifier.fillMaxSize().padding(innerPadding)) {
                content()
            }
        }
    }
}

@Composable
private fun DashboardBar(
    shop: String,
    subtitle: String,
    loading: Boolean,
    open: () -> Unit,
    onRefresh: () -> Unit,
) {
    val colors = LocalBrand.current
    Column {
        Surface(color = colors.surface) {
            Row(
                modifier = Modifier.fillMaxWidth().padding(horizontal = Scale.sm, vertical = Scale.sm),
                verticalAlignment = Alignment.CenterVertically,
                horizontalArrangement = Arrangement.spacedBy(Scale.sm),
            ) {
                IconButton(onClick = open, modifier = Modifier.size(Scale.target).testTag("dashboard-menu")) {
                    Icon(painterResource(R.drawable.ic_menu), stringResource(R.string.nav_menu), tint = colors.ink)
                }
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
    period: DashboardPeriod,
    loading: Boolean,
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
                PeriodTogglePill(
                    period = period,
                    onSelect = onPeriod,
                    modifier = Modifier.width(Scale.periodBarWidth),
                )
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
