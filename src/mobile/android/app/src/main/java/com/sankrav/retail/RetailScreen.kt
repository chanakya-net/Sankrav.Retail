package com.sankrav.retail

import androidx.activity.compose.BackHandler
import androidx.compose.foundation.Image
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.BoxWithConstraints
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.Spacer
import androidx.compose.foundation.layout.WindowInsets
import androidx.compose.foundation.layout.asPaddingValues
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.imePadding
import androidx.compose.foundation.layout.offset
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.safeDrawing
import androidx.compose.foundation.layout.safeDrawingPadding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.CircularProgressIndicator
import androidx.compose.material3.FilledTonalIconButton
import androidx.compose.material3.HorizontalDivider
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.IconButtonDefaults
import androidx.compose.material3.LinearProgressIndicator
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Surface
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.material3.VerticalDivider
import androidx.compose.material3.adaptive.currentWindowAdaptiveInfoV2
import androidx.compose.runtime.Composable
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.key
import androidx.compose.runtime.saveable.rememberSaveableStateHolder
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalDensity
import androidx.compose.ui.platform.LocalLayoutDirection
import androidx.compose.ui.platform.testTag
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.semantics.testTagsAsResourceId
import androidx.compose.ui.unit.DpRect
import androidx.compose.ui.unit.DpSize
import com.sankrav.retail.core.ui.Action
import com.sankrav.retail.core.ui.LocalBusy
import com.sankrav.retail.core.ui.LocalThrottle
import com.sankrav.retail.core.ui.Notice
import com.sankrav.retail.core.ui.Style
import com.sankrav.retail.core.ui.Tone
import com.sankrav.retail.features.auth.AuthAction
import com.sankrav.retail.features.auth.AuthScreen
import com.sankrav.retail.features.auth.EntryScreen
import com.sankrav.retail.features.dashboard.AttentionLevel
import com.sankrav.retail.features.dashboard.DashboardScreen
import com.sankrav.retail.features.dashboard.DashboardShellOptions
import com.sankrav.retail.features.parties.CustomersScreen
import com.sankrav.retail.features.parties.PartyAction
import com.sankrav.retail.features.parties.PartyKind
import com.sankrav.retail.features.parties.SuppliersScreen
import com.sankrav.retail.features.products.ProductsScreen
import com.sankrav.retail.features.shops.ShopOutline
import com.sankrav.retail.features.shops.ShopScreen
import com.sankrav.retail.features.shops.ShopStep
import com.sankrav.retail.features.subscription.SubscriptionAction
import com.sankrav.retail.features.subscription.SubscriptionScreen
import com.sankrav.retail.features.trial.BillingScreen
import com.sankrav.retail.features.trial.TrialScreen
import com.sankrav.retail.theme.Fold
import com.sankrav.retail.theme.LocalBrand
import com.sankrav.retail.theme.MonogramBadge
import com.sankrav.retail.theme.RetailTheme
import com.sankrav.retail.theme.Scale
import com.sankrav.retail.theme.SectionCard
import com.sankrav.retail.theme.SettingsScreen
import com.sankrav.retail.theme.arrange

@Composable
internal fun RetailScreen(
    state: RetailState,
    events: RetailEvents,
) {
    val appearance = state.appearance
    if (appearance == null) {
        Box(Modifier.fillMaxSize(), contentAlignment = Alignment.Center) {
            Image(painterResource(R.drawable.brand_symbol), null, Modifier.size(Scale.hero))
        }
        return
    }
    BackHandler(enabled = state.canGoBack || state.busy) { events.shell(ShellAction.Back) }
    RetailTheme(appearance) {
        val fold = currentFold()
        Surface(Modifier.fillMaxSize(), color = LocalBrand.current.bg) {
            Box(
                Modifier
                    .fillMaxSize()
                    .safeDrawingPadding()
                    .imePadding()
                    .semantics { testTagsAsResourceId = true },
            ) {
                WindowContent(state, events, fold)
            }
        }
    }
}

@Composable
private fun currentFold(): Fold? {
    val posture = currentWindowAdaptiveInfoV2().windowPosture
    val hinge = posture.hingeList.firstOrNull { it.isSeparating || it.isOccluding || !it.isFlat } ?: return null
    val padding = WindowInsets.safeDrawing.asPaddingValues()
    val left = padding.calculateLeftPadding(LocalLayoutDirection.current)
    val top = padding.calculateTopPadding()
    val rect =
        with(LocalDensity.current) {
            DpRect(
                hinge.bounds.left.toDp() - left,
                hinge.bounds.top.toDp() - top,
                hinge.bounds.right.toDp() - left,
                hinge.bounds.bottom.toDp() - top,
            )
        }
    return Fold(rect, hinge.isVertical)
}

