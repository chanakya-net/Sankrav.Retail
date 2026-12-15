package com.sankrav.retail

import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.res.stringResource
import com.sankrav.retail.core.ui.Action
import com.sankrav.retail.core.ui.Notice
import com.sankrav.retail.core.ui.Style
import com.sankrav.retail.features.offline.offlineRestriction
import com.sankrav.retail.theme.AdaptiveColumns
import com.sankrav.retail.theme.LocalBrand
import com.sankrav.retail.theme.SectionCard

@Composable
internal fun WorkflowFooter(
    state: RetailState,
    events: RetailEvents,
) {
    val owner = state.account ?: return
    val logout: @Composable () -> Unit = { Action(R.string.logout, Style.Link, tag = "logout") { events.shell(ShellAction.Logout) } }
    if (state.stage is Stage.Setup) return logout()
    val actions: @Composable () -> Unit = {
        if (state.showShopFooter && owner.shops.size > 1) {
            AdaptiveColumns(
                first = { Action(R.string.switch_shop, Style.Outlined) { events.shell(ShellAction.Switch) } },
                second = { logout() },
            )
        } else {
            logout()
        }
    }
    if (state.stage is Stage.Billing || state.stage is Stage.Trial) {
        HorizontalDivider(color = LocalBrand.current.border)
        if (state.showShopFooter) {
            Text(
                stringResource(offlineRestriction(owner)),
                style = MaterialTheme.typography.bodySmall,
                color = LocalBrand.current.muted,
            )
        }
        actions()
    } else {
        SectionCard(tonal = true) {
            if (state.showShopFooter) Notice(offlineRestriction(owner))
            actions()
        }
    }
}
