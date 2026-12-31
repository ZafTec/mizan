package com.zaftech.mizan

import android.app.Activity
import android.content.Intent
import android.graphics.Bitmap
import android.speech.RecognizerIntent
import androidx.activity.result.ActivityResult
import androidx.activity.result.ActivityResultRegistry
import androidx.activity.result.ActivityResultRegistryOwner
import androidx.activity.result.contract.ActivityResultContract
import androidx.activity.result.contract.ActivityResultContracts.CreateDocument
import androidx.activity.result.contract.ActivityResultContracts.PickVisualMedia
import androidx.activity.result.contract.ActivityResultContracts.StartActivityForResult
import androidx.core.app.ActivityOptionsCompat
import androidx.core.net.toUri
import java.io.File

/** The phone's own apps: one that hears a meal, one with a photo of it, and one that keeps files. */
object PhoneApps : ActivityResultRegistryOwner {
    /** The last one that was made. */
    var document: File? = null
        private set

    override val activityResultRegistry = object : ActivityResultRegistry() {
        override fun <I, O> onLaunch(requestCode: Int, contract: ActivityResultContract<I, O>, input: I, options: ActivityOptionsCompat?) {
            when (contract) {
                is StartActivityForResult -> {
                    val heard = Intent().putStringArrayListExtra(RecognizerIntent.EXTRA_RESULTS, arrayListOf("two eggs, shiro and water"))
                    dispatchResult(requestCode, ActivityResult(Activity.RESULT_OK, heard))
                }
                is PickVisualMedia -> {
                    val photo = File.createTempFile("meal", ".png").apply { deleteOnExit() }
                    photo.outputStream().use {
                        Bitmap.createBitmap(40, 30, Bitmap.Config.ARGB_8888).compress(Bitmap.CompressFormat.PNG, 100, it)
                    }
                    dispatchResult(requestCode, photo.toUri())
                }
                is CreateDocument -> {
                    document = File.createTempFile("document", ".json").apply { deleteOnExit() }
                    dispatchResult(requestCode, document!!.toUri())
                }
                else -> error("Unexpected $contract")
            }
        }
    }
}
