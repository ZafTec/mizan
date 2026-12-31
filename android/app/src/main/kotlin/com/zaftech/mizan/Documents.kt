package com.zaftech.mizan

import android.content.Context
import android.provider.DocumentsContract
import android.util.Log
import androidx.core.net.toUri
import java.io.FileNotFoundException
import java.io.IOException
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext

/** The place that was chosen does not take the file. */
class DocumentException(cause: Exception) : IOException(cause)

/** Files that the person keeps where they choose. */
class Documents(context: Context) {
    private val context = context.applicationContext

    /** Fills the new document at [address] with what [load] brings. Without that, no empty file stays behind. */
    suspend fun fill(address: String, load: suspend () -> ByteArray) {
        var filled = false
        try {
            val bytes = load()
            write(address, bytes)
            filled = true
        } finally {
            if (!filled) remove(address)
        }
    }

    private suspend fun write(address: String, bytes: ByteArray) = withContext(Dispatchers.IO) {
        try {
            val document = context.contentResolver.openOutputStream(address.toUri()) ?: throw FileNotFoundException(address)
            document.use { it.write(bytes) }
        } catch (e: IOException) {
            throw DocumentException(e)
        } catch (e: SecurityException) {
            throw DocumentException(e)
        }
    }

    private fun remove(address: String) {
        try {
            DocumentsContract.deleteDocument(context.contentResolver, address.toUri())
        } catch (e: Exception) {
            // Any app may keep the document, and each refuses in its own way.
            Log.i("Mizan", "An empty document stays: ${e.javaClass.simpleName}")
        }
    }
}
