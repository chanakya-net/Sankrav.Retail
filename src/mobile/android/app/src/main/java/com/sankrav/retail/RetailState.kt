package com.sankrav.retail

import com.sankrav.retail.core.session.Account
import com.sankrav.retail.core.ui.Problem
import com.sankrav.retail.features.auth.AuthAction
import com.sankrav.retail.features.auth.AuthState
import com.sankrav.retail.features.auth.AuthStep
import com.sankrav.retail.features.dashboard.DashboardAction
import com.sankrav.retail.features.dashboard.DashboardState
import com.sankrav.retail.features.parties.PartiesState
import com.sankrav.retail.features.parties.PartyAction
import com.sankrav.retail.features.products.ProductAction
import com.sankrav.retail.features.products.ProductsState
import com.sankrav.retail.features.shops.ShopAction
import com.sankrav.retail.features.shops.ShopState
import com.sankrav.retail.features.shops.ShopStep
import com.sankrav.retail.features.shops.phase
import com.sankrav.retail.features.subscription.SubscriptionAction
import com.sankrav.retail.features.subscription.SubscriptionState
import com.sankrav.retail.features.trial.BillingAction
import com.sankrav.retail.features.trial.BillingState
import com.sankrav.retail.features.trial.TrialAction
import com.sankrav.retail.features.trial.TrialState
import com.sankrav.retail.theme.Appearance

internal sealed interface Stage {
    data object Starting : Stage

    data object Dashboard : Stage

    data class Auth(
        val form: AuthState = AuthState(),
    ) : Stage

    data class Setup(
        val form: ShopState,
    ) : Stage

    data class Trial(
        val state: TrialState,
    ) : Stage

    data class Billing(
        val state: BillingState,
    ) : Stage
}

internal enum class Panel {
    Form,
    Settings,
    Deletion,
    Confirmation,
}

internal data class RetailState(
    val stage: Stage = Stage.Starting,
    val account: Account? = null,
    val appearance: Appearance? = null,
    val panel: Panel = Panel.Form,
    val phoneAvailable: Boolean = false,
    val phoneUnavailable: Boolean = false,
    val logoutIncomplete: Boolean = false,
    val busy: Boolean = false,
    val problem: Problem? = null,
    val coolingDown: Boolean = false,
    val dashboard: DashboardState = DashboardState(),
    val subscription: SubscriptionState = SubscriptionState(),
    val products: ProductsState = ProductsState(),
    val parties: PartiesState = PartiesState(),
) {
    val shopPhase get() = (stage as? Stage.Setup)?.form?.step?.phase

    val showShopFooter get() = account?.activeShop != null && stage !is Stage.Setup

    val canGoBack: Boolean
        get() =
            panel != Panel.Form ||
                when (stage) {
                    is Stage.Auth -> {
                        stage.form.step != AuthStep.Login
                    }

                    is Stage.Setup -> {
                        when (stage.form.step) {
                            ShopStep.Picker -> account?.activeShop != null
                            ShopStep.Kind, ShopStep.Reconcile, ShopStep.Support -> false
                            else -> true
                        }
                    }

                    else -> {
                        false
                    }
                }
}

internal sealed interface ShellAction {
    data object Back : ShellAction

    data object Settings : ShellAction

    data object Switch : ShellAction

    data object Delete : ShellAction

    data object RequestDeletion : ShellAction

    data object Logout : ShellAction

    class Style(
        val appearance: Appearance,
    ) : ShellAction
}

internal data class RetailEvents(
    val shell: (ShellAction) -> Unit,
    val authentication: (AuthAction) -> Unit,
    val setup: (ShopAction) -> Unit,
    val trial: (TrialAction) -> Unit,
    val billing: (BillingAction) -> Unit,
    val dashboard: (DashboardAction) -> Unit = {},
    val subscription: (SubscriptionAction) -> Unit = {},
    val parties: (PartyAction) -> Unit = {},
    val products: (ProductAction) -> Unit = {},
)
