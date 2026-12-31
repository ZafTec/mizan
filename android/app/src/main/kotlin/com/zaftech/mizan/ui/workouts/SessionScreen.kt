package com.zaftech.mizan.ui.workouts

import androidx.activity.compose.BackHandler
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.pager.HorizontalPager
import androidx.compose.foundation.pager.rememberPagerState
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.State
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.produceState
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.hapticfeedback.HapticFeedbackType
import androidx.compose.ui.keepScreenOn
import androidx.compose.ui.platform.LocalHapticFeedback
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.compose.LocalLifecycleOwner
import androidx.lifecycle.repeatOnLifecycle
import com.zaftech.mizan.R
import com.zaftech.mizan.ui.Bar
import com.zaftech.mizan.ui.BarPage
import com.zaftech.mizan.ui.ErrorNote
import com.zaftech.mizan.ui.IconAction
import com.zaftech.mizan.ui.PrimaryButton
import com.zaftech.mizan.ui.QuietButton
import com.zaftech.mizan.ui.ScreenPadding
import com.zaftech.mizan.ui.theme.ledger
import com.zaftech.mizan.workouts.DraftExercise
import com.zaftech.mizan.workouts.DraftSet
import com.zaftech.mizan.workouts.RestTimer
import com.zaftech.mizan.workouts.WorkoutDraft
import com.zaftech.mizan.workouts.lastTime
import com.zaftech.mizan.workouts.nextExercise
import com.zaftech.mizan.workouts.partnerAfter
import com.zaftech.mizan.workouts.recordToBeat
import com.zaftech.mizan.workouts.rest
import com.zaftech.mizan.workouts.toggleSet
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch
import java.time.Duration
import java.time.Instant

private const val REST_STEP = 15

class SessionActions(
    val onBack: () -> Unit,
    val onChange: ((WorkoutDraft) -> WorkoutDraft) -> Unit,
    val onAddExercise: () -> Unit,
    val onSwapExercise: (DraftExercise) -> Unit,
    val onExercise: (DraftExercise) -> Unit,
    val onFinish: (Undone) -> Unit,
    val onDiscard: () -> Unit,
    /** Set while the phone would keep the end of a rest to itself. */
    val onAlert: (() -> Unit)? = null,
)

/**
 * The workout in progress, or an earlier one that is being changed: one exercise at a time, and all of
 * them in a list one tap away.
 */
