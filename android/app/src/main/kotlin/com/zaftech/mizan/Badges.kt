package com.zaftech.mizan

import android.graphics.BitmapFactory
import android.graphics.ImageDecoder
import android.graphics.drawable.Drawable
import androidx.compose.ui.graphics.ImageBitmap
import androidx.compose.ui.graphics.asImageBitmap
import com.zaftech.mizan.api.MizanApi
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import java.io.IOException
import java.nio.ByteBuffer
import java.util.concurrent.ConcurrentHashMap

/**
 * The pictures of the badges. Mizan's own come in three forms at addresses that differ in one part, as
 * `design/achievement-badges/README.md` describes; one that an administrator uploaded has a single form.
 */
class Badges(private val api: MizanApi, private val publicOrigin: String) {
    private val small = ConcurrentHashMap<String, ImageBitmap>()

    /** The picture for a list when it is here already, so that a row does not blink. */
    fun ready(address: String): ImageBitmap? = small[address]

    /** Null when it cannot be had: a name reads as well without its picture. */
    suspend fun small(address: String): ImageBitmap? = small[address] ?: try {
        val bytes = api.storedPhoto(address)
        withContext(Dispatchers.Default) { BitmapFactory.decodeByteArray(bytes, 0, bytes.size)?.asImageBitmap() }
            ?.also { small[address] = it }
    } catch (_: IOException) {
        null
    }

    /** The large picture; [folding] itself out of a flat sheet when it can. */
    suspend fun large(address: String, folding: Boolean): Drawable? {
        val still = address.replace(SMALL, "/badges/512/")
        val moving = address.replace(SMALL, "/badges/fold/").removeSuffix(".png") + ".webp"
        return (if (folding && SMALL in address) decoded(moving) else null) ?: decoded(still)
    }

    fun ofLevel(name: String): String? = "$publicOrigin${SMALL}level-${name.lowercase()}.png".takeIf { name in DRAWN_LEVELS }

    private suspend fun decoded(address: String): Drawable? = try {
        val bytes = api.storedPhoto(address)
        withContext(Dispatchers.Default) { ImageDecoder.decodeDrawable(ImageDecoder.createSource(ByteBuffer.wrap(bytes))) }
    } catch (_: IOException) {
        null
    }

    private companion object {
        const val SMALL = "/badges/128/"
        val DRAWN_LEVELS = setOf("Bronze", "Silver", "Gold")
    }
}
