package com.zaftech.mizan.auth

import android.security.keystore.KeyGenParameterSpec
import android.security.keystore.KeyProperties
import android.util.AtomicFile
import android.util.Log
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.Json
import java.io.File
import java.io.FileNotFoundException
import java.io.IOException
import java.security.GeneralSecurityException
import java.security.KeyStore
import javax.crypto.Cipher
import javax.crypto.KeyGenerator
import javax.crypto.SecretKey
import javax.crypto.spec.GCMParameterSpec

@Serializable
data class Tokens(val access: String, val refresh: String, val expiresAtMillis: Long)

/** A sign-in that is open in the browser. Kept on disk because Android may end the app meanwhile. */
@Serializable
data class PendingSignIn(val state: String, val verifier: String)

@Serializable
data class AuthRecord(val tokens: Tokens? = null, val pending: PendingSignIn? = null)

interface AuthStore {
    fun read(): AuthRecord
    fun write(record: AuthRecord)
}

/** Keeps the record in one file, encrypted with a key that never leaves the Android Keystore. */
class KeystoreAuthStore(directory: File) : AuthStore {
    private val file = AtomicFile(File(directory, "auth"))

    override fun read(): AuthRecord {
        val bytes = try {
            file.readFully()
        } catch (_: FileNotFoundException) {
            return AuthRecord()
        }
        return try {
            val cipher = Cipher.getInstance(TRANSFORMATION)
            cipher.init(Cipher.DECRYPT_MODE, key(), GCMParameterSpec(TAG_BITS, bytes, 0, IV_BYTES))
            Json.decodeFromString(cipher.doFinal(bytes, IV_BYTES, bytes.size - IV_BYTES).decodeToString())
        } catch (e: GeneralSecurityException) {
            unreadable(e)
        } catch (e: IllegalArgumentException) {
            unreadable(e)
        }
    }

    override fun write(record: AuthRecord) {
        val cipher = Cipher.getInstance(TRANSFORMATION)
        cipher.init(Cipher.ENCRYPT_MODE, key())
        val sealed = cipher.iv + cipher.doFinal(Json.encodeToString(record).encodeToByteArray())
        val out = file.startWrite()
        try {
            out.write(sealed)
            file.finishWrite(out)
        } catch (e: IOException) {
            file.failWrite(out)
            throw e
        }
    }

    /** The key was lost or the file damaged. Nothing can recover it, so the person signs in again. */
    private fun unreadable(e: Exception): AuthRecord {
        // Only the type: a parser message can quote what it read.
        Log.w("Mizan", "The saved sign-in could not be read: ${e.javaClass.simpleName}")
        return AuthRecord()
    }

    private fun key(): SecretKey {
        val keystore = KeyStore.getInstance(PROVIDER).apply { load(null) }
        (keystore.getKey(ALIAS, null) as? SecretKey)?.let { return it }
        return KeyGenerator.getInstance(KeyProperties.KEY_ALGORITHM_AES, PROVIDER).run {
            init(
                KeyGenParameterSpec.Builder(ALIAS, KeyProperties.PURPOSE_ENCRYPT or KeyProperties.PURPOSE_DECRYPT)
                    .setBlockModes(KeyProperties.BLOCK_MODE_GCM)
                    .setEncryptionPaddings(KeyProperties.ENCRYPTION_PADDING_NONE)
                    .build(),
            )
            generateKey()
        }
    }

    private companion object {
        const val PROVIDER = "AndroidKeyStore"
        const val ALIAS = "mizan-auth"
        const val TRANSFORMATION = "AES/GCM/NoPadding"
        const val IV_BYTES = 12
        const val TAG_BITS = 128
    }
}
