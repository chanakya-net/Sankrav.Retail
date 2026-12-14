package com.sankrav.retail.core.storage

import android.content.Context
import android.security.keystore.KeyGenParameterSpec
import android.security.keystore.KeyProperties
import android.util.AtomicFile
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import kotlinx.coroutines.withContext
import java.io.File
import java.io.IOException
import java.security.GeneralSecurityException
import java.security.KeyStore
import java.security.ProviderException
import javax.crypto.Cipher
import javax.crypto.KeyGenerator
import javax.crypto.SecretKey
import javax.crypto.spec.GCMParameterSpec

internal class AndroidSecretStore(
    private val app: Context,
) : SecretStore {
    private val mutex = Mutex()

    override suspend fun read(name: String): String? =
        access(name) { file ->
            if (file.baseFile.exists()) decrypt(name, file.readFully()) else null
        }

    override suspend fun write(
        name: String,
        value: String,
    ) {
        access(name) { file ->
            // Removing a credential must also work when encryption or allocation fails.
            if (value.isEmpty()) {
                file.delete()
                if (file.baseFile.exists()) throw StorageFailure()
                return@access
            }
            val cipher = Cipher.getInstance(TRANSFORMATION)
            cipher.init(Cipher.ENCRYPT_MODE, installationKey())
            cipher.updateAAD(name.toByteArray())
            val bytes = cipher.iv + cipher.doFinal(value.toByteArray())
            val output = file.startWrite()
            try {
                output.write(bytes)
                output.fd.sync()
                file.finishWrite(output)
            } catch (error: IOException) {
                file.failWrite(output)
                throw error
            }
            // AtomicFile may only log a failed rename. Prove persistence before sending a one-use command.
            if (!file.readFully().contentEquals(bytes)) throw StorageFailure()
        }
    }

    private suspend fun <T> access(
        name: String,
        action: (AtomicFile) -> T,
    ): T =
        withContext(Dispatchers.IO) {
            require(name.matches(Regex("[a-zA-Z0-9-]+"))) { "Invalid storage key" }
            mutex.withLock {
                try {
                    action(AtomicFile(File(app.noBackupFilesDir, name)))
                } catch (_: IOException) {
                    throw StorageFailure()
                } catch (_: GeneralSecurityException) {
                    throw StorageFailure()
                } catch (_: ProviderException) {
                    throw StorageFailure()
                }
            }
        }

    private fun decrypt(
        name: String,
        bytes: ByteArray,
    ): String {
        if (bytes.size < IV_BYTES + TAG_BITS / Byte.SIZE_BITS) throw StorageFailure()
        val cipher = Cipher.getInstance(TRANSFORMATION)
        cipher.init(Cipher.DECRYPT_MODE, installationKey(), GCMParameterSpec(TAG_BITS, bytes, 0, IV_BYTES))
        cipher.updateAAD(name.toByteArray())
        return cipher.doFinal(bytes, IV_BYTES, bytes.size - IV_BYTES).decodeToString()
    }

    private fun installationKey(): SecretKey {
        val store = KeyStore.getInstance(KEYSTORE).apply { load(null) }
        val existing = store.getKey(KEY_NAME, null)
        if (existing is SecretKey) return existing
        val spec =
            KeyGenParameterSpec
                .Builder(KEY_NAME, KeyProperties.PURPOSE_ENCRYPT or KeyProperties.PURPOSE_DECRYPT)
                .setKeySize(256)
                .setBlockModes(KeyProperties.BLOCK_MODE_GCM)
                .setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE)
                .build()
        return KeyGenerator
            .getInstance(KeyProperties.KEY_ALGORITHM_AES, KEYSTORE)
            .apply { init(spec) }
            .generateKey()
    }

    private companion object {
        const val IV_BYTES = 12
        const val TAG_BITS = 128
        const val KEY_NAME = "merchant-secrets-v1"
        const val KEYSTORE = "AndroidKeyStore"
        const val TRANSFORMATION = "AES/GCM/NoPadding"
    }
}
