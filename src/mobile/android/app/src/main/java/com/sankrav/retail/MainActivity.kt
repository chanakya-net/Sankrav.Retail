package com.sankrav.retail

import android.os.Bundle
import android.os.StrictMode
import android.view.WindowManager
import androidx.activity.ComponentActivity
import androidx.activity.compose.ReportDrawnWhen
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.compose.foundation.isSystemInDarkTheme
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.SideEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.withFrameNanos
import androidx.core.view.WindowCompat
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import androidx.lifecycle.viewmodel.compose.viewModel
import com.sankrav.retail.theme.AppearanceStore
import com.sankrav.retail.theme.Brightness

internal class MainActivity : ComponentActivity() {
    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        window.addFlags(WindowManager.LayoutParams.FLAG_SECURE)
        val app = applicationContext
        setContent {
            val model = viewModel { RetailModel(AppearanceStore(app)) { RetailServices.create(app) } }
            val state by model.state.collectAsStateWithLifecycle()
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
            LaunchedEffect(model) {
                withFrameNanos { }
                if (BuildConfig.DEBUG) enforceResponsiveness()
                model.start()
            }
        }
    }

    private fun enforceResponsiveness() {
        val policy =
            StrictMode.ThreadPolicy
                .Builder()
                .detectDiskReads()
                .detectDiskWrites()
                .detectNetwork()
                .penaltyLog()
                .build()
        StrictMode.setThreadPolicy(policy)
    }
}