@Composable
internal fun WindowContent(
    state: RetailState,
    events: RetailEvents,
    fold: Fold?,
) {
    CompositionLocalProvider(LocalBusy provides state.busy, LocalThrottle provides state.coolingDown) {
        val dashboard =
            key(state.account?.sessionId, state.account?.activeShopId, state.account?.activeShop?.role) {
                rememberSaveableStateHolder()
            }
        if (state.stage == Stage.Dashboard && state.panel == Panel.Form) {
            dashboard.SaveableStateProvider("dashboard") {
                DashboardWorkspace(state, events, fold)
            }
            return@CompositionLocalProvider
        }
        BoxWithConstraints(Modifier.fillMaxSize()) {
            val panels = arrange(DpSize(maxWidth, maxHeight), fold, LocalDensity.current.fontScale)
            panels.companion?.let { bounds ->
                Box(Modifier.pane(bounds).testTag("companion")) {
                    Companion(state, showDivider = fold == null)
                }
            }
            val formWidth = panels.form.right - panels.form.left
            val wideCanvas = formWidth >= Scale.twoColumnMin
            val top =
                state.panel == Panel.Settings || state.stage is Stage.Setup || state.stage is Stage.Billing || state.stage is Stage.Trial
            val align = if (top) Alignment.TopCenter else Alignment.Center
            Box(Modifier.pane(panels.form).testTag("task"), contentAlignment = align) {
                if (state.panel != Panel.Form) {
                    FormBody(state, events)
                } else {
                    Form(state, events, wideCanvas, panels.companion == null)
                }
            }
        }
    }
}

internal fun Modifier.pane(rect: DpRect) = offset(rect.left, rect.top).size(rect.right - rect.left, rect.bottom - rect.top)

@Composable
private fun DashboardWorkspace(
    state: RetailState,
    events: RetailEvents,
    fold: Fold?,
) {
    val attention =
        when {
            state.subscription.isCritical -> AttentionLevel.Danger
            state.subscription.needsAttention -> AttentionLevel.Warning
            else -> AttentionLevel.None
        }
    val role = state.account?.activeShop?.role
    val isOwner = role.equals("Owner", ignoreCase = true)
    val canManageCredit = isOwner || role.equals("Manager", ignoreCase = true)
    val isFocusedForm: (Int) -> Boolean = { destination -> isFocusedDestination(destination, state) }
    val initial = initialDestination(state)
    val catalogue = key(state.account?.epoch, state.account?.activeShopId) { rememberSaveableStateHolder() }
    DashboardScreen(state, events, fold, DashboardShellOptions(attention, isFocusedForm, initial)) { destination, wideBody ->
        when (destination) {
            R.string.nav_subscription -> {
                LaunchedEffect(Unit) {
                    if (!state.subscription.loaded && !state.subscription.loading) events.subscription(SubscriptionAction.Refresh)
                }
                SubscriptionScreen(state.subscription, isOwner, wideBody, events.subscription)
                true
            }

            R.string.nav_products -> {
                catalogue.SaveableStateProvider("products") {
                    ProductsScreen(state.products, wideBody, events.products)
                }
                true
            }

            R.string.nav_customers -> {
                LaunchedEffect(Unit) {
                    if (!state.parties.customersLoaded && !state.parties.customersLoading) events.parties(PartyAction.RefreshCustomers)
                }
                CustomersScreen(state.parties, isOwner, canManageCredit, wideBody, events.parties)
                true
            }

            R.string.nav_suppliers -> {
                LaunchedEffect(Unit) {
                    if (!state.parties.suppliersLoaded && !state.parties.suppliersLoading) events.parties(PartyAction.RefreshSuppliers)
                }
                SuppliersScreen(state.parties, isOwner, wideBody, events.parties)
                true
            }

            else -> {
                false
            }
        }
    }
}

private fun initialDestination(state: RetailState): Int =
    when (state.parties.resumeKind) {
        PartyKind.Customer -> R.string.nav_customers
        PartyKind.Supplier -> R.string.nav_suppliers
        null -> if (state.products.edit != null) R.string.nav_products else R.string.dashboard_title
    }

private fun isFocusedDestination(
    destination: Int,
    state: RetailState,
): Boolean =
    (destination == R.string.nav_products && state.products.adding) ||
        (destination == R.string.nav_customers && state.parties.addingCustomer) ||
        (destination == R.string.nav_suppliers && state.parties.addingSupplier)

