package com.zaftech.mizan.ui

import android.app.Activity
import android.content.ActivityNotFoundException
import android.content.Intent
import android.net.Uri
import android.speech.RecognizerIntent
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.PickVisualMediaRequest
import androidx.activity.result.contract.ActivityResultContracts.PickVisualMedia
import androidx.activity.result.contract.ActivityResultContracts.StartActivityForResult
import androidx.activity.result.contract.ActivityResultContracts.TakePicture
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.offset
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R

/**
 * Ways to tell the assistant something without typing. The phone's own apps listen, take the picture and show the
 * photos. [prompt] is what the person is asked to say, and [picture] is where the camera leaves its photo.
 */
@Composable
fun PhoneInputs(
    prompt: String,
    onHeard: (String) -> Unit,
    onPhoto: ((Uri) -> Unit)?,
    picture: () -> Uri,
    modifier: Modifier = Modifier,
) {
    var missing by remember { mutableStateOf(false) }
    val speech = rememberLauncherForActivityResult(StartActivityForResult()) { result ->
        val heard = result.data?.getStringArrayListExtra(RecognizerIntent.EXTRA_RESULTS)?.firstOrNull()
        // Shown first: words that were misheard would cost an answer.
        if (result.resultCode == Activity.RESULT_OK && !heard.isNullOrBlank()) onHeard(heard)
    }
    val camera = rememberLauncherForActivityResult(TakePicture()) { taken -> if (taken) onPhoto?.invoke(picture()) }
    val gallery = rememberLauncherForActivityResult(PickVisualMedia()) { photo -> photo?.let { onPhoto?.invoke(it) } }
    val start = { launch: () -> Unit ->
        missing = try {
            launch()
            false
        } catch (_: ActivityNotFoundException) {
            true
        }
    }

    Column(modifier) {
        // The drawings line up with the page; the targets keep their empty edge.
        Row(Modifier.offset(x = (-12).dp)) {
            IconAction(R.drawable.ic_mic, stringResource(R.string.speak), {
                start {
                    speech.launch(
                        Intent(RecognizerIntent.ACTION_RECOGNIZE_SPEECH)
                            .putExtra(RecognizerIntent.EXTRA_LANGUAGE_MODEL, RecognizerIntent.LANGUAGE_MODEL_FREE_FORM)
                            .putExtra(RecognizerIntent.EXTRA_PROMPT, prompt),
                    )
                }
            })
            if (onPhoto != null) {
                IconAction(R.drawable.ic_camera, stringResource(R.string.take_photo), { start { camera.launch(picture()) } })
                IconAction(
                    R.drawable.ic_image,
                    stringResource(R.string.choose_photo),
                    { start { gallery.launch(PickVisualMediaRequest(PickVisualMedia.ImageOnly)) } },
                )
            }
        }
        if (missing) MutedText(stringResource(R.string.no_app_for_it))
    }
}
