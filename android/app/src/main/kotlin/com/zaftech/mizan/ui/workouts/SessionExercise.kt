package com.zaftech.mizan.ui.workouts

import androidx.annotation.DrawableRes
import androidx.compose.foundation.BorderStroke
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.offset
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.layout.wrapContentHeight
import androidx.compose.foundation.layout.wrapContentWidth
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Checkbox
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedIconButton
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.key
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.selected
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.input.KeyboardCapitalization
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.api.ExerciseRecord
import com.zaftech.mizan.api.ExerciseSession
import com.zaftech.mizan.ui.HairRule
import com.zaftech.mizan.ui.IconAction
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.NamedNumber
import com.zaftech.mizan.ui.NumberCell
import com.zaftech.mizan.ui.QuietButton
import com.zaftech.mizan.ui.Rule
import com.zaftech.mizan.ui.ScreenPadding
import com.zaftech.mizan.ui.measured
import com.zaftech.mizan.ui.theme.ledger
import com.zaftech.mizan.workouts.DraftExercise
import com.zaftech.mizan.workouts.DraftSet
import com.zaftech.mizan.workouts.SetKind
import com.zaftech.mizan.workouts.Tracking
import com.zaftech.mizan.workouts.addSet
import com.zaftech.mizan.workouts.addWarmUp
import com.zaftech.mizan.workouts.changeExercise
import com.zaftech.mizan.workouts.changeSet
import com.zaftech.mizan.workouts.lastTime
import com.zaftech.mizan.workouts.newRecord
import com.zaftech.mizan.workouts.removeSet
import com.zaftech.mizan.workouts.rest
import com.zaftech.mizan.workouts.spreadWeight
import com.zaftech.mizan.workouts.toggleSet
import java.time.LocalDate
import kotlin.math.roundToInt

private const val DAY_SECONDS = 86_400.0
private val NumberWidth = 40.dp

/** What the person did in an exercise before today. */
internal class Before(val lastTime: ExerciseSession?, val record: ExerciseRecord?)

/** One exercise, with the set to do large enough to read and change at arm's length. */
@Composable
internal fun ExercisePage(
    exercise: DraftExercise,
    before: Before,
    isLast: Boolean,
    focus: DraftSet?,
    onFocus: (String?) -> Unit,
    actions: SessionActions,
) {
    var chosen by rememberSaveable { mutableStateOf<String?>(null) }
    val change = { edit: (DraftExercise) -> DraftExercise -> actions.onChange { it.changeExercise(exercise.uid, edit) } }

    LazyColumn(
        Modifier.widthIn(max = 640.dp).fillMaxSize(),
        contentPadding = PaddingValues(horizontal = ScreenPadding, vertical = 12.dp),
    ) {
        item("picture") {
            MuscleFigure(exercise.muscleGroup, Modifier.fillMaxWidth().height(184.dp).wrapContentWidth())
        }
        item("name") {
            Row(Modifier.padding(top = 12.dp), verticalAlignment = Alignment.CenterVertically) {
                Text(exercise.name, Modifier.weight(1f).semantics { heading() }, style = MaterialTheme.typography.titleLarge)
                Tools(exercise, isLast, actions, change)
            }
            if (exercise.supersetWithNext && !isLast) MutedText(stringResource(R.string.superset_with_next))
            if (!exercise.notes.isNullOrBlank()) MutedText(exercise.notes)
            LookBack(exercise, before)
        }
        if (focus != null) {
            item("focus") {
                val at = exercise.sets.indexOf(focus) + 1
                val onSet = { edit: (DraftSet) -> DraftSet -> actions.onChange { it.changeSet(exercise.uid, focus.uid, edit) } }
                Column(Modifier.padding(top = 12.dp)) {
                    Rule()
                    MutedText(
                        stringResource(R.string.set_of, at, exercise.sets.size),
                        Modifier.fillMaxWidth().padding(top = 12.dp).wrapContentWidth(),
                    )
                    // Each set has its own boxes: a half-typed figure must not follow to the next one.
                    key(focus.uid) { Steppers(exercise, at, focus, onSet) }
                }
            }
        }
        item("sets") {
            Rule(Modifier.padding(top = 12.dp))
            exercise.sets.forEachIndexed { index, set ->
                if (index > 0) HairRule()
                SetRow(
                    exercise,
                    index + 1,
                    set,
                    isFocus = set.uid == focus?.uid,
                    onFocus = { onFocus(set.uid) },
                    onToggle = {
                        onFocus(null)
                        actions.onChange { it.toggleSet(exercise.uid, set.uid) }
                    },
                    onNumber = { chosen = set.uid },
                )
            }
            IconAction(
                R.drawable.ic_plus,
                stringResource(R.string.add_set),
                { change(DraftExercise::addSet) },
                Modifier.offset(x = (-12).dp),
                enabled = exercise.sets.size < 50,
            )
        }
    }

    val at = exercise.sets.indexOfFirst { it.uid == chosen }
    if (at >= 0) {
        val set = exercise.sets[at]
        SetDialog(
            at + 1,
            set,
            onSet = { edit -> change { it.copy(sets = it.sets.map { row -> if (row.uid == set.uid) edit(row) else row }) } },
            onRemove = {
                chosen = null
                change { it.removeSet(set.uid) }
            },
            onDismiss = { chosen = null },
        )
    }
}

