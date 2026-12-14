package com.sankrav.retail

import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.compose.ui.test.assertTextEquals
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.compose.ui.test.onNodeWithTag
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