@Composable
fun SessionScreen(draft: WorkoutDraft, note: String?, performance: Performance, end: SessionEnd, actions: SessionActions) {
    var finishing by remember { mutableStateOf(false) }
    var discarding by remember { mutableStateOf(false) }
    var listing by rememberSaveable { mutableStateOf(draft.isEdit) }
    var chosen by rememberSaveable { mutableStateOf<String?>(null) }
    var known by rememberSaveable { mutableIntStateOf(draft.exercises.size) }
    val now by secondsOfTheClock()
    val lastTime = remember(draft, performance) { draft.lastTime(performance) }
    val scope = rememberCoroutineScope()
    val pager = rememberPagerState(draft.exercises.indexOf(draft.nextExercise).coerceAtLeast(0)) { draft.exercises.size }

    // An exercise that was just added is the one to do.
    LaunchedEffect(draft.exercises.size) {
        if (draft.exercises.size > known) {
            // The pages must be on screen first, or the scroll waits for them.
            listing = false
            pager.scrollToPage(draft.exercises.lastIndex)
        }
        known = draft.exercises.size
    }
    val list = listing || draft.exercises.isEmpty()
    val exercise = draft.exercises.getOrNull(pager.currentPage)?.takeIf { !list }
    val focus = exercise?.focus(chosen)
    val goTo = { uid: String ->
        chosen = null
        listing = false
        scope.launch { pager.animateScrollToPage(draft.exercises.indexOfFirst { it.uid == uid }) }
        Unit
    }
    val finish = { if (draft.isEdit || draft.doneCount == draft.setCount) actions.onFinish(Undone.KeepAsMissed) else finishing = true }
    BackHandler(listing && !draft.isEdit && draft.exercises.isNotEmpty()) { listing = false }
    BackHandler(!list && draft.isEdit) { listing = true }

    val elapsed = Duration.between(Instant.parse(draft.startedAt), now).seconds.coerceAtLeast(0)
    BarPage(
        if (list || draft.isEdit) workoutName(draft.name) else clockText(elapsed.toInt()),
        {
            when {
                listing && !draft.isEdit && draft.exercises.isNotEmpty() -> listing = false
                !list && draft.isEdit -> listing = true
                else -> actions.onBack()
            }
        },
        Modifier.keepScreenOn(),
        trailing = {
            when {
                !list -> IconAction(R.drawable.ic_list, stringResource(R.string.all_exercises), { listing = true })
                !draft.isEdit -> Text(clockText(elapsed.toInt()), Modifier.padding(end = 12.dp), style = MaterialTheme.typography.labelLarge)
            }
        },
        bottom = {
            draft.restTimer?.let { timer -> Rest(timer, now, actions.onAlert, actions.onChange) }
            val next = draft.nextExercise
            when {
                exercise == null || draft.isEdit -> PrimaryButton(
                    stringResource(if (draft.isEdit) R.string.save_changes else R.string.finish_workout),
                    finish,
                    Modifier.fillMaxWidth(),
                    enabled = draft.setCount > 0 && !end.busy,
                )
                focus != null && !focus.isDone -> PrimaryButton(stringResource(R.string.complete_set), {
                    chosen = null
                    actions.onChange { it.toggleSet(exercise.uid, focus.uid) }
                    draft.partnerAfter(exercise.uid)?.let { goTo(it.uid) }
                }, Modifier.fillMaxWidth())
                focus != null -> PrimaryButton(stringResource(R.string.done), { chosen = null }, Modifier.fillMaxWidth())
                next != null -> PrimaryButton(stringResource(R.string.next_exercise, next.name), { goTo(next.uid) }, Modifier.fillMaxWidth())
                else -> PrimaryButton(
                    stringResource(R.string.finish_workout), finish, Modifier.fillMaxWidth(), enabled = draft.setCount > 0 && !end.busy,
                )
            }
        },
    ) { insets ->
        Column(Modifier.fillMaxSize().padding(insets), horizontalAlignment = Alignment.CenterHorizontally) {
            end.error?.let { ErrorNote(it, Modifier.padding(horizontal = ScreenPadding)) }
            if (list) {
                SessionOverview(draft, note, actions, onOpen = { goTo(it.uid) }, onDiscard = { discarding = true })
            } else {
                Steps(draft, pager.currentPage)
                HorizontalPager(pager, key = { draft.exercises.getOrNull(it)?.uid ?: it }) { page ->
                    val shown = draft.exercises.getOrNull(page) ?: return@HorizontalPager
                    ExercisePage(
                        shown,
                        Before(lastTime[shown.uid], shown.recordToBeat(performance[shown.exerciseId]?.records.orEmpty())),
                        isLast = page == draft.exercises.lastIndex,
                        focus = shown.focus(chosen),
                        onFocus = { chosen = it },
                        actions,
                    )
                }
            }
        }
    }

    if (finishing) {
        UndoneDialog(
            left = draft.setCount - draft.doneCount,
            canLeaveOut = draft.doneCount > 0,
            onChoose = {
                finishing = false
                actions.onFinish(it)
            },
            onDismiss = { finishing = false },
        )
    }
    if (discarding) {
        DiscardDialog(
            onConfirm = {
                discarding = false
                actions.onDiscard()
            },
            onDismiss = { discarding = false },
        )
    }
}

/** The set in front of the person: the one they chose, or else the next one to do. */
private fun DraftExercise.focus(chosen: String?): DraftSet? =
    sets.firstOrNull { it.uid == chosen } ?: sets.firstOrNull { !it.isDone }

