package com.sankrav.retail.benchmark

import androidx.benchmark.macro.junit4.BaselineProfileRule
import org.junit.Rule
import org.junit.Test

internal class LoginProfiles {
    @get:Rule
    val profile = BaselineProfileRule()

    @Test
    fun startup() {
        profile.collect(
            packageName = TARGET,
            includeInStartupProfile = true,
            filterPredicate = ::appRule,
        ) {
            pressHome()
            openLogin()
        }
    }

    @Test
    fun typing() {
        profile.collect(
            packageName = TARGET,
            filterPredicate = ::appRule,
        ) {
            pressHome()
            openLogin()
            openPreferences()
        }
    }

    // Dependencies ship their own rules. Only merge methods from our unminified app.
    private fun appRule(rule: String) = rule.contains("Lcom/sankrav/retail/")

    private companion object {
        const val TARGET = "com.sankrav.retail.dev.profile"
    }
}
