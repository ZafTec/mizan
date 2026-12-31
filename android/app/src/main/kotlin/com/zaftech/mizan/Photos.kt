package com.zaftech.mizan

import android.content.Context
import android.graphics.Bitmap
import android.graphics.ImageDecoder
import android.net.Uri
import androidx.core.content.FileProvider
import androidx.core.net.toUri
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import java.io.ByteArrayOutputStream
import java.io.File
import java.io.FileNotFoundException
import java.io.IOException
import java.nio.ByteBuffer
import kotlin.math.max
import kotlin.math.roundToInt

/** The photo is gone, may no longer be read, or is not one. */
class PhotoException(cause: Exception) : IOException(cause)

/** Photos on their way to the assistant. */
class Photos(context: Context) {
    private val context = context.applicationContext
    private val taken = File(this.context.cacheDir, "photos/taken.jpg")

    /** Where the camera leaves its picture. The next picture takes its place. */
    fun picture(): Uri {
        taken.parentFile?.mkdirs()
        return FileProvider.getUriForFile(context, "${context.packageName}.photos", taken)
    }

    /**
     * The photo as a JPEG that is large enough to tell the food. Drawing it anew also leaves behind what the
     * camera wrote into the file, such as the place. No side is longer than [longest] pixels.
     */
    suspend fun read(address: String, longest: Float = LONGEST_SIDE): ByteArray = withContext(Dispatchers.IO) {
        try {
            val file = context.contentResolver.openInputStream(address.toUri())?.use { it.readBytes() }
                ?: throw FileNotFoundException(address)
            val picture = ImageDecoder.decodeBitmap(ImageDecoder.createSource(ByteBuffer.wrap(file))) { decoder, info, _ ->
                decoder.allocator = ImageDecoder.ALLOCATOR_SOFTWARE
                val scale = longest / max(info.size.width, info.size.height)
                if (scale < 1) {
                    decoder.setTargetSize(side(info.size.width, scale), side(info.size.height, scale))
                }
            }
            ByteArrayOutputStream().also { picture.compress(Bitmap.CompressFormat.JPEG, QUALITY, it) }.toByteArray()
        } catch (e: IOException) {
            throw PhotoException(e)
        } catch (e: SecurityException) {
            throw PhotoException(e)
        }
    }

    /** Deletes the camera's picture. One from the person's own photos stays where it is. */
    fun forget() {
        taken.delete()
    }

    private fun side(pixels: Int, scale: Float) = (pixels * scale).roundToInt().coerceAtLeast(1)

    private companion object {
        const val LONGEST_SIDE = 1600f
        const val QUALITY = 85
    }
}