@Composable
private fun Companion(
    state: RetailState,
    showDivider: Boolean,
) {
    val colors = LocalBrand.current
    val summary =
        when (val stage = state.stage) {
            is Stage.Auth -> if (stage.form.step.isVerification) null else R.string.welcome
            is Stage.Trial -> null
            is Stage.Setup -> R.string.shop_setup
            is Stage.Billing -> R.string.billing_intro
            else -> R.string.welcome
        }
    Box(Modifier.fillMaxSize()) {
        Column(
            modifier = Modifier.fillMaxSize().verticalScroll(rememberScrollState()).padding(Scale.gutter),
            verticalArrangement = Arrangement.spacedBy(Scale.gap),
        ) {
            Image(painterResource(R.drawable.brand_symbol), null, Modifier.size(Scale.control))
            Text(stringResource(R.string.app_name), style = MaterialTheme.typography.titleLarge, color = colors.ink)
            state.account?.activeShop?.let { shop ->
                SectionCard {
                    Row(
                        verticalAlignment = Alignment.CenterVertically,
                        horizontalArrangement = Arrangement.spacedBy(Scale.sm),
                    ) {
                        MonogramBadge(shop.shopName)
                        Text(shop.shopName, style = MaterialTheme.typography.titleSmall, color = colors.primaryInk)
                    }
                }
            }
            state.shopPhase?.let { return@Column ShopOutline(it) }
            if (summary == null || state.panel == Panel.Settings || state.stage is Stage.Setup) return@Column
            SectionCard(tonal = true) { Text(stringResource(summary), style = MaterialTheme.typography.bodyMedium, color = colors.ink2) }
        }
        if (showDivider) {
            VerticalDivider(
                modifier = Modifier.align(Alignment.CenterEnd).fillMaxHeight(),
                color = colors.border,
            )
        }
    }
}

@Composable
private fun Form(
    state: RetailState,
    events: RetailEvents,
    wideCanvas: Boolean,
    compact: Boolean,
) {
    val key =
        when (val stage = state.stage) {
            is Stage.Auth -> stage.form.step to stage.form.challenge?.id
            is Stage.Setup -> stage.form.step
            is Stage.Billing -> stage.state.draft.step
            is Stage.Trial -> stage.state.javaClass.simpleName
            Stage.Starting -> null
            Stage.Dashboard -> null
        }
    key(state.panel, key) {
        val auth = state.stage as? Stage.Auth
        if (auth != null && state.panel == Panel.Form && !state.logoutIncomplete) {
            EntryScreen(auth.form.step, compact, state, events) { Workflow(state, events) }
        } else {
            val scrolling = rememberScrollState()
            val limit = if (wideCanvas && !state.isShopRecovery) Scale.expandedForm else Scale.form
            Column(
                modifier =
                    Modifier
                        .widthIn(max = limit)
                        .fillMaxWidth()
                        .verticalScroll(scrolling)
                        .padding(horizontal = Scale.field, vertical = Scale.field),
                verticalArrangement = Arrangement.spacedBy(Scale.field),
            ) {
                BrandHeader(state, events, compact)
                if (state.busy) LinearProgressIndicator(Modifier.fillMaxWidth())
                state.problem?.let { Notice(it.messageId, Tone.Error) }
                FormBody(state, events)
            }
        }
    }
}

private val RetailState.isShopRecovery: Boolean
    get() =
        when ((stage as? Stage.Setup)?.form?.step) {
            ShopStep.Reconcile, ShopStep.Support -> true
            else -> false
        }

