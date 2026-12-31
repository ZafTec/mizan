package com.zaftech.mizan.ui.recipes

import android.media.AudioAttributes
import android.media.RingtoneManager
import androidx.activity.compose.BackHandler
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.pager.HorizontalPager
import androidx.compose.foundation.pager.rememberPagerState
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.runtime.snapshotFlow
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.hapticfeedback.HapticFeedbackType
import androidx.compose.ui.keepScreenOn
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.platform.LocalHapticFeedback
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.style.TextOverflow
import androidx.compose.ui.unit.dp
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.compose.LocalLifecycleOwner
import androidx.lifecycle.repeatOnLifecycle
import com.zaftech.mizan.R
import com.zaftech.mizan.api.RecipeStep
import com.zaftech.mizan.api.StepTimer
import com.zaftech.mizan.cooking.CookTimer
import com.zaftech.mizan.cooking.Cooking
import com.zaftech.mizan.ui.Bar
import com.zaftech.mizan.ui.BarPage
import com.zaftech.mizan.ui.HairRule
import com.zaftech.mizan.ui.IconAction
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.PrimaryButton
import com.zaftech.mizan.ui.QuietButton
import com.zaftech.mizan.ui.ScreenPadding
import com.zaftech.mizan.ui.SecondaryButton
import com.zaftech.mizan.ui.pageWidth
import com.zaftech.mizan.ui.theme.ledger
import com.zaftech.mizan.ui.workouts.clockText
import com.zaftech.mizan.ui.workouts.secondsOfTheClock
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch

/**
 * One step at a time, large enough to read from the stove, on a screen that stays on. [onAlert] asks for
 * what a timer needs to ring on a locked phone; null once it can.
 */
@Composable
fun CookingScreen(cooking: Cooking, onAlert: (() -> Unit)?, onBack: () -> Unit, onChange: ((Cooking) -> Cooking) -> Unit) {
    val steps = cooking.recipe.steps
    val clock by secondsOfTheClock()
    val now = clock.toEpochMilli()
    val scope = rememberCoroutineScope()
    var listing by rememberSaveable { mutableStateOf(false) }
    val pager = rememberPagerState(cooking.step) { steps.size + 1 }
    LaunchedEffect(pager) { snapshotFlow { pager.currentPage }.collect { page -> onChange { it.goTo(page) } } }
    val goTo = { page: Int ->
        listing = false
        scope.launch { pager.animateScrollToPage(page) }
        Unit
    }
    Ringing(cooking.timers.any { it.secondsLeft(now) == 0 })
    BackHandler(listing) { listing = false }

    val page = pager.currentPage
    BarPage(
        if (listing) stringResource(R.string.ingredients) else cooking.recipe.title,
        { if (listing) listing = false else onBack() },
        Modifier.keepScreenOn(),
        trailing = {
            if (onAlert != null && cooking.timers.isNotEmpty()) {
                IconAction(R.drawable.ic_bell, stringResource(R.string.rest_alert_on), onAlert)
            }
            if (!listing) IconAction(R.drawable.ic_list, stringResource(R.string.ingredients), { listing = true })
        },
        bottom = {
            cooking.timers.forEach { timer -> Running(timer, now, onOpen = { goTo(timer.step - 1) }, onChange) }
            Row(Modifier.padding(top = if (cooking.timers.isEmpty()) 0.dp else 16.dp), horizontalArrangement = Arrangement.spacedBy(12.dp)) {
                when {
                    listing -> PrimaryButton(stringResource(R.string.back_to_step), { listing = false }, Modifier.weight(1f))
                    else -> {
                        SecondaryButton(
                            stringResource(R.string.previous_step), { goTo(pager.targetPage - 1) }, Modifier.weight(1f), enabled = page > 0,
                        )
                        when (page) {
                            steps.size -> PrimaryButton(stringResource(R.string.back_to_recipe), onBack, Modifier.weight(1f))
                            steps.lastIndex -> PrimaryButton(stringResource(R.string.finish), { goTo(steps.size) }, Modifier.weight(1f))
                            else -> PrimaryButton(
                                stringResource(R.string.next_step),
                                { goTo((pager.targetPage + 1).coerceAtMost(steps.size)) },
                                Modifier.weight(1f),
                            )
                        }
                    }
                }
            }
        },
    ) { insets ->
        Column(Modifier.fillMaxSize().padding(insets)) {
            if (listing) {
                Ingredients(cooking.recipe.ingredients, Modifier.weight(1f).pageWidth().verticalScroll(rememberScrollState()).padding(horizontal = ScreenPadding))
            } else {
                Bar(
                    page.coerceAtMost(steps.size).toDouble() + if (page < steps.size) 1 else 0,
                    steps.size.toDouble(),
                    MaterialTheme.ledger.teal,
                    Modifier.pageWidth().padding(horizontal = ScreenPadding).padding(top = 8.dp),
                )
                HorizontalPager(pager, Modifier.weight(1f)) { index ->
                    Column(
                        Modifier.fillMaxSize().pageWidth().verticalScroll(rememberScrollState())
                            .padding(horizontal = ScreenPadding, vertical = 16.dp),
                        verticalArrangement = Arrangement.spacedBy(16.dp),
                    ) {
                        val step = steps.getOrNull(index)
                        if (step == null) {
                            Text(
                                stringResource(R.string.last_step_done),
                                Modifier.semantics { heading() },
                                style = MaterialTheme.typography.headlineLarge,
                            )
                            if (cooking.recipe.notes.isNotEmpty()) Notes(cooking.recipe.notes)
                        } else {
                            Step(step, index, steps.size, steps.getOrNull(index + 1), { cooking.running(index, it) }, now) { timer ->
                                onChange { it.start(index, timer, System.currentTimeMillis()) }
                            }
                        }
                    }
                }
            }
        }
    }
}

