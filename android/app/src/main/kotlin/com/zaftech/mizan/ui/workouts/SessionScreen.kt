package com.zaftech.mizan.ui.workouts

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.offset
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.layout.wrapContentWidth
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Checkbox
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.State
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.produceState
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.hapticfeedback.HapticFeedbackType
import androidx.compose.ui.keepScreenOn
import androidx.compose.ui.platform.LocalHapticFeedback
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.input.KeyboardCapitalization
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.ui.ArrowButton
import com.zaftech.mizan.ui.ErrorNote
import com.zaftech.mizan.ui.ListPage
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.NamedNumber
import com.zaftech.mizan.ui.NumberCell
import com.zaftech.mizan.ui.PrimaryButton
import com.zaftech.mizan.ui.QuietButton
import com.zaftech.mizan.ui.Rule
import com.zaftech.mizan.ui.SecondaryButton
import com.zaftech.mizan.ui.SectionHeader
import com.zaftech.mizan.workouts.DraftExercise
import com.zaftech.mizan.workouts.DraftSet
import com.zaftech.mizan.workouts.RestTimer
import com.zaftech.mizan.workouts.Tracking
import com.zaftech.mizan.workouts.WorkoutDraft
import com.zaftech.mizan.workouts.addSet
import com.zaftech.mizan.workouts.changeExercise
import com.zaftech.mizan.workouts.changeSet
import com.zaftech.mizan.workouts.changeWeight
import com.zaftech.mizan.workouts.removeExercise
import com.zaftech.mizan.workouts.removeLastSet
import com.zaftech.mizan.workouts.spreadWeight
import com.zaftech.mizan.workouts.toggleSet
import kotlinx.coroutines.delay
import java.time.Duration
import java.time.Instant
import java.time.LocalDate
import kotlin.math.roundToInt

private const val DAY_SECONDS = 86_400.0
private const val WEIGHT_STEP = 2.5
private const val REST_STEP = 15

class SessionActions(
    val onBack: () -> Unit,
    val onChange: ((WorkoutDraft) -> WorkoutDraft) -> Unit,
    val onAddExercise: () -> Unit,
    val onFinish: (Undone) -> Unit,
    val onDiscard: () -> Unit,
)