/** One step for each exercise, filled as far as its sets are done. */
@Composable
private fun Steps(draft: WorkoutDraft, current: Int) {
    val description = stringResource(R.string.exercise_of, current + 1, draft.exercises.size, progressText(draft))
    Row(
        Modifier.widthIn(max = 640.dp).fillMaxWidth().padding(horizontal = ScreenPadding, vertical = 4.dp)
            .clearAndSetSemantics { contentDescription = description },
        Arrangement.spacedBy(4.dp),
        Alignment.CenterVertically,
    ) {
        draft.exercises.forEachIndexed { index, exercise ->
            val done = exercise.sets.count { it.isDone }
            // The one on screen stands taller, so that colour is not the only sign.
            Bar(done.toDouble(), exercise.sets.size.toDouble(), MaterialTheme.ledger.teal, Modifier.weight(1f), if (index == current) 8.dp else 4.dp)
        }
    }
}

/**
 * The time, again every second. It stands still behind a locked screen: a rest that ended there would
 * otherwise be cleared at once, and its notification with it.
 */
@Composable
private fun secondsOfTheClock(): State<Instant> {
    val lifecycle = LocalLifecycleOwner.current.lifecycle
    return produceState(Instant.now(), lifecycle) {
        lifecycle.repeatOnLifecycle(Lifecycle.State.STARTED) {
            while (true) {
                value = Instant.now()
                delay(1000)
            }
        }
    }
}

@Composable
private fun Rest(timer: RestTimer, now: Instant, onAlert: (() -> Unit)?, onChange: ((WorkoutDraft) -> WorkoutDraft) -> Unit) {
    val haptics = LocalHapticFeedback.current
    val left = Duration.between(now, timer.endsAt).toMillis()
    LaunchedEffect(timer, left <= 0) {
        if (left > 0) return@LaunchedEffect
        // A rest that ended while the phone was away needs no signal any more.
        if (left > -3000) haptics.performHapticFeedback(HapticFeedbackType.Confirm)
        onChange { if (it.restTimer == timer) it.copy(restTimer = null) else it }
    }
    val move = { seconds: Int ->
        onChange { it.copy(restTimer = timer.copy(seconds = (timer.seconds + seconds).coerceAtLeast(0))) }
    }
    val seconds = ((left + 999) / 1000).coerceAtLeast(0).toInt()
    val text = stringResource(R.string.rest_left, clockText(seconds))
    Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
        Text(
            clockText(seconds),
            Modifier.weight(1f).clearAndSetSemantics { contentDescription = text },
            style = MaterialTheme.typography.headlineLarge,
        )
        if (onAlert != null) IconAction(R.drawable.ic_bell, stringResource(R.string.rest_alert_on), onAlert)
        val shorter = stringResource(R.string.rest_shorter)
        val longer = stringResource(R.string.rest_longer)
        QuietButton("−$REST_STEP", { move(-REST_STEP) }, Modifier.semantics { contentDescription = shorter })
        QuietButton("+$REST_STEP", { move(REST_STEP) }, Modifier.semantics { contentDescription = longer })
        IconAction(R.drawable.ic_skip_forward, stringResource(R.string.skip), { onChange { it.copy(restTimer = null) } })
    }
    Bar(left / 1000.0, timer.seconds.toDouble(), MaterialTheme.ledger.teal, Modifier.padding(top = 4.dp, bottom = 12.dp))
}

@Composable
private fun UndoneDialog(left: Int, canLeaveOut: Boolean, onChoose: (Undone) -> Unit, onDismiss: () -> Unit) {
    AlertDialog(
        onDismissRequest = onDismiss,
        shape = MaterialTheme.shapes.small,
        title = { Text(stringResource(R.string.undone_title, setsText(left))) },
        text = {
            Column {
                QuietButton(stringResource(R.string.undone_mark), { onChoose(Undone.MarkDone) })
                if (canLeaveOut) QuietButton(stringResource(R.string.undone_leave_out), { onChoose(Undone.LeaveOut) })
                QuietButton(stringResource(R.string.undone_keep), { onChoose(Undone.KeepAsMissed) })
            }
        },
        confirmButton = { QuietButton(stringResource(R.string.keep_training), onDismiss) },
    )
}
