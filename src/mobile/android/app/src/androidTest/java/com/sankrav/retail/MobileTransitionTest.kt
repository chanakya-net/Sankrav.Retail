package com.sankrav.retail

import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.compose.ui.test.DeviceConfigurationOverride
import androidx.compose.ui.test.ForcedSize
import androidx.compose.ui.test.Locales
import androidx.compose.ui.test.assert
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.assertIsEnabled
import androidx.compose.ui.test.assertIsFocused
import androidx.compose.ui.test.assertIsNotEnabled
import androidx.compose.ui.test.assertTextEquals
import androidx.compose.ui.test.click
import androidx.compose.ui.test.hasParent
import androidx.compose.ui.test.hasTestTag
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithTag
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.performTextInput
import androidx.compose.ui.test.performTextInputSelection
import androidx.compose.ui.test.performTouchInput
import androidx.compose.ui.test.then
import androidx.compose.ui.text.TextRange
import androidx.compose.ui.text.intl.LocaleList
import androidx.compose.ui.unit.DpRect
import androidx.compose.ui.unit.DpSize
import androidx.compose.ui.unit.dp
import com.sankrav.retail.core.session.Account
import com.sankrav.retail.core.session.Shop
import com.sankrav.retail.core.session.instant
import com.sankrav.retail.core.ui.Problem
import com.sankrav.retail.features.auth.AuthAction
import com.sankrav.retail.features.auth.AuthStep
import com.sankrav.retail.features.shops.ShopAction
import com.sankrav.retail.features.shops.ShopDraft
import com.sankrav.retail.features.shops.ShopState
import com.sankrav.retail.features.shops.ShopStep
import com.sankrav.retail.features.trial.BillingAccount
import com.sankrav.retail.features.trial.BillingAction
import com.sankrav.retail.features.trial.BillingDraft
import com.sankrav.retail.features.trial.BillingState
import com.sankrav.retail.features.trial.LinkStep
import com.sankrav.retail.features.trial.Preview
import com.sankrav.retail.features.trial.TrialAction
import com.sankrav.retail.features.trial.TrialPolicy
import com.sankrav.retail.features.trial.TrialState
import com.sankrav.retail.theme.Appearance
import com.sankrav.retail.theme.Fold
import com.sankrav.retail.theme.RetailTheme
import org.junit.Assert.assertEquals
import org.junit.Rule
import org.junit.Test
import java.time.Instant

internal class MobileTransitionTest {
    @get:Rule
    val compose = createComposeRule()
    private val small = DpSize(360.dp, 800.dp)
    private val large = DpSize(960.dp, 840.dp)
    private val short = DpSize(800.dp, 360.dp)
    private var size by mutableStateOf(small)
    private var locale by mutableStateOf("en-IN")
    private var fold by mutableStateOf<Fold?>(null)
    private var state by mutableStateOf(RetailState(appearance = Appearance()))
    private var submissions = 0
    private val trialEvents = mutableListOf<TrialAction>()
    private val billingEvents = mutableListOf<BillingAction>()
    private val events = RetailEvents({}, ::auth, ::shops, ::trial, ::billing)

    private fun setup(
        stage: Stage,
        dimensions: DpSize = small,
    ) {
        size = dimensions
        val shop = Shop("shop-id", "Test Store", "Owner")
        val owner = Account("user", "session", shop.shopId, listOf(shop), 1)
        state = state.copy(stage = stage, account = if (stage is Stage.Auth) null else owner)
        compose.setContent {
            val config = DeviceConfigurationOverride.ForcedSize(size) then DeviceConfigurationOverride.Locales(LocaleList(locale))
            DeviceConfigurationOverride(config) {
                RetailTheme { WindowContent(state, events, fold) }
            }
        }
    }

    private fun auth(action: AuthAction) {
        val form = (state.stage as Stage.Auth).form
        when (action) {
            is AuthAction.Edit -> state = state.copy(stage = Stage.Auth(action.value))
            is AuthAction.Navigate -> state = state.copy(stage = Stage.Auth(form.open(action.step)))
            else -> submit()
        }
    }

    private fun shops(action: ShopAction) {
        val form = (state.stage as Stage.Setup).form
        val updated =
            when (action) {
                is ShopAction.Edit -> form.copy(draft = action.draft)
                ShopAction.Registered -> form.chooseRegistration(true)
                ShopAction.Unregistered -> form.chooseRegistration(false)
                ShopAction.Manual -> form.manual()
                ShopAction.Next -> form.next()
                ShopAction.Submit -> return submit()
                else -> return
            }
        state = state.copy(stage = Stage.Setup(updated))
    }

    private fun trial(action: TrialAction) {
        trialEvents.add(action)
        if (action == TrialAction.Toggle) {
            val offer = (state.stage as Stage.Trial).state as TrialState.Offer
            state = state.copy(stage = Stage.Trial(offer.copy(checked = !offer.checked)))
        }
        if (action == TrialAction.Accept) submit()
    }

