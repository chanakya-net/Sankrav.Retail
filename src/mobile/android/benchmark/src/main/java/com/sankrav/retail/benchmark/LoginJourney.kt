package com.sankrav.retail.benchmark

import android.view.KeyEvent
import androidx.benchmark.macro.MacrobenchmarkScope
import androidx.test.platform.app.InstrumentationRegistry
import androidx.test.uiautomator.By
import androidx.test.uiautomator.UiDevice
import androidx.test.uiautomator.Until

private const val READY_MS = 10_000L

internal fun MacrobenchmarkScope.openLogin() {
    startActivityAndWait()
    val device = UiDevice.getInstance(InstrumentationRegistry.getInstrumentation())
    check(device.wait(Until.hasObject(By.res("account-login").enabled(true)), READY_MS)) {
        "Account action was not ready"
    }
}

internal fun openPreferences() {
    val device = UiDevice.getInstance(InstrumentationRegistry.getInstrumentation())
    val preferences = checkNotNull(device.findObject(By.res("preferences")))
    preferences.click()
    check(device.wait(Until.gone(By.res("account-login")), READY_MS)) {
        "Appearance controls did not open"
    }
}
