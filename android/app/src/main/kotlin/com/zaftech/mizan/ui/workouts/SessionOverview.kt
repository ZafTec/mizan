package com.zaftech.mizan.ui.workouts

import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.offset
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.itemsIndexed
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.pluralStringResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.input.KeyboardCapitalization
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.ui.HairRule
import com.zaftech.mizan.ui.IconAction
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.NamedNumber
import com.zaftech.mizan.ui.QuietButton
import com.zaftech.mizan.ui.Rule
import com.zaftech.mizan.ui.ScreenPadding
import com.zaftech.mizan.ui.SecondaryButton
import com.zaftech.mizan.ui.SectionHeader
import com.zaftech.mizan.workouts.DraftExercise
import com.zaftech.mizan.workouts.WorkoutDraft
import com.zaftech.mizan.workouts.changeExercise
import com.zaftech.mizan.workouts.moveExercise
import com.zaftech.mizan.workouts.removeExercise
import java.time.LocalDate

/** Every exercise of the workout, to go to one, change their order or finish. */
@Composable
internal fun SessionOverview(
    draft: WorkoutDraft,
    note: String?,
    actions: SessionActions,
    onOpen: (DraftExercise) -> Unit,
    onDiscard: () -> Unit,
) {
    LazyColumn(
        Modifier.widthIn(max = 640.dp).fillMaxSize(),
        contentPadding = PaddingValues(horizontal = ScreenPadding, vertical = 12.dp),
    ) {
        item("progress") {
            MutedText(
                if (draft.exercises.isEmpty()) stringResource(R.string.no_exercises_yet) else progressText(draft),
                Modifier.padding(bottom = 8.dp),
            )
            if (note != null && draft.doneCount == 0) MutedText(note, Modifier.padding(bottom = 8.dp))
        }
        itemsIndexed(draft.exercises, key = { _, exercise -> exercise.uid }) { index, exercise ->
            Column(Modifier.animateItem()) {
                HairRule()
                ExerciseRow(exercise, index == 0, index == draft.exercises.lastIndex, actions) { onOpen(exercise) }
            }
        }
        item("add") {
            Rule()
            SecondaryButton(stringResource(R.string.add_exercise), actions.onAddExercise, Modifier.padding(top = 12.dp))
        }
        item("details") { Details(draft, actions.onChange, onDiscard) }
    }
}

@Composable
private fun ExerciseRow(exercise: DraftExercise, isFirst: Boolean, isLast: Boolean, actions: SessionActions, onOpen: () -> Unit) {
    Row(verticalAlignment = Alignment.CenterVertically) {
        Row(
            Modifier.weight(1f).clickable(onClick = onOpen).padding(vertical = 8.dp),
            Arrangement.spacedBy(12.dp),
            Alignment.CenterVertically,
        ) {
            MuscleThumbnail(exercise.muscleGroup)
            Column {
                Text(exercise.name, style = MaterialTheme.typography.labelLarge)
                val count = exercise.sets.size
                MutedText(pluralStringResource(R.plurals.sets_done, count, exercise.sets.count { it.isDone }, count))
                if (exercise.supersetWithNext && !isLast) MutedText(stringResource(R.string.superset_with_next))
            }
        }
        ExerciseMenu(exercise, actions) { pick ->
            val move = { places: Int -> actions.onChange { it.moveExercise(exercise.uid, places) } }
            if (!isFirst) pick(R.string.up) { move(-1) }
            if (!isLast) {
                pick(R.string.down) { move(1) }
                pick(if (exercise.supersetWithNext) R.string.end_superset else R.string.make_superset) {
                    actions.onChange { it.changeExercise(exercise.uid) { row -> row.copy(supersetWithNext = !row.supersetWithNext) } }
                }
            }
        }
    }
}

/** What can be done with an exercise: [more] of the page it is on, then what every page has. */
@Composable
internal fun ExerciseMenu(
    exercise: DraftExercise,
    actions: SessionActions,
    more: @Composable (pick: @Composable (name: Int, onClick: () -> Unit) -> Unit) -> Unit,
) {
    var open by remember { mutableStateOf(false) }
    Box {
        IconAction(R.drawable.ic_ellipsis_vertical, stringResource(R.string.more_for, exercise.name), { open = true })
        DropdownMenu(open, { open = false }) {
            val pick = @Composable { name: Int, onClick: () -> Unit ->
                DropdownMenuItem({ Text(stringResource(name)) }, {
                    open = false
                    onClick()
                })
            }
            more(pick)
            pick(R.string.swap_exercise) { actions.onSwapExercise(exercise) }
            pick(R.string.remove_exercise) { actions.onChange { it.removeExercise(exercise.uid) } }
        }
    }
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
            IconAction(R.drawable.ic_chevron_left, stringResource(R.string.previous_day), { move(-1) })
            if (draft.date < LocalDate.now()) {
                IconAction(R.drawable.ic_chevron_right, stringResource(R.string.next_day), { move(1) })
            }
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
