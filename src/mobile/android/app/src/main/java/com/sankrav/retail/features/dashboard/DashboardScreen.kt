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
import androidx.compose.runtime.LaunchedEffect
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
    expanded: Int,
    fold: Fold?,
): Boolean = expanded == 0 && fold == null

internal data class DashboardShellOptions(
    val attention: AttentionLevel = AttentionLevel.None,
    val isFocusedForm: (Int) -> Boolean = { false },
    @param:StringRes val initialDestination: Int = R.string.dashboard_title,
)

@Composable
internal fun DashboardScreen(
    state: RetailState,
    events: RetailEvents,
    fold: Fold?,
    options: DashboardShellOptions = DashboardShellOptions(),
    destinationContent: @Composable (Int, Boolean) -> Boolean = { _, _ -> false },
) {
    var selection by rememberDestination(state, options.initialDestination)
    val destination = allowedDestination(selection, state.account?.activeShop?.role)
    val expanded = rememberSaveable { mutableIntStateOf(0) }
    val scroll = rememberScrollState()
    val shop = state.account?.activeShop?.shopName ?: stringResource(R.string.app_name)
    val home = {
        selection = R.string.dashboard_title
        expanded.intValue = 0
    }
    val focusedForm = options.isFocusedForm(destination)
    LaunchedEffect(focusedForm, destination) {
        if (focusedForm) expanded.intValue = 0
    }
    val fontScale = LocalDensity.current.fontScale
    val useSlimRail = isSlimRailMode(expanded.intValue, fold)
    BoxWithConstraints(Modifier.fillMaxSize()) {
        val panels = dashboardPanels(DpSize(maxWidth, maxHeight), fold, fontScale, slimRail = useSlimRail)
        if (focusedForm) {
            val bounds = if (destination == R.string.nav_products && fold == null) panels.form.copy(left = Scale.none) else panels.form
            val wide = bounds.right - bounds.left >= Scale.twoColumnMin * fontScale.coerceAtLeast(1f)
            Box(Modifier.pane(bounds)) { check(destinationContent(destination, wide)) }
            return@BoxWithConstraints
        }
        val side = panels.companion
        val drawer = key(side == null) { rememberDrawerState(DrawerValue.Closed) }
        val scope = rememberCoroutineScope()
        val close: () -> Unit = { scope.launch { drawer.close() } }
        val collapseSidebar = collapseAction(side != null, fold) { expanded.intValue = 0 }
        BackHandler(enabled = canReturnHome(destination, drawer.isOpen, focusedForm), onBack = home)
        val menu = @Composable {
            DashboardMenu(
                state = state,
                chrome = MenuChrome(destination, expanded, options.attention, collapseSidebar),
                select = {
                    selection = it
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
        val pageContext = buildPageContext(state, shop, destination, scroll, panels, fontScale)
        val content = @Composable { DashboardPage(pageContext, { selection = it }, events.dashboard, destinationContent) }
        if (side != null) {
            val callbacks =
                RailCallbacks(
                    role = state.account?.activeShop?.role,
                    onHome = home,
                    onExpandGroup = { expanded.intValue = it },
                    onShell = events.shell,
                )
            val slim = useSlimRail && side.right - side.left <= Scale.railSlimWide
            DashboardSidePane(SidePaneConfig(slim, destination, options.attention, callbacks), Modifier.pane(side), menu)
        }
        val formArgs =
            FormPaneArgs(
                bounds = panels.form,
                compact = side == null,
                drawer = drawer,
                context = pageContext,
                options = options,
                onDashboard = events.dashboard,
                onNavigate = { selection = it },
            )
        DashboardFormPane(formArgs, menu, content)
    }
}

@Composable
private fun rememberDestination(
    state: RetailState,
    @StringRes initial: Int,
) = rememberSaveable(state.account?.sessionId, state.account?.activeShopId, state.account?.activeShop?.role) {
    mutableIntStateOf(initial)
}

@StringRes
internal fun allowedDestination(
    @StringRes selection: Int,
    role: String?,
): Int {
    if (selection == R.string.dashboard_title) return selection
    val allowed = availableMenuGroups(role).any { group -> group.items.any { it.label == selection } }
    return if (allowed) selection else R.string.dashboard_title
}

private fun collapseAction(
    hasSide: Boolean,
    fold: Fold?,
    collapse: () -> Unit,
): (() -> Unit)? = if (hasSide && fold == null) collapse else null

private fun canReturnHome(
    @StringRes destination: Int,
    drawerOpen: Boolean,
    focusedForm: Boolean,
): Boolean = destination != R.string.dashboard_title && !drawerOpen && !focusedForm

private fun buildPageContext(
    state: RetailState,
    shop: String,
    @StringRes destination: Int,
    scroll: ScrollState,
    panels: com.sankrav.retail.theme.PaneLayout,
    fontScale: Float,
): PageContext {
    val hasSide = panels.companion != null
    val formWidth = panels.form.right - panels.form.left
    val wideBody = formWidth >= Scale.twoColumnMin * fontScale.coerceAtLeast(1f) && fontScale <= 1.4f
    val periodInHeader = hasSide && destination == R.string.dashboard_title && wideBody
    return PageContext(state, shop, destination, scroll, wideBody, !periodInHeader)
}

private data class FormPaneArgs(
    val bounds: androidx.compose.ui.unit.DpRect,
    val compact: Boolean,
    val drawer: androidx.compose.material3.DrawerState,
    val context: PageContext,
    val options: DashboardShellOptions,
    val onDashboard: (DashboardAction) -> Unit,
    val onNavigate: (Int) -> Unit,
)

@Composable
private fun DashboardFormPane(
    args: FormPaneArgs,
    menu: @Composable () -> Unit,
    content: @Composable () -> Unit,
) {
    val formWidth = args.bounds.right - args.bounds.left
    val subtitle = dashboardSubtitle(args.context.state.dashboard.overview)
    Box(Modifier.pane(args.bounds)) {
        if (args.compact) {
            val chrome = buildCompactChrome(args.drawer, formWidth, args.context, args.options)
            CompactDashboard(chrome, menu, { args.onDashboard(DashboardAction.Refresh) }, args.onNavigate, content)
        } else {
            ExpandedDashboardPane(
                context = args.context,
                subtitle = subtitle,
                onAction = args.onDashboard,
                content = content,
            )
        }
    }
}

@Composable
private fun buildCompactChrome(
    drawer: androidx.compose.material3.DrawerState,
    width: androidx.compose.ui.unit.Dp,
    context: PageContext,
    options: DashboardShellOptions,
): CompactChrome {
    val shop = context.state.account?.activeShop
    return CompactChrome(
        drawer = drawer,
        width = width,
        shop = context.shop,
        subtitle = dashboardSubtitle(context.state.dashboard.overview),
        destination = context.destination,
        loading = context.state.dashboard.loading,
        role = shop?.role,
        attention = options.attention,
        hideBottomBar = options.isFocusedForm(context.destination),
    )
}

private class SidePaneConfig(
    val useSlimRail: Boolean,
    @param:StringRes val destination: Int,
    val attention: AttentionLevel,
    val railCallbacks: RailCallbacks,
)

@Composable
private fun DashboardSidePane(
    config: SidePaneConfig,
    modifier: Modifier,
    menu: @Composable () -> Unit,
) {
    Box(modifier) {
        if (config.useSlimRail) {
            DashboardNavigationRail(config.destination, config.attention, config.railCallbacks)
        } else {
            menu()
        }
        VerticalDivider(Modifier.align(Alignment.CenterEnd), color = LocalBrand.current.border)
    }
}

@Composable
private fun ExpandedDashboardPane(
    context: PageContext,
    subtitle: String,
    onAction: (DashboardAction) -> Unit,
    content: @Composable () -> Unit,
) {
    Column(Modifier.fillMaxSize()) {
        if (context.destination == R.string.dashboard_title) {
            ExpandedDashboardBar(
                shop = context.shop,
                subtitle = subtitle,
                dashboard = context.state.dashboard,
                showPeriod = !context.showInlinePeriodBar,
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
    destinationContent: @Composable (Int, Boolean) -> Boolean,
) {
    if (context.destination != R.string.dashboard_title) {
        if (destinationContent(context.destination, context.wideBody)) return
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
    onAction: (DashboardAction) -> Unit,
) {
    if (dashboard.restricted) {
        Column(Modifier.fillMaxSize().padding(Scale.field)) {
            SectionCard(title = R.string.dashboard_title) { Notice(R.string.access_denied, Tone.Warning) }
        }
        return
    }
    val rightScroll = rememberScrollState()
    val overview = dashboard.overview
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
                if (overview == null) return@Column
                HeroEarningsCard(shop, overview, dashboard.detailsExpanded) { onAction(DashboardAction.ToggleDetails) }

                SecondaryKpiGrid(overview)
            }
            Column(
                modifier = Modifier.weight(1f).fillMaxHeight().verticalScroll(rightScroll),
                verticalArrangement = Arrangement.spacedBy(Scale.field),
            ) {
                if (overview == null) return@Column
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
                )
                LatestSalesCard(overview.latestSales, overview.zone)
            }
        }
    }
}

@Composable
private fun DashboardCompactBody(
    shop: String,
    dashboard: DashboardState,
    showInlinePeriod: Boolean,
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
    PeriodFilterBar(dashboard, showPeriodToggle = showInlinePeriod, onAction = onAction)
    val overview = dashboard.overview ?: return
    HeroEarningsCard(shop, overview, dashboard.detailsExpanded) { onAction(DashboardAction.ToggleDetails) }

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
    )
    LatestSalesCard(overview.latestSales, overview.zone)
}
