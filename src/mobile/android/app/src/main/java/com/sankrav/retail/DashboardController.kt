package com.sankrav.retail

import com.sankrav.retail.core.ui.Problem
import com.sankrav.retail.features.dashboard.DashboardAction
import com.sankrav.retail.features.dashboard.DashboardClient
import com.sankrav.retail.features.dashboard.DashboardLoadResult
import com.sankrav.retail.features.dashboard.applyDashboardLoad
import com.sankrav.retail.features.dashboard.beginDashboardLoad
import com.sankrav.retail.features.dashboard.reduceDashboard
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Job
import kotlinx.coroutines.isActive
import kotlinx.coroutines.launch
import java.time.LocalDate

internal class DashboardController(
    private val scope: CoroutineScope,
    private val read: () -> RetailState,
    private val publish: (RetailState) -> Unit,
    private val client: () -> DashboardClient,
    private val expired: (Problem) -> Unit,
) {
    private var dashboardJob: Job? = null
    private var ui: RetailState
        get() = read()
        set(value) {
            publish(value)
        }

    fun cancel() {
        dashboardJob?.cancel()
    }

    fun dispatch(action: DashboardAction) {
        if (ui.stage != Stage.Dashboard) return
        val shop = ui.account?.activeShop ?: return
        val (next, shouldLoad) = reduceDashboard(ui.dashboard, action, LocalDate.now(shop.zone))
        if (action is DashboardAction.SelectPeriod || action is DashboardAction.SelectCustomDates) cancel()
        ui = ui.copy(dashboard = next)
        if (shouldLoad) refresh()
    }

    fun refresh() {
        val active = ui.account ?: return
        dashboardJob?.cancel()
        val shop = active.activeShop ?: return
        val (next, range) = beginDashboardLoad(shop.role, ui.dashboard, LocalDate.now(shop.zone))
        ui = ui.copy(dashboard = next)
        if (range == null) return
        dashboardJob =
            scope.launch {
                val result = client().fetch(active, range.from, range.to)
                if (!isActive || ui.account?.epoch != active.epoch || ui.account?.activeShopId != active.activeShopId) return@launch
                if (result is DashboardLoadResult.Expired) {
                    expired(result.problem)
                } else {
                    ui = ui.copy(dashboard = applyDashboardLoad(ui.dashboard, result))
                }
            }
    }
}
