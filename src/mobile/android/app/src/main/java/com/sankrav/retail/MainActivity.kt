package com.sankrav.retail

import android.content.ActivityNotFoundException
import android.content.Intent
import android.os.Bundle
import android.os.StrictMode
import android.view.WindowManager
import androidx.activity.ComponentActivity
import androidx.activity.compose.ReportDrawnWhen
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.activity.viewModels
import androidx.browser.customtabs.CustomTabsIntent
import androidx.compose.foundation.isSystemInDarkTheme
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.SideEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.withFrameNanos
import androidx.core.net.toUri
import androidx.core.view.WindowCompat
import androidx.lifecycle.compose.LifecycleResumeEffect
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import androidx.lifecycle.viewmodel.initializer
import androidx.lifecycle.viewmodel.viewModelFactory
import com.sankrav.retail.theme.AppearanceStore
import com.sankrav.retail.theme.Brightness

internal class MainActivity : ComponentActivity() {
    // A restored singleTask activity can receive its browser return before the first composition.
    private val model by viewModels<RetailModel> {
        val app = applicationContext
        viewModelFactory {
            initializer { RetailModel(AppearanceStore(app)) { RetailServices.create(app) } }
        }
    }

    override fun onNewIntent(intent: Intent) {
        super.onNewIntent(intent)
        model.returned(intent.dataString)
        intent.data = null
        setIntent(intent)
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        if (BuildConfig.DEBUG) {
            val policy =
                StrictMode.ThreadPolicy
                    .Builder(StrictMode.getThreadPolicy())
                    .detectDiskReads()
                    .detectDiskWrites()
                    .detectNetwork()
                    .penaltyLog()
                    .build()
            StrictMode.setThreadPolicy(policy)
        }
        enableEdgeToEdge()
        window.addFlags(WindowManager.LayoutParams.FLAG_SECURE)
        model.returned(intent.dataString)
        intent.data = null
        setContent {
            val state by model.state.collectAsStateWithLifecycle()
            LaunchedEffect(state.browser) {
                val url = state.browser ?: return@LaunchedEffect
                try {
                    CustomTabsIntent.Builder().build().launchUrl(this@MainActivity, url.toUri())
                    model.launched(true)
                } catch (_: ActivityNotFoundException) {
                    model.launched(false)
                }
            }
            val light =
                when (state.appearance?.mode) {
                    Brightness.Dark -> false
                    Brightness.Light -> true
                    else -> !isSystemInDarkTheme()
                }
            SideEffect {
                val bars = WindowCompat.getInsetsController(window, window.decorView)
                bars.isAppearanceLightStatusBars = light
                bars.isAppearanceLightNavigationBars = light
            }
            RetailScreen(state, model.events)
            ReportDrawnWhen { state.stage != Stage.Starting && !state.busy }
            LifecycleResumeEffect(model) {
                model.resume()
                model.closed()
                onPauseOrDispose { model.pause() }
            }
            LaunchedEffect(model) {
                withFrameNanos { }
                model.start()
            }
        }
    }
}