@Composable
private fun BrandHeader(
    state: RetailState,
    events: RetailEvents,
    compact: Boolean,
) {
    val colors = LocalBrand.current
    Column(verticalArrangement = Arrangement.spacedBy(Scale.sm)) {
        Row(
            modifier = Modifier.fillMaxWidth(),
            verticalAlignment = Alignment.CenterVertically,
            horizontalArrangement = Arrangement.spacedBy(Scale.sm),
        ) {
            if (state.canGoBack) {
                IconButton(
                    onClick = { events.shell(ShellAction.Back) },
                    modifier = Modifier.size(Scale.target),
                    enabled = !state.busy,
                ) {
                    Icon(
                        painter = painterResource(R.drawable.ic_arrow_back),
                        contentDescription = stringResource(R.string.back),
                        tint = colors.ink,
                    )
                }
            }
            val picking = (state.stage as? Stage.Setup)?.form?.step == ShopStep.Picker
            if (picking || (!compact && (state.stage is Stage.Trial || state.isShopRecovery))) {
                Spacer(Modifier.weight(1f))
            } else {
                val creatingShop = state.shopPhase != null && state.panel == Panel.Form
                if (!creatingShop || !state.canGoBack) Image(painterResource(R.drawable.brand_symbol), null, Modifier.size(Scale.symbol))
                val title = if (creatingShop) R.string.first_shop else R.string.app_name
                Text(
                    text = state.account?.activeShop?.shopName ?: stringResource(title),
                    modifier = Modifier.weight(1f),
                    style = MaterialTheme.typography.titleMedium,
                    color = colors.ink,
                )
            }
            if (state.panel == Panel.Form) {
                FilledTonalIconButton(
                    onClick = { events.shell(ShellAction.Settings) },
                    modifier = Modifier.size(Scale.target).testTag("preferences"),
                    enabled = !state.busy,
                    shape = Scale.pill,
                    colors =
                        IconButtonDefaults.filledTonalIconButtonColors(
                            containerColor = colors.surface2,
                            contentColor = colors.ink,
                        ),
                ) {
                    Icon(painterResource(R.drawable.preferences), stringResource(R.string.appearance_language))
                }
            }
        }
        HorizontalDivider(color = colors.border)
    }
}

@Composable
private fun FormBody(
    state: RetailState,
    events: RetailEvents,
) {
    if (state.panel == Panel.Form) {
        Workflow(state, events)
        return
    }
    val dismiss = { events.shell(ShellAction.Back) }
    SettingsScreen(
        appearance = state.appearance ?: return,
        update = { events.shell(ShellAction.Style(it)) },
        dismiss = dismiss,
        deleteAccount = if (state.account != null) ({ events.shell(ShellAction.Delete) }) else null,
    )
    if (state.panel == Panel.Deletion || state.panel == Panel.Confirmation) {
        DeletionDialog(state, dismiss) { events.shell(ShellAction.RequestDeletion) }
    }
}

@Composable
private fun DeletionDialog(
    state: RetailState,
    dismiss: () -> Unit,
    request: () -> Unit,
) {
    val received = state.panel == Panel.Confirmation
    val colors = LocalBrand.current
    AlertDialog(
        onDismissRequest = { if (!state.busy) dismiss() },
        title = { Text(stringResource(if (received) R.string.request_received else R.string.delete_account)) },
        text = {
            Column(Modifier.verticalScroll(rememberScrollState()), verticalArrangement = Arrangement.spacedBy(Scale.field)) {
                Text(stringResource(if (received) R.string.deletion_requested else R.string.deletion_warning))
                if (state.busy) LinearProgressIndicator(Modifier.fillMaxWidth())
                if (!received) state.problem?.let { Notice(it.messageId, Tone.Error) }
            }
        },
        confirmButton = {
            if (received) {
                TextButton(onClick = dismiss) { Text(stringResource(R.string.done)) }
            } else {
                val enabled = !state.busy && !state.coolingDown
                TextButton(onClick = request, enabled = enabled, modifier = Modifier.testTag("confirm-deletion")) {
                    Text(stringResource(R.string.send_request), color = if (enabled) colors.dangerFg else colors.muted)
                }
            }
        },
        dismissButton = {
            if (!received) {
                TextButton(onClick = dismiss, enabled = !state.busy) { Text(stringResource(R.string.cancel)) }
            }
        },
    )
}

@Composable
private fun Workflow(
    state: RetailState,
    events: RetailEvents,
) {
    when (val stage = state.stage) {
        Stage.Starting -> {
            Box(Modifier.fillMaxWidth().padding(Scale.section), contentAlignment = Alignment.Center) { CircularProgressIndicator() }
        }

        Stage.Dashboard -> {}

        is Stage.Auth -> {
            if (state.logoutIncomplete) {
                Notice(R.string.logout_incomplete, Tone.Error)
                Action(R.string.retry) { events.shell(ShellAction.Logout) }
            } else {
                AuthScreen(stage.form, state.phoneAvailable, events.authentication)
                if (state.phoneUnavailable) {
                    Action(R.string.retry_phone, Style.Link) { events.authentication(AuthAction.CheckPhone) }
                }
            }
        }

        is Stage.Setup -> {
            ShopScreen(stage.form, events.setup, state.account?.activeShopId)
        }

        is Stage.Billing -> {
            BillingScreen(stage.state, state.account?.activeShop?.shopName, events.billing)
        }

        is Stage.Trial -> {
            TrialScreen(stage.state, events.trial)
        }
    }
    WorkflowFooter(state, events)
}
