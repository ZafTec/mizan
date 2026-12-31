package com.zaftech.mizan.ui

import android.graphics.BitmapFactory
import androidx.compose.ui.graphics.ImageBitmap
import androidx.compose.ui.graphics.asImageBitmap
import com.zaftech.mizan.api.MizanApi
import java.io.IOException
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext

/** Null when there is no such picture any more, or no connection: pages read as well without it. */
suspend fun storedPicture(api: MizanApi, address: String, widest: Int): ImageBitmap? = try {
    val bytes = api.storedPhoto(address)
    withContext(Dispatchers.Default) {
        val size = BitmapFactory.Options().apply { inJustDecodeBounds = true }
        BitmapFactory.decodeByteArray(bytes, 0, bytes.size, size)
        // A camera's full picture would take more memory than the screen can show.
        val options = BitmapFactory.Options().apply { inSampleSize = (size.outWidth / widest).coerceAtLeast(1) }
        BitmapFactory.decodeByteArray(bytes, 0, bytes.size, options)?.asImageBitmap()
    }
} catch (_: IOException) {
    null
}
