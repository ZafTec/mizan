package com.zaftech.mizan.ui.chat

import androidx.compose.animation.AnimatedContent
import androidx.compose.animation.SizeTransform
import androidx.compose.animation.core.CubicBezierEasing
import androidx.compose.animation.core.LinearEasing
import androidx.compose.animation.core.animateFloat
import androidx.compose.animation.core.infiniteRepeatable
import androidx.compose.animation.core.rememberInfiniteTransition
import androidx.compose.animation.core.tween
import androidx.compose.foundation.Canvas
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.size
import androidx.compose.material3.MaterialTheme
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.StrokeCap
import androidx.compose.ui.graphics.StrokeJoin
import androidx.compose.ui.graphics.drawscope.Stroke
import androidx.compose.ui.graphics.drawscope.scale
import androidx.compose.ui.graphics.drawscope.translate
import androidx.compose.ui.graphics.vector.PathParser
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.text
import androidx.compose.ui.text.AnnotatedString
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.pageFade
import com.zaftech.mizan.ui.theme.ledger
import kotlinx.coroutines.delay

/** The assistant is working on an answer. A screen reader hears that once, not each change of words. */
@Composable
fun Thinking(modifier: Modifier = Modifier) {
    val said = stringResource(R.string.assistant_writing)
    var step by remember { mutableIntStateOf(0) }
    LaunchedEffect(Unit) {
        while (true) {
            delay(WORDS_MS)
            step = (step + 1) % words.size
        }
    }
    Row(
        modifier.clearAndSetSemantics {
            text = AnnotatedString(said)
            liveRegion = LiveRegionMode.Polite
        },
        horizontalArrangement = Arrangement.spacedBy(8.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Bowls()
        AnimatedContent(step, transitionSpec = { pageFade() using SizeTransform(clip = false) }, label = "thinking") { MutedText(stringResource(words[it])) }
    }
}

private val words = listOf(R.string.thinking, R.string.weighing_it_up, R.string.checking_the_numbers, R.string.putting_it_together)
private const val WORDS_MS = 2_600L

/** Mizan's mark without its frame: the two upper bowls lift off and land again. Whole when the phone's animations are off. */
@Composable
private fun Bowls() {
    val color = MaterialTheme.ledger.teal
    val round by rememberInfiniteTransition(label = "bowls").animateFloat(
        0f, 1f, infiniteRepeatable(tween(2_600, easing = LinearEasing)), label = "round",
    )
    Canvas(Modifier.size(24.dp)) {
        scale(size.width / BOX, pivot = Offset.Zero) {
            bowls.forEach { bowl ->
                val away = bowl.away(round)
                translate(-LEFT, -TOP - LIFT * away) {
                    drawPath(bowl.path, color, 1 - away, Stroke(3.4f, cap = StrokeCap.Round, join = StrokeJoin.Round))
                }
            }
        }
    }
}

/** One bowl, and the parts of a round at which it starts to lift off and to land. */
private class Bowl(outline: String, private val lifts: Float, private val lands: Float) {
    val path = PathParser().parsePathString(outline).toPath()

    fun away(round: Float): Float = ease.transform(((round - lifts) / MOVE).coerceIn(0f, 1f)) -
        ease.transform(((round - lands) / MOVE).coerceIn(0f, 1f))
}

private const val MOVE = 0.13f
private const val LIFT = 7f
private const val BOX = 52f
private const val LEFT = 28f
private const val TOP = 30f
private val ease = CubicBezierEasing(0.23f, 1f, 0.32f, 1f)

// The same lines as ic_launcher_foreground.
private val bowls = listOf(
    Bowl("M35,64H73M39,64C39,73 45,79 54,79C63,79 69,73 69,64", 2f, 2f),
    Bowl("M39,49H69M42.5,49C42.5,57 47,62 54,62C61,62 65.5,57 65.5,49", 0.26f, 0.5f),
    Bowl("M42,36H66M45,36C45,43 49,47 54,47C59,47 63,43 63,36", 0.16f, 0.66f),
)