    private fun billing(action: BillingAction) {
        billingEvents.add(action)
        val current = (state.stage as Stage.Billing).state
        if (action is BillingAction.Name) {
            state = state.copy(stage = Stage.Billing(current.copy(draft = current.draft.copy(name = action.value))))
        }
        if (action == BillingAction.Submit) submit()
    }

    private fun submit() {
        submissions++
        state = state.copy(busy = true)
    }

    private fun resize(
        dimensions: DpSize,
        hinge: Fold? = null,
    ) {
        compose.runOnIdle {
            size = dimensions
            fold = hinge
        }
        compose.waitForIdle()
        compose.onNodeWithTag("task").assertIsDisplayed()
    }

    private fun field(tag: String) = compose.onNodeWithTag(tag).performScrollTo().assertIsDisplayed()

    @Test
    fun numericOffsetAndZuluMerchantTimestampsDecodeToTheSameInstant() {
        val expected = Instant.ofEpochSecond(1_893_456_000, 123_456_700)
        assertEquals(expected, "2030-01-01T00:00:00.1234567+00:00".instant())
        assertEquals(expected, "2030-01-01T05:30:00.1234567+05:30".instant())
        assertEquals(expected, "2030-01-01T00:00:00.1234567Z".instant())
    }

    @Test
    fun editSurvivesCompactExpandedAndBackWithSelectionAndHistory() {
        setup(Stage.Auth())
        field("identifier").performTextInput("one@sample.test")
        field("identifier").performTextInputSelection(TextRange(3))
        resize(large)
        compose.onNodeWithTag("companion").assertIsDisplayed()
        field("identifier").performTextInput("2")
        resize(small)
        compose.onNodeWithTag("companion").assertDoesNotExist()
        field("identifier").assertTextEquals("one2@sample.test")
        field("register").performClick()
        resize(large)
        field("email").assertTextEquals("one2@sample.test")
        resize(small)
        assertEquals(AuthStep.Register, (state.stage as Stage.Auth).form.step)
    }

    @Test
    fun passwordVisibilityPreservesFocusAndInsertionPoint() {
        setup(Stage.Auth())
        val password = field("password")
        password.performTextInput("ac")
        password.performTextInputSelection(TextRange(1))
        compose
            .onNodeWithContentDescription("Show password")
            .assert(hasParent(hasTestTag("password")))
            .performTouchInput { click() }
        password.assertIsFocused().performTextInput("b")
        compose.onNodeWithContentDescription("Hide password").performTouchInput { click() }
        password.assertIsFocused().performTextInput("d")
        compose.runOnIdle {
            val form = (state.stage as Stage.Auth).form
            assertEquals("abdc", form.password)
            assertEquals(false, form.visiblePassword)
            assertEquals(0, submissions)
        }
    }

    @Test
    fun languageSplitViewAndShortKeyboardWindowKeepEditingTheSameField() {
        setup(Stage.Auth(), large)
        field("identifier").performTextInput("draft")
        resize(small)
        compose.runOnIdle { locale = "ta-IN" }
        field("identifier").performTextInput("2")
        resize(short)
        field("sign-in").assertIsEnabled()
        resize(large)
        field("identifier").assertTextEquals("draft2")
        compose.runOnIdle { state = state.copy(problem = Problem(R.string.invalid_credentials)) }
        resize(small)
        resize(large)
        assertEquals(R.string.invalid_credentials, state.problem?.messageId)
    }

    @Test
    fun nonGstShopUsesStateMenuAndKeepsAddressAcrossResize() {
        setup(Stage.Setup(ShopState()))
        field("unregistered").performClick()
        field("shop-name").performTextInput("Market")
        field("address").performTextInput("Market Road")
        compose.onNodeWithText("Karnataka (29)").assertDoesNotExist()
        field("state-picker").performClick()
        compose.onNodeWithText("Karnataka (29)").performScrollTo().performClick()
        resize(large)
        resize(small)
        field("address").assertTextEquals("Market Road")
        val draft = (state.stage as Stage.Setup).form.draft
        assertEquals("29", draft.stateCode)
        assertEquals("Karnataka", draft.state)
        assertEquals(false, draft.registered)
    }

    @Test
    fun registeredManualEntryKeepsGstinAndUsesItsState() {
        setup(Stage.Setup(ShopState()))
        field("registered").performClick()
        field("gstin").performTextInput("29AAACF7412K1ZI")
        field("manual-shop").performClick()
        compose.onNodeWithTag("state-picker").assertDoesNotExist()
        compose.onNodeWithText("Karnataka (29)").performScrollTo().assertIsDisplayed()
        assertEquals("29AAACF7412K1ZI", (state.stage as Stage.Setup).form.draft.gstin)
    }

    @Test
    fun lookupDetailsAndSelectionStayInTheActivePaneAcrossFolds() {
        val draft = ShopDraft(lookupId = "lookup", stateCode = "29", state = "Karnataka")
        setup(Stage.Setup(ShopState(ShopStep.Details, draft)))
        field("shop-name").performTextInput("Market")
        val book = Fold(DpRect(465.dp, 0.dp, 490.dp, 840.dp), vertical = true)
        val tabletop = Fold(DpRect(0.dp, 405.dp, 960.dp, 430.dp), vertical = false)
        resize(large, book)
        field("shop-name").performTextInput(" A")
        resize(large, tabletop)
        field("details-next").assertIsEnabled()
        resize(large)
        resize(small)
        field("shop-name").assertTextEquals("Market A")
        val restored = (state.stage as Stage.Setup).form.draft
        assertEquals("lookup", restored.lookupId)
        assertEquals("29", restored.stateCode)
    }

