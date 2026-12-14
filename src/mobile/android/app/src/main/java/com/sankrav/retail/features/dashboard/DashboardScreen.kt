package com.sankrav.retail.features.dashboard

import androidx.activity.compose.BackHandler
import androidx.annotation.StringRes
import androidx.compose.foundation.ScrollState
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.DrawerValue
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.material3.Text
import androidx.compose.material3.VerticalDivider
import androidx.compose.material3.pulltorefresh.PullToRefreshBox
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
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.DpSize
import com.sankrav.retail.R
import com.sankrav.retail.RetailEvents
import com.sankrav.retail.RetailState
import com.sankrav.retail.core.ui.Action
import com.sankrav.retail.core.ui.Heading
import com.sankrav.retail.core.ui.Notice
import com.sankrav.retail.core.ui.Style
import com.sankrav.retail.core.ui.Tone
import com.sankrav.retail.pane
import com.sankrav.retail.theme.Fold
import com.sankrav.retail.theme.LocalBrand
import com.sankrav.retail.theme.Scale
import com.sankrav.retail.theme.SectionCard
import com.sankrav.retail.theme.dashboardPanels
import kotlinx.coroutines.launch

private data class PageContext(
    val state: RetailState,
    val shop: String,
    @param:StringRes val destination: Int,
    val scroll: ScrollState,
    val wideBody: Boolean,
    val showInlinePeriodBar: Boolean,
)

@Composable
private fun dashboardSubtitle(overview: DashboardOverviewDto?): String =
    if (overview != null && overview.startDate.isNotBlank() && overview.endDate.isNotBlank()) {
        formatDateRangeLabel(overview.startDate, overview.endDate)
    } else {
        stringResource(R.string.dashboard_subtitle)
    }

private fun isSlimRailMode(
    destination: Int,
    expanded: Int,
    fold: Fold?,
): Boolean = destination == R.string.dashboard_title && expanded == 0 && fold == null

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
    val dateSubtitle = dashboardSubtitle(state.dashboard.overview)
    val home = {
        destination = R.string.dashboard_title
        expanded.intValue = 0
    }
    val fontScale = LocalDensity.current.fontScale
    val useSlimRail = isSlimRailMode(destination, expanded.intValue, fold)
    BoxWithConstraints(Modifier.fillMaxSize()) {
        val panels = dashboardPanels(DpSize(maxWidth, maxHeight), fold, fontScale, slimRail = useSlimRail)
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
                    if (it == R.string.dashboard_title) expanded.intValue = 0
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
        val formWidth = panels.form.right - panels.form.left
        val wideBody = side != null && formWidth >= Scale.twoColumnMin && fontScale <= 1.35f
        val periodInHeader = side != null && destination == R.string.dashboard_title && wideBody
        val pageContext = PageContext(state, shop, destination, scroll, wideBody, !periodInHeader)
        val content = @Composable { DashboardPage(pageContext, { destination = it }, events.dashboard) }
        if (side != null) {
            DashboardSidePane(
                useSlimRail = useSlimRail && side.right - side.left <= Scale.railSlim,
                modifier = Modifier.pane(side),
                menu = menu,
                onNewSale = { destination = R.string.dashboard_action_new_sale },
                onExpandGroup = { expanded.intValue = it },
                onShell = events.shell,
            )
        }
        Box(Modifier.pane(panels.form)) {
            if (side == null) {
                val chrome = CompactChrome(drawer, formWidth, shop, dateSubtitle, destination, state.dashboard.loading)
                CompactDashboard(chrome, menu, { events.dashboard(DashboardAction.Refresh) }, { destination = it }, content)
            } else {
                ExpandedDashboardPane(shop, dateSubtitle, destination, state.dashboard, events.dashboard, content)
            }
        }
    }
}

@Composable
private fun DashboardSidePane(
    useSlimRail: Boolean,
    modifier: Modifier,
    menu: @Composable () -> Unit,
    onNewSale: () -> Unit,
    onExpandGroup: (Int) -> Unit,
    onShell: (com.sankrav.retail.ShellAction) -> Unit,
) {
    Box(modifier) {
        if (useSlimRail) {
            DashboardNavigationRail(onNewSale, onExpandGroup, onShell)
        } else {
            menu()
        }
        VerticalDivider(Modifier.align(Alignment.CenterEnd), color = LocalBrand.current.border)
    }
}

@Composable
private fun ExpandedDashboardPane(
    shop: String,
    subtitle: String,
    @StringRes destination: Int,
    dashboard: DashboardState,
    onAction: (DashboardAction) -> Unit,
    content: @Composable () -> Unit,
) {
    Column(Modifier.fillMaxSize()) {
        if (destination == R.string.dashboard_title) {
            ExpandedDashboardBar(
                shop = shop,
                subtitle = subtitle,
                period = dashboard.period,
                loading = dashboard.loading,
                onPeriod = { onAction(DashboardAction.SelectPeriod(it)) },
                onRefresh = { onAction(DashboardAction.Refresh) },
            )
        }
        content()
    }
}

