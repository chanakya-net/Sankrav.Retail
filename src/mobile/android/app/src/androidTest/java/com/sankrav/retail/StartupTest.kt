package com.sankrav.retail

import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.hasTestTag
import androidx.compose.ui.test.junit4.v2.createAndroidComposeRule
import androidx.compose.ui.test.onNodeWithTag
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.waitUntilAtLeastOneExists
import org.junit.Rule
import org.junit.Test

internal class StartupTest {
    @get:Rule(order = 0)
    val responsiveness = ResponsivenessRule()

    @get:Rule(order = 1)
    val compose = createAndroidComposeRule<MainActivity>()

    @Test
    fun firstFrameAndPreferencesRunUnderTheApplicationThreadPolicy() {
        compose.waitUntilAtLeastOneExists(hasTestTag("preferences"), 10_000)
        compose.waitUntilAtLeastOneExists(hasTestTag("account-login"), 10_000)
        compose.onNodeWithTag("account-login").performScrollTo().assertIsDisplayed()
        compose.onNodeWithTag("preferences").assertIsDisplayed().performClick()
        compose.onNodeWithTag("task").assertIsDisplayed()
        compose.onNodeWithText(compose.activity.getString(R.string.dark)).performScrollTo().performClick()
        compose.onNodeWithText(compose.activity.getString(R.string.system)).performScrollTo().performClick()
    }
}
