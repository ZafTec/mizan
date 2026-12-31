package com.zaftech.mizan.ui.achievements

import android.graphics.SurfaceTexture
import android.media.MediaDataSource
import android.media.MediaPlayer
import android.view.Surface
import android.view.TextureView
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.aspectRatio
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.itemsIndexed
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.DisposableEffect
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableDoubleStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.keepScreenOn
import androidx.compose.ui.platform.LocalWindowInfo
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.selected
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import androidx.compose.ui.viewinterop.AndroidView
import androidx.lifecycle.compose.LifecycleResumeEffect
import com.zaftech.mizan.R
import com.zaftech.mizan.api.FoldGuide
import com.zaftech.mizan.api.FoldStep
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.ui.BarPage
import com.zaftech.mizan.ui.ErrorNote
import com.zaftech.mizan.ui.HairRule
import com.zaftech.mizan.ui.Loaded
import com.zaftech.mizan.ui.LoadingRows
import com.zaftech.mizan.ui.LoadingViewModel
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.ScreenPadding
import com.zaftech.mizan.ui.pageWidth
import com.zaftech.mizan.ui.theme.ledger
import kotlinx.coroutines.async
import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.delay
import kotlin.math.roundToInt

class FoldLesson(val guide: FoldGuide, val video: ByteArray)

class FoldViewModel(private val api: MizanApi, private val slug: String) : LoadingViewModel<FoldLesson>() {
    // It never changes, and loading it again would start the video over.
    override suspend fun load(): FoldLesson = state.value.value ?: coroutineScope {
        val video = async { api.foldVideo(slug) }
        FoldLesson(api.foldGuide(slug), video.await())
    }
}

/**
 * The video stays in place above its steps, for someone with paper in their hands: a step plays from where it starts,
 * and the one on screen is marked.
 */
@Composable
fun FoldScreen(state: Loaded<FoldLesson>, onBack: () -> Unit, onRetry: () -> Unit) {
    BarPage(stringResource(R.string.fold_it), onBack, Modifier.keepScreenOn()) { insets ->
        Column(Modifier.fillMaxSize().padding(insets).pageWidth().padding(horizontal = ScreenPadding)) {
            val lesson = state.value
            if (lesson != null) {
                Lesson(lesson)
            } else {
                state.error?.let { ErrorNote(it, onRetry = onRetry) }
                if (state.loading) LoadingRows()
            }
        }
    }
}

@Composable
private fun Lesson(lesson: FoldLesson) {
    val player = remember(lesson) { FoldPlayer(lesson.video) }
    DisposableEffect(player) { onDispose(player::release) }
    LifecycleResumeEffect(player) { onPauseOrDispose { player.pause() } }
    LaunchedEffect(player, player.playing) {
        while (player.playing) {
            player.look()
            delay(LOOK_EVERY)
        }
    }

    val guide = lesson.guide
    val height = with(LocalWindowInfo.current.containerDpSize) { this.height * VIDEO_SHARE }
    Box(Modifier.fillMaxWidth().padding(vertical = 12.dp), Alignment.Center) { Video(player, guide.model, Modifier.height(height).aspectRatio(4f / 5f)) }
    MutedText(
        stringResource(if (guide.traditional) R.string.fold_traditional else R.string.fold_for_mizan, guide.paper),
        Modifier.padding(bottom = 12.dp),
    )
    val now = stepAt(guide.steps, player.seconds)
    LazyColumn(Modifier.fillMaxSize()) {
        itemsIndexed(guide.steps) { index, step -> Step(index + 1, step, index == now) { player.playFrom(step.startsAt) } }
    }
}

