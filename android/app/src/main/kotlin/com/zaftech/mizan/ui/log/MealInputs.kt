package com.zaftech.mizan.ui.log

import android.app.Activity
import android.content.ActivityNotFoundException
import android.content.Intent
import android.speech.RecognizerIntent
import androidx.activity.compose.rememberLauncherForActivityResult
import androidx.activity.result.PickVisualMediaRequest
import androidx.activity.result.contract.ActivityResultContracts.PickVisualMedia
import androidx.activity.result.contract.ActivityResultContracts.StartActivityForResult
import androidx.activity.result.contract.ActivityResultContracts.TakePicture
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.padding
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.QuietButton

private val Joined = Regex("""[\d,;]|\b(and|with|plus)\b""", RegexOption.IGNORE_CASE)

/** A meal in the person's own words rather than the name of one food; the web app tells them apart the same way. */
internal fun readsAsSentence(text: String): Boolean {
    val words = text.trim()
    return words.length >= 2 && (Joined.containsMatchIn(words) || words.split(Regex("""\s+""")).size >= 4)
}

/** Ways to tell a meal without typing. The phone's own apps listen, take the picture and show the photos. */
@Composable
internal fun MealInputs(actions: LogActions, modifier: Modifier = Modifier) {
    var missing by remember { mutableStateOf(false) }
    val speech = rememberLauncherForActivityResult(StartActivityForResult()) { result ->
        val heard = result.data?.getStringArrayListExtra(RecognizerIntent.EXTRA_RESULTS)?.firstOrNull()
        // Shown first: a misheard meal would cost an estimate.
        if (result.resultCode == Activity.RESULT_OK && !heard.isNullOrBlank()) actions.onSearch(heard)
    }
    val camera = rememberLauncherForActivityResult(TakePicture()) { taken -> if (taken) actions.onPhoto(actions.picture()) }
    val gallery = rememberLauncherForActivityResult(PickVisualMedia()) { photo -> photo?.let(actions.onPhoto) }
    val start = { launch: () -> Unit ->
        missing = try {
            launch()
            false
        } catch (_: ActivityNotFoundException) {
            true
        }
    }
    val prompt = stringResource(R.string.say_what_you_ate)

    Column(modifier) {
        Row {
            QuietButton(stringResource(R.string.speak), {
                start {
                    speech.launch(
                        Intent(RecognizerIntent.ACTION_RECOGNIZE_SPEECH)
                            .putExtra(RecognizerIntent.EXTRA_LANGUAGE_MODEL, RecognizerIntent.LANGUAGE_MODEL_FREE_FORM)
                            .putExtra(RecognizerIntent.EXTRA_PROMPT, prompt),
                    )
                }
            })
            QuietButton(stringResource(R.string.take_photo), { start { camera.launch(actions.picture()) } })
            QuietButton(
                stringResource(R.string.choose_photo),
                { start { gallery.launch(PickVisualMediaRequest(PickVisualMedia.ImageOnly)) } },
            )
        }
        if (missing) MutedText(stringResource(R.string.no_app_for_it), Modifier.padding(horizontal = 12.dp))
    }
}
