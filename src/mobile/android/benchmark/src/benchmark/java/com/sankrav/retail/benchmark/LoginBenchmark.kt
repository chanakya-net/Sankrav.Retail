package com.sankrav.retail.benchmark

import androidx.benchmark.macro.CompilationMode
import androidx.benchmark.macro.FrameTimingMetric
import androidx.benchmark.macro.StartupMode
import androidx.benchmark.macro.StartupTimingMetric
import androidx.benchmark.macro.junit4.MacrobenchmarkRule
import org.junit.Rule
import org.junit.Test

internal class LoginBenchmark {
    @get:Rule
    val benchmark = MacrobenchmarkRule()

    @Test
    fun coldLaunchToAccountReady() {
        benchmark.measureRepeated(
            packageName = TARGET,
            metrics = listOf(StartupTimingMetric(), FrameTimingMetric()),
            compilationMode = CompilationMode.Partial(),
            startupMode = StartupMode.COLD,
            iterations = 20,
            setupBlock = { pressHome() },
        ) {
            openLogin()
        }
    }

    @Test
    fun openingPreferencesFrames() {
        benchmark.measureRepeated(
            packageName = TARGET,
            metrics = listOf(FrameTimingMetric()),
            compilationMode = CompilationMode.Partial(),
            iterations = 20,
            setupBlock = { openLogin() },
        ) {
            openPreferences()
        }
    }

    private companion object {
        const val TARGET = "com.sankrav.retail.dev.benchmark"
    }
}