@Composable
private fun Step(
    step: RecipeStep,
    index: Int,
    count: Int,
    next: RecipeStep?,
    running: (StepTimer) -> CookTimer?,
    now: Long,
    onStart: (StepTimer) -> Unit,
) {
    val place = stringResource(R.string.step_of, index + 1, count)
    MutedText(listOfNotNull(place, step.section).joinToString(" · "), Modifier.semantics { heading() })
    Text(
        step.text,
        style = if (step.text.length > LONG_STEP) MaterialTheme.typography.titleLarge else MaterialTheme.typography.headlineLarge,
    )
    if (step.estimated) MutedText(stringResource(R.string.step_estimated))
    if (step.ingredients.isNotEmpty()) {
        Column {
            step.ingredients.forEach {
                HairRule()
                Row(
                    Modifier.padding(vertical = 10.dp).semantics(mergeDescendants = true) {},
                    horizontalArrangement = Arrangement.spacedBy(12.dp),
                ) {
                    Text(it.name, Modifier.weight(1f))
                    Text(it.amount, style = MaterialTheme.typography.labelLarge)
                }
            }
        }
    }
    step.timers.forEach { timer ->
        val started = running(timer)
        if (started == null) {
            SecondaryButton(stringResource(R.string.start_timer, lengthText(timer.seconds)), { onStart(timer) })
        } else {
            MutedText(stringResource(if (started.secondsLeft(now) == 0) R.string.timer_ended else R.string.timer_running, lengthText(timer.seconds)))
        }
    }
    if (next != null) {
        Column {
            HairRule(Modifier.padding(bottom = 12.dp))
            Text(
                stringResource(R.string.next_exercise, next.text),
                color = MaterialTheme.colorScheme.onSurfaceVariant,
                maxLines = 2,
                overflow = TextOverflow.Ellipsis,
                style = MaterialTheme.typography.bodyMedium,
            )
        }
    }
}

/** A timer keeps its place at the bottom, whichever step the person reads. */
@Composable
private fun Running(timer: CookTimer, now: Long, onOpen: () -> Unit, onChange: ((Cooking) -> Cooking) -> Unit) {
    val left = timer.secondsLeft(now)
    Column {
        Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            Row(
                Modifier.weight(1f).heightIn(min = 48.dp).clickable(onClick = onOpen),
                horizontalArrangement = Arrangement.spacedBy(8.dp),
                verticalAlignment = Alignment.CenterVertically,
            ) {
                Icon(painterResource(R.drawable.ic_timer), null, Modifier.size(20.dp))
                if (left == 0) {
                    Text(
                        stringResource(R.string.time_is_up),
                        Modifier.semantics { liveRegion = LiveRegionMode.Assertive },
                        style = MaterialTheme.typography.titleLarge,
                    )
                } else {
                    Text(clockText(left), style = MaterialTheme.typography.titleLarge)
                }
                MutedText(stringResource(R.string.step_number, timer.step))
            }
            QuietButton(stringResource(R.string.one_minute_more), { onChange { it.addMinute(timer.id, System.currentTimeMillis()) } })
            IconAction(R.drawable.ic_x, stringResource(R.string.stop_timer, timer.label), { onChange { it.stop(timer.id) } })
        }
        Bar((timer.seconds - left).toDouble(), timer.seconds.toDouble(), MaterialTheme.ledger.teal)
    }
}

/** Rings every few seconds until the person stops the timer: a pan on the stove does not wait. */
@Composable
private fun Ringing(rings: Boolean) {
    val context = LocalContext.current
    val haptics = LocalHapticFeedback.current
    val lifecycle = LocalLifecycleOwner.current.lifecycle
    LaunchedEffect(rings, lifecycle) {
        if (!rings) return@LaunchedEffect
        val tone = RingtoneManager.getRingtone(context, RingtoneManager.getDefaultUri(RingtoneManager.TYPE_NOTIFICATION))
        tone?.audioAttributes = AudioAttributes.Builder().setUsage(AudioAttributes.USAGE_ALARM).build()
        lifecycle.repeatOnLifecycle(Lifecycle.State.RESUMED) {
            try {
                while (true) {
                    tone?.play()
                    haptics.performHapticFeedback(HapticFeedbackType.LongPress)
                    delay(RING_EVERY_MILLIS)
                }
            } finally {
                tone?.stop()
            }
        }
    }
}

/** Longer steps are set smaller, so that they still fit on the screen. */
private const val LONG_STEP = 140
private const val RING_EVERY_MILLIS = 3000L
