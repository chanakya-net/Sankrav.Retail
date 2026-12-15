package com.sankrav.retail

import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.assertTextEquals
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.compose.ui.test.onNodeWithTag
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.performTextInput
import com.sankrav.retail.features.auth.AuthAction
import com.sankrav.retail.features.auth.AuthState
import com.sankrav.retail.features.auth.AuthStep
import com.sankrav.retail.features.auth.Challenge
import com.sankrav.retail.theme.RetailTheme
import org.junit.Assert.assertEquals
import org.junit.Rule
import org.junit.Test
import java.time.Instant

internal class VerificationTransitionTest {
    @get:Rule
    val compose = createComposeRule()

    private fun setup(initial: AuthState): List<AuthAction> {
        var form by mutableStateOf(initial)
        val actions = mutableListOf<AuthAction>()
        val events =
            RetailEvents(
                shell = {},
                authentication = { action ->
                    actions.add(action)
                    if (action is AuthAction.Edit) form = action.value
                    if (action is AuthAction.Navigate) form = form.open(action.step)
                },
                setup = {},
                trial = {},
                billing = {},
            )
        compose.setContent { RetailTheme { WindowContent(RetailState(stage = Stage.Auth(form)), events, null) } }
        return actions
    }

    @Test
    fun inboxMasksTheAddressAndEditKeepsTheOriginalDestination() {
        val email = "merchant@example.test"
        val actions = setup(AuthState(AuthStep.VerifyEmail, identifier = email))
        compose.onNodeWithText(email).assertDoesNotExist()
        compose.onNodeWithText("m•••@example.test").performScrollTo().assertIsDisplayed()
        compose.onNodeWithText("Edit").performScrollTo().performClick()
        compose.onNodeWithTag("email").assertTextEquals(email)
        assertEquals(AuthStep.Register, (actions.single() as AuthAction.Navigate).step)
    }

    @Test
    fun resetResendAndReturnAreSeparateActions() {
        val actions = setup(AuthState(AuthStep.ResetSent, identifier = "merchant@example.test"))
        compose.onNodeWithText("Resend reset link").performScrollTo().performClick()
        assertEquals(AuthAction.Resend, actions.single())
        compose.onNodeWithText("Back to login").performScrollTo().performClick()
        assertEquals(AuthStep.Login, (actions.last() as AuthAction.Navigate).step)
    }

    @Test
    fun expiredChallengeOffersResendWithoutAnEditableCode() {
        val expired = Challenge("expired", "••••1234", Instant.EPOCH, Instant.EPOCH)
        val actions = setup(AuthState(AuthStep.VerifyLogin, challenge = expired))
        compose.onNodeWithTag("verification-code").assertDoesNotExist()
        compose.onNodeWithText("Confirm code").assertDoesNotExist()
        compose.onNodeWithText("Send a new code").performScrollTo().performClick()
        assertEquals(AuthAction.Resend, actions.single())
    }

    @Test
    fun codeEditBeforeCooldownReturnsToEnrollmentWithoutResending() {
        val future = Instant.now().plusSeconds(300)
        val waiting = Challenge("waiting", "••••1234", future, future)
        val actions = setup(AuthState(AuthStep.VerifyRegister, phone = "9000012345", challenge = waiting))
        compose.onNodeWithText("Send a new code").assertDoesNotExist()
        compose.onNodeWithText("Edit").performScrollTo().performClick()
        compose.onNodeWithTag("phone").assertTextEquals("9000012345")
        assertEquals(AuthStep.PhoneRegister, (actions.single() as AuthAction.Navigate).step)
    }

    @Test
    fun replacingTheChallengeClearsTheOldCodeFromTheNativeField() {
        val challenge = Challenge("first", "••••1234", Instant.EPOCH, Instant.now().plusSeconds(300))
        var form by mutableStateOf(AuthState(step = AuthStep.VerifyLogin, challenge = challenge))
        val events = RetailEvents({}, { if (it is AuthAction.Edit) form = it.value }, {}, {}, {})
        compose.setContent { RetailTheme { WindowContent(RetailState(stage = Stage.Auth(form)), events, null) } }
        val code = compose.onNodeWithTag("verification-code")
        code.performTextInput("123456")
        compose.runOnIdle {
            assertEquals("123456", form.code)
            form = form.copy(challenge = challenge.copy(id = "second"), code = "")
        }
        code.assertTextEquals("")
        code.performTextInput("7")
        compose.runOnIdle { assertEquals("7", form.code) }
    }
}
