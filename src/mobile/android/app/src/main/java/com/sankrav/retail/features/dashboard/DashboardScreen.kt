package com.sankrav.retail.features.dashboard

import androidx.activity.compose.BackHandler
import androidx.annotation.StringRes
import androidx.compose.foundation.Image
import androidx.compose.foundation.ScrollState
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxWithConstraints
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
import androidx.compose.material3.DrawerState
import androidx.compose.material3.DrawerValue
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.ModalDrawerSheet
import androidx.compose.material3.ModalNavigationDrawer
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.VerticalDivider
import androidx.compose.material3.rememberDrawerState
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.key
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.DpSize
import com.sankrav.retail.R
import com.sankrav.retail.RetailEvents
import com.sankrav.retail.RetailState
import com.sankrav.retail.ShellAction
import com.sankrav.retail.core.ui.Action
import com.sankrav.retail.core.ui.Heading
import com.sankrav.retail.core.ui.Style
import com.sankrav.retail.pane
import com.sankrav.retail.theme.Fold
import com.sankrav.retail.theme.HeroCard
import com.sankrav.retail.theme.LocalBrand
import com.sankrav.retail.theme.Scale
import com.sankrav.retail.theme.SectionCard
import com.sankrav.retail.theme.dashboardPanels
import kotlinx.coroutines.launch

@Composable
internal fun DashboardScreen(
    state: RetailState,
    events: RetailEvents,
    fold: Fold?,
) {
    var destination by rememberSaveable { mutableIntStateOf(R.string.dashboard_title) }
    val expanded = rememberSaveable { mutableIntStateOf(0) }
    val scroll = rememberScrollState()
    val shop = state.account?.activeShop?.shopName ?: stringResource(R.string.app_name)
    val home = { destination = R.string.dashboard_title }
    BoxWithConstraints(Modifier.fillMaxSize()) {
        val panels = dashboardPanels(DpSize(maxWidth, maxHeight), fold)
        val side = panels.companion
        val drawer = key(side == null) { rememberDrawerState(DrawerValue.Closed) }
        val scope = rememberCoroutineScope()
        val close: () -> Unit = { scope.launch { drawer.close() } }
        BackHandler(enabled = destination != R.string.dashboard_title && !drawer.isOpen, onBack = home)
        val menu = @Composable {
            DashboardMenu(
                state = state,
                destination = destination,
                expanded = expanded,
                select = {
                    destination = it
                    if (drawer.isOpen) close()
                },
                shell = { action ->
                    scope.launch {
                        if (drawer.isOpen) drawer.close()
                        events.shell(action)
                    }
                },
                close = if (side == null) close else null,
            )
        }
        val content = @Composable { DashboardPage(destination, scroll, home) }
        if (side != null) {
            Box(Modifier.pane(side)) {
                menu()
                VerticalDivider(Modifier.align(Alignment.CenterEnd), color = LocalBrand.current.border)
            }
        }
        Box(Modifier.pane(panels.form)) {
            if (side == null) {
                CompactDashboard(drawer, panels.form.right - panels.form.left, shop, menu, content)
            } else {
                content()
            }
        }
    }
}

@Composable
private fun CompactDashboard(
    drawer: DrawerState,
    width: Dp,
    shop: String,
    menu: @Composable () -> Unit,
    content: @Composable () -> Unit,
) {
    val scope = rememberCoroutineScope()
    ModalNavigationDrawer(
        drawerState = drawer,
        drawerContent = {
            ModalDrawerSheet(
                drawerState = drawer,
                modifier = Modifier.width((width - Scale.target).coerceIn(Scale.none, Scale.compact)),
                windowInsets = WindowInsets(0),
                drawerContainerColor = LocalBrand.current.surface,
            ) { menu() }
        },
    ) {
        Column {
            DashboardBar(shop) { scope.launch { drawer.open() } }
            content()
        }
    }
}

@Composable
private fun DashboardBar(
    shop: String,
    open: () -> Unit,
) {
    Surface(color = LocalBrand.current.surface) {
        Row(
            modifier = Modifier.fillMaxWidth().padding(horizontal = Scale.sm, vertical = Scale.sm),
            verticalAlignment = Alignment.CenterVertically,
            horizontalArrangement = Arrangement.spacedBy(Scale.sm),
        ) {
            IconButton(onClick = open, modifier = Modifier.size(Scale.target).testTag("dashboard-menu")) {
                Icon(painterResource(R.drawable.ic_menu), stringResource(R.string.nav_menu))
            }
            Text(
                text = shop,
                modifier = Modifier.weight(1f),
                style = MaterialTheme.typography.titleMedium,
                maxLines = 1,
                overflow = TextOverflow.Ellipsis,
            )
            Image(painterResource(R.drawable.brand_symbol), null, Modifier.size(Scale.wide))
        }
    }
    HorizontalDivider(color = LocalBrand.current.border)
}

@Composable
private fun DashboardPage(
    @StringRes destination: Int,
    scroll: ScrollState,
    home: () -> Unit,
) {
    val scrolling = if (destination == R.string.dashboard_title) scroll else rememberScrollState()
    Column(
        modifier = Modifier.fillMaxSize().verticalScroll(scrolling).padding(Scale.field),
        verticalArrangement = Arrangement.spacedBy(Scale.field),
    ) {
        if (destination == R.string.dashboard_title) {
            DashboardContent()
        } else {
            SectionCard {
                Heading(destination)
                Text(stringResource(R.string.mobile_unavailable), color = LocalBrand.current.ink2)
                Action(R.string.dashboard_title, Style.Outlined, onClick = home)
            }
        }
    }
}

@Composable
private fun DashboardContent() {
    HeroCard {
        Heading(R.string.dashboard_title)
        Text(stringResource(R.string.dashboard_subtitle), color = LocalBrand.current.primaryInk)
    }
    listOf(
        R.string.dashboard_sales_revenue,
        R.string.dashboard_invoices,
        R.string.dashboard_low_stock,
        R.string.dashboard_latest_sales,
        R.string.dashboard_attention,
    ).forEach { label -> DashboardPlaceholder(label) }
}

@Composable
private fun DashboardPlaceholder(
    @StringRes label: Int,
) {
    SectionCard(title = label, modifier = Modifier.testTag("dashboard-placeholder")) {
        Text(stringResource(R.string.mobile_unavailable), color = LocalBrand.current.ink2)
    }
}
