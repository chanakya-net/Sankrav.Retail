package com.sankrav.retail

import android.content.Intent
import androidx.compose.ui.test.assertIsDisplayed
import androidx.compose.ui.test.hasTestTag
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.junit4.v2.createAndroidComposeRule
import androidx.compose.ui.test.onNodeWithTag
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.waitUntilAtLeastOneExists
import androidx.core.net.toUri
import androidx.test.platform.app.InstrumentationRegistry
import androidx.test.runner.lifecycle.ActivityLifecycleCallback
import androidx.test.runner.lifecycle.ActivityLifecycleMonitorRegistry
import androidx.test.runner.lifecycle.Stage
import com.sankrav.retail.core.storage.AndroidSecretStore
import kotlinx.coroutines.runBlocking
import org.junit.Rule
import org.junit.Test

internal class StartupTest {
    @get:Rule(order = 0)
    val responsiveness = ResponsivenessRule()

    @get:Rule(order = 1)
    val compose = createAndroidComposeRule<MainActivity>()

    @Test
    fun browserReturnBeforeFirstCompositionConsumesAnExpiredAttempt() {
        compose.waitUntilAtLeastOneExists(hasTestTag("account-login"), 10_000)
        val instrumentation = InstrumentationRegistry.getInstrumentation()
        val store = AndroidSecretStore(instrumentation.targetContext)
        val origin = BuildConfig.MERCHANT_API.removeSuffix("/api/")
        val callback = "$origin/app-return/android#" + "A".repeat(43)
        val expired = """{"attempt":"old","verifier":"old","installation":"old","deadline":1,"owner":null}"""
        val monitor = ActivityLifecycleMonitorRegistry.getInstance()
        val onCreate =
            ActivityLifecycleCallback { activity, stage ->
                if (activity is MainActivity && stage == Stage.CREATED) {
                    // Preserve ActivityScenario's launch action so it can track the restored activity.
                    val returnIntent = Intent(activity.intent).setData(callback.toUri())
                    instrumentation.callActivityOnNewIntent(activity, returnIntent)
                }
            }
        try {
            runBlocking { store.write("account-pending", expired) }
            monitor.addLifecycleCallback(onCreate)
            compose.activityRule.scenario.recreate()
            val restart = compose.activity.getString(R.string.account_restart)
            compose.waitUntilAtLeastOneExists(hasText(restart), 10_000)
        } finally {
            monitor.removeLifecycleCallback(onCreate)
            runBlocking {
                store.write("account-pending", "")
                store.write("account-spent", "")
            }
        }
    }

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