@OptIn(ExperimentalMaterial3Api::class)
@Composable
private fun DashboardPage(
    context: PageContext,
    onNavigate: (Int) -> Unit,
    onAction: (DashboardAction) -> Unit,
) {
    if (context.destination != R.string.dashboard_title) {
        Column(
            modifier = Modifier.fillMaxSize().verticalScroll(rememberScrollState()).padding(Scale.field),
            verticalArrangement = Arrangement.spacedBy(Scale.field),
        ) {
            SectionCard {
                Heading(context.destination)
                Text(stringResource(R.string.mobile_unavailable), color = LocalBrand.current.ink2)
                Action(R.string.dashboard_title, Style.Outlined) { onNavigate(R.string.dashboard_title) }
            }
        }
        return
    }
    val dashboard = context.state.dashboard
    PullToRefreshBox(
        isRefreshing = dashboard.loading,
        onRefresh = { onAction(DashboardAction.Refresh) },
        modifier = Modifier.fillMaxSize(),
    ) {
        if (context.wideBody) {
            WideDashboardSplit(
                shop = context.shop,
                dashboard = dashboard,
                leftScroll = context.scroll,
                onNavigate = onNavigate,
                onAction = onAction,
            )
        } else {
            Column(
                modifier =
                    Modifier
                        .fillMaxSize()
                        .verticalScroll(context.scroll)
                        .padding(
                            start = Scale.field,
                            top = Scale.field,
                            end = Scale.field,
                            bottom = Scale.fabClearance,
                        ),
                verticalArrangement = Arrangement.spacedBy(Scale.field),
            ) {
                if (dashboard.loading) {
                    LinearProgressIndicator(Modifier.fillMaxWidth())
                }
                DashboardCompactBody(
                    shop = context.shop,
                    dashboard = dashboard,
                    showInlinePeriod = context.showInlinePeriodBar,
                    onNavigate = onNavigate,
                    onAction = onAction,
                )
            }
        }
    }
}

@Composable
private fun WideDashboardSplit(
    shop: String,
    dashboard: DashboardState,
    leftScroll: ScrollState,
    onNavigate: (Int) -> Unit,
    onAction: (DashboardAction) -> Unit,
) {
    if (dashboard.restricted) {
        Column(Modifier.fillMaxSize().padding(Scale.field)) {
            SectionCard(title = R.string.dashboard_title) { Notice(R.string.access_denied, Tone.Warning) }
        }
        return
    }
    val rightScroll = rememberScrollState()
    val overview = dashboard.overview ?: DashboardOverviewDto()
    Column(Modifier.fillMaxSize()) {
        if (dashboard.loading) {
            LinearProgressIndicator(Modifier.fillMaxWidth())
        }
        dashboard.error?.let { problem ->
            Column(Modifier.padding(horizontal = Scale.field, vertical = Scale.sm), verticalArrangement = Arrangement.spacedBy(Scale.sm)) {
                Notice(problem.messageId, Tone.Error)
                Action(R.string.retry, Style.Secondary) { onAction(DashboardAction.Refresh) }
            }
        }
        Row(
            modifier = Modifier.fillMaxSize().padding(horizontal = Scale.field, vertical = Scale.field),
            horizontalArrangement = Arrangement.spacedBy(Scale.hingeGap),
        ) {
            Column(
                modifier = Modifier.weight(0.84f).fillMaxHeight().verticalScroll(leftScroll),
                verticalArrangement = Arrangement.spacedBy(Scale.field),
            ) {
                if (dashboard.period == DashboardPeriod.Custom) {
                    PeriodFilterBar(dashboard, showPeriodToggle = false, onAction = onAction)
                }
                HeroEarningsCard(shop, overview, dashboard.detailsExpanded) { onAction(DashboardAction.ToggleDetails) }
                QuickActionsStrip(gridLayout = true, onSelect = onNavigate)
                SecondaryKpiGrid(overview)
            }
            Column(
                modifier = Modifier.weight(1f).fillMaxHeight().verticalScroll(rightScroll),
                verticalArrangement = Arrangement.spacedBy(Scale.field),
            ) {
                DashboardChartCard(
                    overview = overview,
                    mode = dashboard.chartMode,
                    selectedIndex = dashboard.selectedBarIndex,
                    onModeChange = { onAction(DashboardAction.SelectChartMode(it)) },
                    onSelectBar = { onAction(DashboardAction.SelectBar(it)) },
                )
                NeedsAttentionCard(
                    alerts = overview.alerts,
                    page = dashboard.alertsPage,
                    onPageChange = { onAction(DashboardAction.AlertsPage(it)) },
                    onOpenDestination = onNavigate,
                )
                LatestSalesCard(overview.latestSales) { onNavigate(R.string.nav_sales_history) }
            }
        }
    }
}

@Composable
private fun DashboardCompactBody(
    shop: String,
    dashboard: DashboardState,
    showInlinePeriod: Boolean,
    onNavigate: (Int) -> Unit,
    onAction: (DashboardAction) -> Unit,
) {
    if (dashboard.restricted) {
        SectionCard(title = R.string.dashboard_title) {
            Notice(R.string.access_denied, Tone.Warning)
        }
        return
    }
    dashboard.error?.let { problem ->
        Notice(problem.messageId, Tone.Error)
        Action(R.string.retry, Style.Secondary) { onAction(DashboardAction.Refresh) }
    }
    val overview = dashboard.overview ?: DashboardOverviewDto()
    PeriodFilterBar(dashboard, showPeriodToggle = showInlinePeriod, onAction = onAction)
    HeroEarningsCard(shop, overview, dashboard.detailsExpanded) { onAction(DashboardAction.ToggleDetails) }
    QuickActionsStrip(gridLayout = false, onSelect = onNavigate)
    SecondaryKpiGrid(overview)
    DashboardChartCard(
        overview = overview,
        mode = dashboard.chartMode,
        selectedIndex = dashboard.selectedBarIndex,
        onModeChange = { onAction(DashboardAction.SelectChartMode(it)) },
        onSelectBar = { onAction(DashboardAction.SelectBar(it)) },
    )
    NeedsAttentionCard(
        alerts = overview.alerts,
        page = dashboard.alertsPage,
        onPageChange = { onAction(DashboardAction.AlertsPage(it)) },
        onOpenDestination = onNavigate,
    )
    LatestSalesCard(overview.latestSales) { onNavigate(R.string.nav_sales_history) }
}
