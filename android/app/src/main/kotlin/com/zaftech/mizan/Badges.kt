package com.zaftech.mizan

import android.graphics.BitmapFactory
import android.graphics.ImageDecoder
import android.graphics.drawable.Drawable
import androidx.compose.ui.graphics.ImageBitmap
import androidx.compose.ui.graphics.asImageBitmap
import com.zaftech.mizan.api.Achievement
import com.zaftech.mizan.api.MizanApi
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import java.io.IOException
import java.nio.ByteBuffer
import java.util.concurrent.ConcurrentHashMap

/** Fetches the pictures of the badges. The API says where each one is. */
class Badges(private val api: MizanApi) {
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

    /** The badge at full size; [folding] itself out of a flat sheet when it can. */
    suspend fun large(badge: Achievement, folding: Boolean): Drawable? =
        badge.foldingIconUrl?.takeIf { folding }?.let { decoded(it) } ?: (badge.largeIconUrl ?: badge.iconUrl)?.let { decoded(it) }

    private suspend fun decoded(address: String): Drawable? = try {
        val bytes = api.storedPhoto(address)
        withContext(Dispatchers.Default) { ImageDecoder.decodeDrawable(ImageDecoder.createSource(ByteBuffer.wrap(bytes))) }
    } catch (_: IOException) {
        null
    }
}