@Composable
private fun Video(player: FoldPlayer, model: String, modifier: Modifier) {
    val said = stringResource(if (player.playing) R.string.pause_video else R.string.play_video, model)
    Box(modifier.clickable(onClick = player::toggle).semantics { contentDescription = said }, Alignment.Center) {
        AndroidView({ TextureView(it).apply { surfaceTextureListener = player } }, Modifier.fillMaxSize())
        if (!player.playing) {
            Icon(
                painterResource(R.drawable.ic_play),
                null,
                Modifier.background(MaterialTheme.colorScheme.background, CircleShape).padding(16.dp).size(28.dp),
            )
        }
    }
}

@Composable
private fun Step(number: Int, step: FoldStep, now: Boolean, onClick: () -> Unit) {
    Column(Modifier.fillMaxWidth().clickable(onClick = onClick).semantics { selected = now }) {
        HairRule()
        Row(
            Modifier.fillMaxWidth().background(if (now) MaterialTheme.ledger.hair else MaterialTheme.colorScheme.background)
                .heightIn(min = 48.dp).padding(horizontal = 8.dp, vertical = 10.dp),
            horizontalArrangement = Arrangement.spacedBy(12.dp),
        ) {
            Text(
                "$number",
                Modifier.widthIn(min = 20.dp),
                color = if (now) MaterialTheme.ledger.teal else MaterialTheme.colorScheme.onSurfaceVariant,
                style = MaterialTheme.typography.labelLarge,
            )
            Text(step.text, Modifier.weight(1f), style = MaterialTheme.typography.bodyMedium)
        }
    }
}

/** The step that a moment of the video belongs to, or -1 before the first one. */
internal fun stepAt(steps: List<FoldStep>, seconds: Double): Int =
    // A jump can land a hair before the step's start.
    steps.indexOfLast { it.startsAt <= seconds + 0.05 }

/** Plays the video without a sound, from memory: it is about a megabyte, and only its owner may load it. */
private class FoldPlayer(video: ByteArray) : TextureView.SurfaceTextureListener {
    var playing by mutableStateOf(false)
        private set
    var seconds by mutableDoubleStateOf(0.0)
        private set

    private var ready = false
    private var surface: Surface? = null
    private val media = MediaPlayer().apply {
        setDataSource(Bytes(video))
        setVolume(0f, 0f)
        setOnPreparedListener {
            ready = true
            // Shows the first picture instead of nothing.
            it.seekTo(0, MediaPlayer.SEEK_CLOSEST)
        }
        setOnCompletionListener { playing = false }
        prepareAsync()
    }

    fun toggle() = if (playing) pause() else play()

    fun pause() {
        if (playing) media.pause()
        playing = false
    }

    fun playFrom(start: Double) {
        if (!ready) return
        media.seekTo((start * 1000).roundToInt().toLong(), MediaPlayer.SEEK_CLOSEST)
        seconds = start
        play()
    }

    fun look() {
        seconds = media.currentPosition / 1000.0
    }

    fun release() {
        ready = false
        playing = false
        media.release()
        surface?.release()
    }

    private fun play() {
        if (!ready) return
        media.start()
        playing = true
    }

    override fun onSurfaceTextureAvailable(texture: SurfaceTexture, width: Int, height: Int) {
        surface = Surface(texture).also(media::setSurface)
    }

    override fun onSurfaceTextureSizeChanged(texture: SurfaceTexture, width: Int, height: Int) = Unit

    override fun onSurfaceTextureDestroyed(texture: SurfaceTexture): Boolean = true

    override fun onSurfaceTextureUpdated(texture: SurfaceTexture) = Unit
}

private class Bytes(private val all: ByteArray) : MediaDataSource() {
    override fun getSize(): Long = all.size.toLong()

    override fun readAt(position: Long, buffer: ByteArray, offset: Int, size: Int): Int {
        if (position >= all.size) return -1
        val count = minOf(size, all.size - position.toInt())
        all.copyInto(buffer, offset, position.toInt(), position.toInt() + count)
        return count
    }

    override fun close() = Unit
}

private const val VIDEO_SHARE = 0.4f
private const val LOOK_EVERY = 200L
