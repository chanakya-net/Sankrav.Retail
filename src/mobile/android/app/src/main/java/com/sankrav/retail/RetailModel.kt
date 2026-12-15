package com.sankrav.retail

import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewModelScope
import com.sankrav.retail.core.api.ApiFailure
import com.sankrav.retail.core.api.ProtocolFailure
import com.sankrav.retail.core.session.Account
import com.sankrav.retail.core.session.ScopeChanged
import com.sankrav.retail.core.session.SessionExpired
import com.sankrav.retail.core.storage.StorageFailure
import com.sankrav.retail.core.ui.Problem
import com.sankrav.retail.core.ui.safeProblem
import com.sankrav.retail.features.auth.AuthAction
import com.sankrav.retail.features.auth.AuthState
import com.sankrav.retail.features.auth.AuthStep
import com.sankrav.retail.features.dashboard.DashboardState
import com.sankrav.retail.features.shops.Destination
import com.sankrav.retail.features.shops.ShopAction
import com.sankrav.retail.features.shops.ShopState
import com.sankrav.retail.features.shops.ShopStep
import com.sankrav.retail.features.subscription.SubscriptionState
import com.sankrav.retail.features.trial.BillingAction
import com.sankrav.retail.features.trial.BillingDraft
import com.sankrav.retail.features.trial.BillingState
import com.sankrav.retail.features.trial.LinkStep
import com.sankrav.retail.features.trial.TrialAction
import com.sankrav.retail.features.trial.TrialState
import com.sankrav.retail.theme.AppearanceStore
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import java.io.IOException
import java.time.Duration
import java.time.Instant