/** What helps with an exercise while it is being done. */
@Composable
private fun Tools(exercise: DraftExercise, isLast: Boolean, actions: SessionActions, change: ((DraftExercise) -> DraftExercise) -> Unit) {
    var plates by rememberSaveable { mutableStateOf(false) }
    var settings by rememberSaveable { mutableStateOf(false) }
    IconAction(R.drawable.ic_history, stringResource(R.string.exercise_page), { actions.onExercise(exercise) })
    if (exercise.tracking == Tracking.WeightReps) IconAction(R.drawable.ic_weight, stringResource(R.string.plates), { plates = true })
    ExerciseMenu(exercise, actions) { pick ->
        pick(R.string.exercise_settings) { settings = true }
        pick(R.string.add_warm_up) { change(DraftExercise::addWarmUp) }
        if (exercise.tracking == Tracking.WeightReps) pick(R.string.spread_weight) { change(DraftExercise::spreadWeight) }
        if (!isLast) {
            pick(if (exercise.supersetWithNext) R.string.end_superset else R.string.make_superset) {
                change { it.copy(supersetWithNext = !it.supersetWithNext) }
            }
        }
    }
    if (plates) PlatesDialog(exercise, onBar = { bar -> change { it.copy(barKg = bar) } }, onDismiss = { plates = false })
    if (settings) SettingsDialog(exercise, change) { settings = false }
}

@Composable
private fun SettingsDialog(exercise: DraftExercise, change: ((DraftExercise) -> DraftExercise) -> Unit, onDismiss: () -> Unit) {
    AlertDialog(
        onDismissRequest = onDismiss,
        shape = MaterialTheme.shapes.small,
        title = { Text(exercise.name) },
        text = {
            Column(Modifier.verticalScroll(rememberScrollState()), Arrangement.spacedBy(12.dp)) {
                OutlinedTextField(
                    exercise.notes.orEmpty(),
                    { text -> change { it.copy(notes = text.take(500)) } },
                    Modifier.fillMaxWidth(),
                    label = { Text(stringResource(R.string.notes)) },
                    keyboardOptions = KeyboardOptions(KeyboardCapitalization.Sentences),
                )
                NamedNumber(
                    stringResource(R.string.rest_after_set),
                    exercise.restSecondsMax?.toDouble(),
                    { seconds -> change { it.rest(seconds?.roundToInt()) } },
                    stringResource(R.string.value_of, stringResource(R.string.rest_after_set), exercise.name),
                    Modifier.width(140.dp),
                    whole = true,
                    max = 3600.0,
                )
                Choice(stringResource(R.string.recorded_as), Tracking.entries, exercise.tracking, { trackingName(it) }) { tracking ->
                    change { it.copy(tracking = tracking) }
                }
            }
        },
        confirmButton = { QuietButton(stringResource(R.string.done), onDismiss) },
    )
}

@Composable
private fun LookBack(exercise: DraftExercise, before: Before) {
    val sets = before.lastTime?.sets.orEmpty().filter { it.kind != SetKind.WarmUp }
    if (before.lastTime != null && sets.isNotEmpty()) {
        MutedText(stringResource(R.string.last_time, shortDate(LocalDate.parse(before.lastTime.date)), setsText(sets)))
    }
    val record = before.record ?: return
    val beaten = exercise.newRecord(record)
    if (beaten == null) {
        MutedText(stringResource(R.string.to_beat, measureText(record.measure, record.value)))
    } else {
        Row(Modifier.padding(top = 4.dp), Arrangement.spacedBy(8.dp), Alignment.CenterVertically) {
            Icon(painterResource(R.drawable.ic_trophy), null, Modifier.size(20.dp), tint = MaterialTheme.ledger.teal)
            Text(
                stringResource(R.string.new_record, measureText(record.measure, beaten)),
                Modifier.semantics { liveRegion = LiveRegionMode.Polite },
                style = MaterialTheme.typography.labelLarge,
            )
        }
    }
}

