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
    check(device.wait(Until.hasObject(By.res("identifier").enabled(true)), READY_MS)) {
        "Login input was not ready"
    }
}

internal fun typeIdentifier() {
    val device = UiDevice.getInstance(InstrumentationRegistry.getInstrumentation())
    val input = checkNotNull(device.findObject(By.res("identifier")))
    input.click()
    input.clear()
    device.pressKeyCode(KeyEvent.KEYCODE_T)
    check(device.wait(Until.hasObject(By.res("identifier").text("t")), READY_MS)) {
        "First keystroke did not reach the login field"
    }
}