    @Test
    fun billingNameRemainsEditableThroughBothDirections() {
        val draft = BillingDraft.begin(LinkStep.Choose, "")
        setup(Stage.Billing(BillingState(draft)), large)
        field("billing-name").performTextInput("Local")
        resize(small)
        field("billing-name").performTextInput(" Store")
        resize(large)
        field("billing-name").assertTextEquals("Local Store")
        resize(small)
        field("billing-name").assertTextEquals("Local Store")
    }

    @Test
    fun choosingAnExistingAccountKeepsItsIdentityWithoutCreatingOrRequesting() {
        val owner = BillingAccount("one", "Central", "Owner")
        val manager = BillingAccount("two", "Market", "Manager")
        val draft = BillingDraft.begin(LinkStep.Choose, "")
        setup(Stage.Billing(BillingState(draft, listOf(owner, manager))))
        compose.onNodeWithText("Manager").performScrollTo().performClick()
        assertEquals(manager, (billingEvents.single() as BillingAction.Choose).account)
        assertEquals(0, submissions)
    }

    @Test
    fun billingRetryRequiresAnExplicitTapAndRetainsTheOperation() {
        val draft = BillingDraft.begin(LinkStep.Create, "Market")
        setup(Stage.Billing(BillingState(draft)))
        compose.onNodeWithText("Not confirmed yet").performScrollTo().assertIsDisplayed()
        resize(large)
        assertEquals(0, submissions)
        compose.onNodeWithText("Try again").performScrollTo().performClick()
        resize(small)
        assertEquals(1, submissions)
        assertEquals(draft.operationKey, (state.stage as Stage.Billing).state.draft.operationKey)
    }

    @Test
    fun revokingGrantedConsentDoesNotSendAnAcceptance() {
        val draft = BillingDraft.begin(LinkStep.Accept, "Market")
        setup(Stage.Billing(BillingState(draft)))
        compose.onNodeWithText("Accept affiliation").performScrollTo().assertIsEnabled()
        compose.onNodeWithText("Revoke consent").performScrollTo().performClick()
        assertEquals(BillingAction.Revoke, billingEvents.single())
        assertEquals(0, submissions)
    }

    @Test
    fun foldedShopSubmissionCannotRepeat() {
        setup(Stage.Setup(ShopState(ShopStep.Review)))
        field("create-shop").performClick()
        resize(large)
        field("create-shop").assertIsNotEnabled()
        resize(small)
        field("create-shop").assertIsNotEnabled()
        assertEquals(1, submissions)
    }

    @Test
    fun trialMemberLimitShowsTheReasonAndPolicyWithoutAnActivationControl() {
        val policy = TrialPolicy("policy", 2, "terms", 5, 1, false)
        val preview = Preview("shop-id", policy, false, "MemberCap", "2030-01-01T00:00:00Z", 6)
        setup(Stage.Trial(TrialState.Offer(preview)))
        compose.onNodeWithText("The shop exceeds the active member limit.").performScrollTo().assertIsDisplayed()
        compose.onNodeWithText("6 / 5").performScrollTo().assertIsDisplayed()
        resize(large)
        compose.onNodeWithTag("start-trial").assertDoesNotExist()
        compose.onNodeWithText("I accept these trial terms.").assertDoesNotExist()
        compose.onNodeWithText("Refresh status").performScrollTo().performClick()
        assertEquals(listOf(TrialAction.Refresh), trialEvents)
    }

    @Test
    fun unconfirmedTrialCanOnlyCheckStatusUntilRetryIsAvailable() {
        setup(Stage.Trial(TrialState.Unknown))
        compose.onNodeWithText("Retry the same activation").assertDoesNotExist()
        compose.onNodeWithText("Refresh status").performScrollTo().performClick()
        compose.runOnIdle { state = state.copy(stage = Stage.Trial(TrialState.Retry)) }
        compose.onNodeWithText("Retry the same activation").performScrollTo().performClick()
        assertEquals(listOf(TrialAction.Refresh, TrialAction.Retry), trialEvents)
    }

    @Test
    fun trialConsentAndOnePendingSubmissionSurviveBothDirections() {
        val policy = TrialPolicy("policy", 2, "terms", 5, 1, false)
        val preview = Preview("shop-id", policy, true, null, "2030-01-01T00:00:00Z", 1)
        setup(Stage.Trial(TrialState.Offer(preview)), large)
        field("start-trial").assertIsNotEnabled()
        compose.onNodeWithText("I accept these trial terms.").performScrollTo().performClick()
        resize(small)
        field("start-trial").assertIsEnabled().performClick()
        resize(large)
        field("start-trial").assertIsNotEnabled()
        assertEquals(1, submissions)
    }
}