@Composable
private fun Steppers(exercise: DraftExercise, number: Int, set: DraftSet, onSet: ((DraftSet) -> DraftSet) -> Unit) {
    when (exercise.tracking) {
        Tracking.WeightReps -> {
            Stepper(R.string.weight_kg, exercise, number, set.weightKg?.takeIf { it > 0 }, null, 2.5) { kg -> onSet { it.copy(weightKg = kg) } }
            Reps(exercise, number, set, onSet)
        }
        Tracking.Reps -> Reps(exercise, number, set, onSet)
        Tracking.Time ->
            Stepper(
                R.string.time_seconds, exercise, number, set.durationSeconds?.toDouble(), set.targetSeconds?.toDouble(), 5.0,
                whole = true, max = DAY_SECONDS,
            ) { seconds -> onSet { it.copy(durationSeconds = seconds?.roundToInt()) } }
        Tracking.Distance -> {
            Stepper(
                R.string.distance_km, exercise, number, set.distanceMeters?.div(1000), set.targetDistanceMeters?.div(1000), 0.1,
            ) { km -> onSet { it.copy(distanceMeters = km?.times(1000)?.roundToInt()?.toDouble()) } }
            Stepper(
                R.string.time_minutes, exercise, number, set.durationSeconds?.div(60.0), set.targetSeconds?.div(60.0), 1.0,
                max = DAY_SECONDS / 60,
            ) { minutes -> onSet { it.copy(durationSeconds = minutes?.times(60)?.roundToInt()) } }
        }
    }
}

@Composable
private fun Reps(exercise: DraftExercise, number: Int, set: DraftSet, onSet: ((DraftSet) -> DraftSet) -> Unit) {
    Stepper(
        R.string.repetitions, exercise, number, set.repsCompleted?.toDouble(), set.targetReps?.toDouble(), 1.0, whole = true,
    ) { reps -> onSet { it.copy(repsCompleted = reps?.roundToInt()) } }
}

/** A figure between less and more. It can also be typed. */
@Composable
private fun Stepper(
    name: Int,
    exercise: DraftExercise,
    number: Int,
    value: Double?,
    planned: Double?,
    step: Double,
    whole: Boolean = false,
    max: Double = 1000.0,
    onChange: (Double?) -> Unit,
) {
    val title = stringResource(name)
    val move = { by: Double -> onChange(((value ?: planned ?: 0.0) + by).coerceIn(0.0, max)) }
    Row(Modifier.fillMaxWidth().padding(vertical = 8.dp), verticalAlignment = Alignment.CenterVertically) {
        StepButton(R.drawable.ic_minus, stringResource(R.string.less_of, title)) { move(-step) }
        Column(Modifier.weight(1f), horizontalAlignment = Alignment.CenterHorizontally) {
            NumberCell(
                value,
                onChange,
                stringResource(R.string.set_value, title, number, exercise.name),
                Modifier.fillMaxWidth(),
                planned,
                whole,
                max,
                large = true,
            )
            MutedText(title)
        }
        StepButton(R.drawable.ic_plus, stringResource(R.string.more_of, title)) { move(step) }
    }
}

@Composable
private fun StepButton(@DrawableRes icon: Int, description: String, onClick: () -> Unit) {
    OutlinedIconButton(
        onClick,
        Modifier.size(56.dp),
        shape = MaterialTheme.shapes.small,
        border = BorderStroke(1.dp, MaterialTheme.colorScheme.outline),
    ) { Icon(painterResource(icon), description, Modifier.size(24.dp)) }
}

@Composable
private fun SetRow(
    exercise: DraftExercise,
    number: Int,
    set: DraftSet,
    isFocus: Boolean,
    onFocus: () -> Unit,
    onToggle: () -> Unit,
    onNumber: () -> Unit,
) {
    Row(Modifier.fillMaxWidth(), Arrangement.spacedBy(8.dp), Alignment.CenterVertically) {
        val options = stringResource(R.string.set_options, number, exercise.name)
        Column(
            Modifier.width(NumberWidth).heightIn(min = 48.dp).clickable(onClick = onNumber).semantics { contentDescription = options },
            verticalArrangement = Arrangement.Center,
        ) {
            Text(numberText(number, set.kind), style = MaterialTheme.typography.labelLarge)
            set.rpe?.let { MutedText("@${measured(it)}") }
        }
        val title = stringResource(R.string.set_of, number, exercise.sets.size)
        Text(
            setText(set, exercise.tracking).ifEmpty { "–" },
            Modifier.weight(1f).clickable(onClickLabel = title, onClick = onFocus).semantics { selected = isFocus }
                .heightIn(min = 48.dp).wrapContentHeight(),
            color = if (isFocus || set.isDone) MaterialTheme.colorScheme.onSurface else MaterialTheme.colorScheme.onSurfaceVariant,
            style = if (isFocus) MaterialTheme.typography.labelLarge else MaterialTheme.typography.bodyMedium,
        )
        val done = stringResource(R.string.set_done, number, exercise.name)
        Checkbox(set.isDone, { onToggle() }, Modifier.width(48.dp).semantics { contentDescription = done })
    }
}

/** The number, or what else the set was: only the sets that are not plain ones stand out. */
@Composable
private fun numberText(number: Int, kind: SetKind) = when (kind) {
    SetKind.Working -> number.toString()
    SetKind.WarmUp -> stringResource(R.string.warm_up_letter)
    SetKind.Drop -> stringResource(R.string.drop_letter)
    SetKind.Failure -> stringResource(R.string.failure_letter)
}
