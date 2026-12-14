package com.sankrav.retail

import androidx.test.platform.app.InstrumentationRegistry
import com.sankrav.retail.core.storage.AndroidSecretStore
import com.sankrav.retail.core.storage.StorageFailure
import kotlinx.coroutines.runBlocking
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertThrows
import org.junit.Test
import java.io.File
import java.util.UUID

internal class SecureStorageTest {
    private val app = InstrumentationRegistry.getInstrumentation().targetContext

    private fun setup() = AndroidSecretStore(app)

    @Test
    fun keystoreProtectedCiphertextIsScopedToTheOriginalRecord() {
        val first = File(app.noBackupFilesDir, UUID.randomUUID().toString())
        val other = File(app.noBackupFilesDir, UUID.randomUUID().toString())
        val value = "installation-only test"
        try {
            runBlocking { setup().write(first.name, value) }
            val original = first.readBytes()
            assertFalse(original.decodeToString().contains(value))
            assertEquals(value, runBlocking { setup().read(first.name) })
            runBlocking { setup().write(first.name, value) }
            assertFalse(first.readBytes().contentEquals(original))
            other.writeBytes(original)
            assertThrows(StorageFailure::class.java) { runBlocking { setup().read(other.name) } }
            original[original.lastIndex] = (original.last().toInt() xor 1).toByte()
            first.writeBytes(original)
            assertThrows(StorageFailure::class.java) { runBlocking { setup().read(first.name) } }
        } finally {
            first.delete()
            other.delete()
        }
    }
}
