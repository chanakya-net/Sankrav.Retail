package com.sankrav.retail

import android.os.StrictMode
import androidx.test.platform.app.InstrumentationRegistry
import org.junit.Assert.assertTrue
import org.junit.Test
import java.io.File

internal class ResponsivenessTest {
    @Test
    fun directBlockingReadsReachTheFailureListener() {
        val instrumentation = InstrumentationRegistry.getInstrumentation()
        val file = File(instrumentation.targetContext.filesDir, "probe")
        val violations = mutableListOf<String>()
        lateinit var previous: StrictMode.ThreadPolicy
        instrumentation.runOnMainSync {
            previous = StrictMode.getThreadPolicy()
            StrictMode.setThreadPolicy(responsivenessPolicy { violations.add(it) })
        }
        try {
            instrumentation.runOnMainSync { check(!file.exists()) }
            instrumentation.waitForIdleSync()
        } finally {
            instrumentation.runOnMainSync { StrictMode.setThreadPolicy(previous) }
        }
        assertTrue(violations.toString(), violations.contains("DiskReadViolation"))
    }
}