/** The workout in progress, or an earlier one that is being changed. */
@Composable
fun SessionScreen(draft: WorkoutDraft, note: String?, end: SessionEnd, actions: SessionActions) {
    var finishing by remember { mutableStateOf(false) }
    var discarding by remember { mutableStateOf(false) }
    val now by secondsOfTheClock()

    ListPage(
        workoutName(draft.name),
        actions.onBack,
        Modifier.keepScreenOn(),
        trailing = {
            if (!draft.isEdit) {
                val seconds = Duration.between(Instant.parse(draft.startedAt), now).seconds.coerceAtLeast(0)
                Text(clockText(seconds.toInt()), style = MaterialTheme.typography.labelLarge)
            }
        },
        bottom = {
            draft.restTimer?.let { timer -> Rest(timer, now, actions.onChange) }
            PrimaryButton(
                stringResource(if (draft.isEdit) R.string.save_changes else R.string.finish_workout),
                { if (draft.isEdit || draft.doneCount == draft.setCount) actions.onFinish(Undone.KeepAsMissed) else finishing = true },
                Modifier.fillMaxWidth(),
                enabled = draft.setCount > 0 && !end.busy,
            )
        },
    ) {
        end.error?.let { error -> item("error") { ErrorNote(error) } }
        item("progress") {
            MutedText(if (draft.exercises.isEmpty()) stringResource(R.string.no_exercises_yet) else progressText(draft))
            if (note != null && draft.doneCount == 0) MutedText(note)
        }
        items(draft.exercises, key = { it.uid }) { exercise ->
            ExerciseBlock(exercise, isLast = exercise == draft.exercises.last(), actions.onChange)
        }
        item("add") {
            Rule(Modifier.padding(top = 20.dp))
            SecondaryButton(stringResource(R.string.add_exercise), actions.onAddExercise, Modifier.padding(top = 20.dp))
        }
        item("details") { Details(draft, actions.onChange) { discarding = true } }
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

/** The time, again every second. */
@Composable
private fun secondsOfTheClock(): State<Instant> = produceState(Instant.now()) {
    while (true) {
        delay(1000)
        value = Instant.now()
    }
}

@Composable
private fun Rest(timer: RestTimer, now: Instant, onChange: ((WorkoutDraft) -> WorkoutDraft) -> Unit) {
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
    Row(Modifier.fillMaxWidth().padding(bottom = 8.dp), verticalAlignment = Alignment.CenterVertically) {
        val seconds = ((left + 999) / 1000).coerceAtLeast(0).toInt()
        Text(stringResource(R.string.rest_left, clockText(seconds)), Modifier.weight(1f), style = MaterialTheme.typography.titleLarge)
        val shorter = stringResource(R.string.rest_shorter)
        val longer = stringResource(R.string.rest_longer)
        QuietButton("−$REST_STEP", { move(-REST_STEP) }, Modifier.semantics { contentDescription = shorter })
        QuietButton("+$REST_STEP", { move(REST_STEP) }, Modifier.semantics { contentDescription = longer })
        QuietButton(stringResource(R.string.skip), { onChange { it.copy(restTimer = null) } })
    }
}

@OptIn(ExperimentalLayoutApi::class)
@Composable
private fun ExerciseBlock(exercise: DraftExercise, isLast: Boolean, onChange: ((WorkoutDraft) -> WorkoutDraft) -> Unit) {
    var open by rememberSaveable { mutableStateOf(false) }
    val change = { edit: (DraftExercise) -> DraftExercise -> onChange { it.changeExercise(exercise.uid, edit) } }

    Column {
        Rule(Modifier.padding(top = 20.dp))
        SectionHeader(exercise.name) {
            val more = stringResource(R.string.more_for, exercise.name)
            QuietButton(
                stringResource(if (open) R.string.less else R.string.more),
                { open = !open },
                Modifier.semantics { contentDescription = more },
            )
        }
        if (exercise.supersetWithNext && !isLast) MutedText(stringResource(R.string.superset_with_next))
        if (!open && !exercise.notes.isNullOrBlank()) MutedText(exercise.notes)
        SetHeadings(exercise.tracking)
        exercise.sets.forEachIndexed { index, set ->
            SetRow(
                exercise,
                index + 1,
                set,
                onSet = { edit -> onChange { it.changeSet(exercise.uid, set.uid, edit) } },
                onToggle = { onChange { it.toggleSet(exercise.uid, set.uid) } },
            )
        }
        FlowRow(Modifier.padding(top = 4.dp), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            SecondaryButton(stringResource(R.string.add_set), { change(DraftExercise::addSet) }, enabled = exercise.sets.size < 50)
            if (exercise.tracking == Tracking.WeightReps && exercise.sets.any { !it.isDone }) {
                val lighter = stringResource(R.string.lighter, exercise.name)
                val heavier = stringResource(R.string.heavier, exercise.name)
                SecondaryButton(
                    stringResource(R.string.minus_step), { change { it.changeWeight(-WEIGHT_STEP) } }, Modifier.semantics { contentDescription = lighter },
                )
                SecondaryButton(
                    stringResource(R.string.plus_step), { change { it.changeWeight(WEIGHT_STEP) } }, Modifier.semantics { contentDescription = heavier },
                )
            }
        }
        if (open) ExerciseOptions(exercise, isLast, change) { onChange { it.removeExercise(exercise.uid) } }
    }
}

@OptIn(ExperimentalLayoutApi::class)
@Composable
private fun ExerciseOptions(
    exercise: DraftExercise,
    isLast: Boolean,
    change: ((DraftExercise) -> DraftExercise) -> Unit,
    onRemove: () -> Unit,
) {
    Column {
        Choice(stringResource(R.string.recorded_as), Tracking.entries, exercise.tracking, { trackingName(it) }) { tracking ->
            change { it.copy(tracking = tracking) }
        }
        OutlinedTextField(
            exercise.notes.orEmpty(),
            { text -> change { it.copy(notes = text.take(500)) } },
            Modifier.fillMaxWidth().padding(top = 8.dp),
            label = { Text(stringResource(R.string.notes)) },
            keyboardOptions = KeyboardOptions(KeyboardCapitalization.Sentences),
        )
        // Lines its text up with the rest; the buttons keep their padding.
        FlowRow(Modifier.offset(x = (-12).dp)) {
            if (exercise.tracking == Tracking.WeightReps) {
                QuietButton(stringResource(R.string.spread_weight), { change(DraftExercise::spreadWeight) })
            }
            if (!isLast) {
                QuietButton(
                    stringResource(if (exercise.supersetWithNext) R.string.end_superset else R.string.make_superset),
                    { change { it.copy(supersetWithNext = !it.supersetWithNext) } },
                )
            }
            if (exercise.sets.isNotEmpty()) QuietButton(stringResource(R.string.remove_last_set), { change(DraftExercise::removeLastSet) })
            QuietButton(stringResource(R.string.remove_exercise), onRemove)
        }
    }
}

@Composable
private fun SetHeadings(tracking: Tracking) {
    Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
        MutedText("", Modifier.width(24.dp))
        val names = when (tracking) {
            Tracking.WeightReps -> listOf(R.string.weight_kg, R.string.repetitions)
            Tracking.Reps -> listOf(R.string.repetitions)
            Tracking.Time -> listOf(R.string.time_seconds)
            Tracking.Distance -> listOf(R.string.distance_km, R.string.time_minutes)
        }
        names.forEach {
            Text(
                stringResource(it),
                Modifier.weight(1f),
                color = MaterialTheme.colorScheme.onSurfaceVariant,
                style = MaterialTheme.typography.bodyMedium,
                textAlign = TextAlign.Center,
            )
        }
        Text(
            stringResource(R.string.done),
            // One line at every text size: it may reach a little past the check boxes below it.
            Modifier.width(48.dp).wrapContentWidth(unbounded = true),
            color = MaterialTheme.colorScheme.onSurfaceVariant,
            style = MaterialTheme.typography.bodyMedium,
            softWrap = false,
        )
    }
}

@Composable
private fun SetRow(
    exercise: DraftExercise,
    number: Int,
    set: DraftSet,
    onSet: ((DraftSet) -> DraftSet) -> Unit,
    onToggle: () -> Unit,
) {
    Row(
        Modifier.fillMaxWidth().padding(vertical = 4.dp),
        horizontalArrangement = Arrangement.spacedBy(8.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Text(number.toString(), Modifier.width(24.dp), style = MaterialTheme.typography.labelLarge)
        val cell = Modifier.weight(1f)
        when (exercise.tracking) {
            Tracking.WeightReps -> {
                Cell(R.string.weight_kg, exercise, number, set.weightKg?.takeIf { it > 0 }, null, cell) { kg -> onSet { it.copy(weightKg = kg) } }
                Reps(exercise, number, set, cell, onSet)
            }
            Tracking.Reps -> Reps(exercise, number, set, cell, onSet)
            Tracking.Time ->
                Cell(
                    R.string.time_seconds, exercise, number, set.durationSeconds?.toDouble(), set.targetSeconds?.toDouble(), cell,
                    whole = true, max = DAY_SECONDS,
                ) { seconds -> onSet { it.copy(durationSeconds = seconds?.roundToInt()) } }
            Tracking.Distance -> {
                Cell(
                    R.string.distance_km, exercise, number, set.distanceMeters?.div(1000), set.targetDistanceMeters?.div(1000), cell,
                ) { km -> onSet { it.copy(distanceMeters = km?.times(1000)?.roundToInt()?.toDouble()) } }
                Cell(
                    R.string.time_minutes, exercise, number, set.durationSeconds?.div(60.0), set.targetSeconds?.div(60.0), cell,
                    max = DAY_SECONDS / 60,
                ) { minutes -> onSet { it.copy(durationSeconds = minutes?.times(60)?.roundToInt()) } }
            }
        }
        val done = stringResource(R.string.set_done, number, exercise.name)
        Checkbox(set.isDone, { onToggle() }, Modifier.width(48.dp).semantics { contentDescription = done })
    }
}

@Composable
private fun Reps(exercise: DraftExercise, number: Int, set: DraftSet, modifier: Modifier, onSet: ((DraftSet) -> DraftSet) -> Unit) {
    Cell(
        R.string.repetitions, exercise, number, set.repsCompleted?.toDouble(), set.targetReps?.toDouble(), modifier, whole = true,
    ) { reps -> onSet { it.copy(repsCompleted = reps?.roundToInt()) } }
}

@Composable
private fun Cell(
    name: Int,
    exercise: DraftExercise,
    number: Int,
    value: Double?,
    planned: Double?,
    modifier: Modifier,
    whole: Boolean = false,
    max: Double = 1000.0,
    onChange: (Double?) -> Unit,
) {
    val description = stringResource(R.string.set_value, stringResource(name), number, exercise.name)
    NumberCell(value, onChange, description, modifier, planned, whole, max)
}

@Composable
private fun Details(draft: WorkoutDraft, onChange: ((WorkoutDraft) -> WorkoutDraft) -> Unit, onDiscard: () -> Unit) {
    Column {
        Rule(Modifier.padding(top = 20.dp))
        SectionHeader(stringResource(R.string.details))
        OutlinedTextField(
            draft.name,
            { name -> onChange { it.copy(name = name.take(100)) } },
            Modifier.fillMaxWidth(),
            label = { Text(stringResource(R.string.workout_name)) },
            singleLine = true,
            keyboardOptions = KeyboardOptions(KeyboardCapitalization.Sentences),
        )
        Row(Modifier.fillMaxWidth().padding(vertical = 8.dp), verticalAlignment = Alignment.CenterVertically) {
            Text(shortDate(draft.date), Modifier.weight(1f), style = MaterialTheme.typography.labelLarge)
            val move = { days: Long -> onChange { it.copy(workoutDate = it.date.plusDays(days).toString()) } }
            ArrowButton("‹", stringResource(R.string.previous_day), { move(-1) })
            if (draft.date < LocalDate.now()) ArrowButton("›", stringResource(R.string.next_day), { move(1) })
        }
        NamedNumber(
            stringResource(R.string.bodyweight_kg),
            draft.bodyweightKg,
            { kg -> onChange { it.copy(bodyweightKg = kg?.takeIf { value -> value > 0 }) } },
            stringResource(R.string.bodyweight_kg),
            Modifier.width(140.dp),
            max = 500.0,
        )
        QuietButton(stringResource(R.string.discard), onDiscard, Modifier.padding(top = 12.dp).offset(x = (-12).dp))
    }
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