internal class RetailModel(
    private val settings: AppearanceStore,
    private val createServices: () -> RetailServices,
) : ViewModel() {
    private val mutable = MutableStateFlow(RetailState())
    val state = mutable.asStateFlow()
    private lateinit var services: RetailServices
    private val products = ProductController(viewModelScope, { ui }, { ui = it }, { services }, ::signOut)
    private val workspace = WorkspaceController(viewModelScope, { ui }, { ui = it }, { services }, ::signOut)
    private val dashboard = DashboardController(viewModelScope, { ui }, { ui = it }, { services.dashboard }, ::signOut)
    val events =
        RetailEvents(
            ::shell,
            ::authentication,
            ::shop,
            ::trial,
            ::billing,
            dashboard::dispatch,
            workspace::onSubscription,
            workspace::onParty,
            products::dispatch,
        )
    private var poll: Job? = null
    private var autosave: Job? = null
    private var retry: Job? = null
    private var availability: Job? = null
    private var previous: Stage? = null
    private var pollsRemaining = 10
    private var ui: RetailState
        get() = mutable.value
        set(value) {
            mutable.value = value
        }

    fun start() {
        if (ui.stage != Stage.Starting || ui.busy) return
        perform {
            ui = ui.copy(appearance = settings.load())
            services = withContext(Dispatchers.IO) { createServices() }
            checkPhone()
            val session = services.sessions.restore()
            if (session == null) show(Stage.Auth()) else enter(session)
        }
    }

    fun pause() {
        products.persist(immediate = true)
        poll?.cancel()
        if (ui.stage == Stage.Dashboard && (ui.parties.addingCustomer || ui.parties.addingSupplier)) workspace.saveEdits()
        val setup = ui.stage as? Stage.Setup ?: return
        if (!ui.busy) draft(setup.form, immediate = true)
    }

    fun resume() {
        if (ui.stage is Stage.Auth) checkPhone()
        if (ui.stage == Stage.Dashboard && !ui.subscription.loading) workspace.loadSubscription()
        scheduleRefresh()
    }

    private fun checkPhone() {
        availability?.cancel()
        availability = viewModelScope.launch { loadAvailability() }
    }

    private suspend fun loadAvailability() {
        val available = services.phoneAvailability()
        ui = ui.copy(phoneAvailable = available == true, phoneUnavailable = available == null)
    }

    private fun shell(action: ShellAction) {
        if (ui.busy) return
        when (action) {
            ShellAction.Settings -> {
                ui = ui.copy(panel = Panel.Settings)
            }

            ShellAction.Back -> {
                back()
            }

            ShellAction.Switch -> {
                switch()
            }

            ShellAction.Delete -> {
                ui = ui.copy(panel = Panel.Deletion)
            }

            ShellAction.RequestDeletion -> {
                perform {
                    services.auth.requestDeletion(account())
                    ui = ui.copy(panel = Panel.Confirmation)
                }
            }

            ShellAction.Logout -> {
                retry?.cancel()
                ui = ui.copy(coolingDown = false)
                perform {
                    signOut()
                    try {
                        services.sessions.logout()
                    } catch (failure: StorageFailure) {
                        ui = ui.copy(logoutIncomplete = true)
                        throw failure
                    }
                }
            }

            is ShellAction.Style -> {
                ui = ui.copy(appearance = action.appearance)
                viewModelScope.launch { settings.save(action.appearance) }
            }
        }
    }

    private fun back() {
        if (ui.panel != Panel.Form) {
            val cancel = ui.panel == Panel.Deletion
            ui = ui.copy(panel = if (cancel) Panel.Settings else Panel.Form, problem = if (cancel) null else ui.problem)
            scheduleRefresh()
            return
        }
        when (val stage = ui.stage) {
            is Stage.Auth -> {
                show(Stage.Auth(stage.form.previous()))
            }

            is Stage.Setup -> {
                if (stage.form.step == ShopStep.Picker) {
                    previous?.let { show(it) }
                } else {
                    draft(stage.form.previous())
                }
            }

            else -> {
                return
            }
        }
    }

    private fun switch() {
        val owner = ui.account ?: return
        if (owner.shops.size < 2 || ui.stage is Stage.Setup) return
        previous = ui.stage
        poll?.cancel()
        show(Stage.Setup(ShopState(ShopStep.Picker, choices = owner.shops)))
    }

    private fun authentication(action: AuthAction) {
        val form = (ui.stage as? Stage.Auth)?.form ?: return
        if (ui.busy) return
        when (action) {
            AuthAction.CheckPhone -> {
                checkPhone()
            }

            is AuthAction.Edit -> {
                show(Stage.Auth(action.value))
            }

            is AuthAction.Navigate -> {
                show(Stage.Auth(form.open(action.step)))
            }

            AuthAction.Submit -> {
                perform { submitAuthentication(form) }
            }

            AuthAction.Resend -> {
                perform {
                    val updated =
                        if (form.challenge != null) {
                            services.auth.requestCode(form, ui.phoneAvailable)
                        } else {
                            services.auth.email(form)
                        }
                    show(Stage.Auth(updated))
                }
            }
        }
    }

    private suspend fun submitAuthentication(form: AuthState) {
        val auth = services.auth
        when (form.step) {
            AuthStep.Login -> enter(auth.password(form))
            AuthStep.Register, AuthStep.Forgot -> show(Stage.Auth(auth.email(form)))
            AuthStep.PhoneLogin, AuthStep.PhoneRegister -> show(Stage.Auth(auth.requestCode(form, ui.phoneAvailable)))
            AuthStep.VerifyLogin, AuthStep.VerifyRegister -> enter(auth.verifyPhone(form, ui.phoneAvailable))
            AuthStep.VerifyEmail, AuthStep.ResetSent -> show(Stage.Auth(form.open(AuthStep.Login)))
        }
    }

    private suspend fun enter(account: Account) {
        ui = ui.copy(account = account, stage = Stage.Setup(ShopState(ShopStep.Reconcile)))
        follow(services.shops.open(account))
    }

    private suspend fun follow(destination: Destination) {
        previous = null
        when (destination) {
            is Destination.Setup -> {
                show(Stage.Setup(destination.state))
            }

            is Destination.Selected -> {
                ui = ui.copy(account = destination.account, stage = Stage.Trial(TrialState.Loading))
                loadTrial()
            }
        }
    }

    private fun shop(action: ShopAction) {
        val form = (ui.stage as? Stage.Setup)?.form ?: return
        if (ui.busy) return
        when (action) {
            is ShopAction.Edit -> draft(form.copy(draft = action.draft))
            is ShopAction.Select -> selectShop(form, action.id)
            ShopAction.Registered -> draft(form.chooseRegistration(registered = true))
            ShopAction.Unregistered -> draft(form.chooseRegistration(registered = false))
            ShopAction.EditDetails -> draft(form.copy(step = ShopStep.Details))
            ShopAction.Next -> edit { form.next() }
            ShopAction.Manual -> edit { form.manual() }
            ShopAction.Lookup -> perform { draft(services.lookup.retrieve(account(), form.draft)) }
            ShopAction.Submit -> submitShop(form)
            ShopAction.Refresh -> perform { follow(services.shops.reconcile(account())) }
        }
    }

    private fun selectShop(
        form: ShopState,
        id: String,
    ) = perform {
        if (form.choices.none { it.shopId == id }) throw ProtocolFailure()
        follow(services.shops.select(account(), id))
    }

    private fun submitShop(form: ShopState) =
        perform {
            autosave?.cancel()
            follow(services.shops.create(account(), form))
        }

    private fun edit(change: () -> ShopState) {
        try {
            draft(change())
        } catch (problem: Problem) {
            fail(problem)
        }
    }

    private fun draft(
        value: ShopState,
        immediate: Boolean = false,
    ) {
        if (!immediate) show(Stage.Setup(value))
        val owner = account()
        autosave?.cancel()
        autosave =
            viewModelScope.launch {
                if (!immediate) delay(250)
                try {
                    services.shops.saveDraft(owner, value)
                } catch (_: StorageFailure) {
                    if (ui.account == owner) fail(Problem(R.string.storage_unavailable))
                }
            }
    }

    private fun trial(action: TrialAction) {
        val current = (ui.stage as? Stage.Trial)?.state ?: return
        if (ui.busy) return
        when (action) {
            TrialAction.Toggle -> {
                if (current is TrialState.Offer && current.preview.eligible) {
                    show(Stage.Trial(current.copy(checked = !current.checked)))
                }
            }

            TrialAction.Accept -> {
                if (current is TrialState.Offer && current.checked) {
                    perform {
                        show(Stage.Trial(TrialState.Unknown))
                        presentTrial(services.trials.accept(account(), current))
                    }
                }
            }

            TrialAction.Retry -> {
                if (current == TrialState.Retry) perform { presentTrial(services.trials.retry(account())) }
            }

            TrialAction.Refresh -> {
                perform { loadTrial() }
            }
        }
    }

    private suspend fun loadTrial() {
        presentTrial(services.trials.open(account()))
    }

    private suspend fun presentTrial(result: TrialState) {
        if (result is TrialState.Active || (result is TrialState.Offer && result.preview.eligible)) {
            services.billing.clearApplied(account())
        }
        if (result is TrialState.Active) {
            workspace.cancelAll()
            products.cancel()
            val edits = services.edits.restore(account())
            val catalogue = products.restore(account())
            ui = ui.copy(dashboard = DashboardState(), subscription = SubscriptionState(), parties = edits, products = catalogue)
            show(Stage.Dashboard)
            dashboard.refresh()
            workspace.loadSubscription()
        } else if (result is TrialState.Offer && result.preview.reason == "AffiliationRequired") {
            // Re-read the saved consent while the preview still requires a link. It may have been revoked.
            show(Stage.Billing(services.billing.open(account())))
        } else {
            show(Stage.Trial(result))
        }
    }

    private fun billing(action: BillingAction) {
        val current = (ui.stage as? Stage.Billing)?.state ?: return
        if (ui.busy) return
        when (action) {
            is BillingAction.Name -> {
                show(Stage.Billing(current.copy(draft = current.draft.copy(name = action.value))))
            }

            is BillingAction.Choose -> {
                val target = current.accounts.singleOrNull { it === action.account } ?: return
                val selected = BillingDraft.begin(LinkStep.Request, target.name, target.accountId)
                show(Stage.Billing(BillingState(selected)))
            }

            BillingAction.Submit -> {
                perform { presentBilling(services.billing.submit(account(), current)) }
            }

            BillingAction.Revoke -> {
                perform { presentBilling(services.billing.revoke(account(), current)) }
            }

            BillingAction.Refresh -> {
                perform {
                    if (current.draft.step == LinkStep.Applied) loadTrial() else presentBilling(services.billing.open(account()))
                }
            }
        }
    }

    private suspend fun presentBilling(result: BillingState) {
        show(Stage.Billing(result))
        if (result.draft.step == LinkStep.Applied) loadTrial()
    }

    private fun scheduleRefresh() {
        val stage = ui.stage
        val pendingTrial = stage is Stage.Trial && stage.state == TrialState.Pending
        val pendingLink = stage is Stage.Billing && stage.state.draft.step in setOf(LinkStep.Pending, LinkStep.Applied)
        if (!pendingTrial && !pendingLink) {
            pollsRemaining = 10
            return
        }
        if (ui.problem != null || pollsRemaining <= 0) return
        poll?.cancel()
        poll =
            viewModelScope.launch {
                delay(3_000)
                if (stage == ui.stage && ui.panel == Panel.Form && !ui.busy && pollsRemaining > 0) {
                    pollsRemaining--
                    if (pendingTrial) trial(TrialAction.Refresh) else billing(BillingAction.Refresh)
                }
            }
    }

    private fun show(stage: Stage) {
        ui = ui.copy(stage = stage, problem = ui.problem.takeIf { ui.coolingDown })
    }

    private fun account() = ui.account ?: throw SessionExpired()

    private fun signOut(problem: Problem? = null) {
        autosave?.cancel()
        retry?.cancel()
        poll?.cancel()
        dashboard.cancel()
        workspace.cancelAll()
        products.cancel()
        previous = null
        ui =
            RetailState(
                stage = Stage.Auth(),
                appearance = ui.appearance,
                phoneAvailable = ui.phoneAvailable,
                phoneUnavailable = ui.phoneUnavailable,
                problem = problem,
                busy = ui.busy,
            )
    }

    private fun fail(problem: Problem) {
        if (ui.stage == Stage.Starting) signOut()
        if (ui.stage == Stage.Trial(TrialState.Loading)) show(Stage.Trial(TrialState.Unavailable))
        val deadline = problem.retryAt
        val wait = deadline?.let { Duration.between(Instant.now(), it).toMillis() } ?: 0
        ui = ui.copy(problem = problem, coolingDown = wait > 0)
        if (wait > 0) {
            retry?.cancel()
            retry =
                viewModelScope.launch {
                    delay(wait)
                    ui = ui.copy(coolingDown = false)
                }
        }
    }

    private fun handleRequestError(error: ApiFailure) {
        if (error.status == 401 && ui.account != null) {
            signOut(Problem(R.string.session_expired))
        } else {
            fail(error.safeProblem())
        }
    }

    private fun perform(action: suspend () -> Unit) {
        if (ui.busy || ui.coolingDown) return
        poll?.cancel()
        ui = ui.copy(busy = true, problem = null)
        viewModelScope.launch {
            try {
                action()
            } catch (problem: Problem) {
                fail(problem)
            } catch (error: ApiFailure) {
                handleRequestError(error)
            } catch (_: SessionExpired) {
                signOut(Problem(R.string.session_expired))
            } catch (_: ScopeChanged) {
                signOut(Problem(R.string.session_expired))
            } catch (_: StorageFailure) {
                if (ui.account != null && !services.sessions.hasSession()) signOut()
                fail(Problem(if (ui.stage is Stage.Trial) R.string.trial_storage else R.string.storage_unavailable))
            } catch (_: ProtocolFailure) {
                fail(Problem(if (ui.stage is Stage.Auth) R.string.login_failed else R.string.error_generic))
            } catch (_: IOException) {
                fail(Problem(R.string.offline))
            } finally {
                ui = ui.copy(busy = false)
                scheduleRefresh()
            }
        }
    }
}
