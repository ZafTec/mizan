package com.zaftech.mizan.ui

import android.content.ClipData
import androidx.compose.animation.AnimatedContent
import androidx.compose.animation.core.LinearOutSlowInEasing
import androidx.compose.animation.core.tween
import androidx.compose.animation.fadeIn
import androidx.compose.animation.fadeOut
import androidx.compose.animation.scaleIn
import androidx.compose.animation.togetherWith
import androidx.compose.foundation.layout.size
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.MaterialTheme
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.ClipEntry
import androidx.compose.ui.platform.LocalClipboard
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.ui.theme.ledger
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch

/** Copies [text], and shows a tick for a moment once that is done. */
@Composable
fun CopyAction(text: String, modifier: Modifier = Modifier) {
    val clipboard = LocalClipboard.current
    val scope = rememberCoroutineScope()
    val label = stringResource(R.string.app_name)
    var copied by remember { mutableIntStateOf(0) }
    LaunchedEffect(copied) {
        if (copied > 0) {
            delay(COPIED_MS)
            copied = 0
        }
    }
    val swap = tween<Float>(180, easing = LinearOutSlowInEasing)
    IconButton(
        {
            scope.launch {
                clipboard.setClipEntry(ClipEntry(ClipData.newPlainText(label, text)))
                copied++
            }
        },
        modifier.size(48.dp),
    ) {
        AnimatedContent(
            copied > 0,
            transitionSpec = { fadeIn(swap) + scaleIn(swap, 0.95f) togetherWith fadeOut(swap) },
            label = "copy",
        ) { done ->
            Icon(
                painterResource(if (done) R.drawable.ic_check else R.drawable.ic_copy),
                stringResource(if (done) R.string.copied else R.string.copy),
                Modifier.size(20.dp).semantics { if (done) liveRegion = LiveRegionMode.Polite },
                tint = if (done) MaterialTheme.ledger.teal else MaterialTheme.colorScheme.onSurfaceVariant,
            )
        }
    }
}

private const val COPIED_MS = 2_000L
