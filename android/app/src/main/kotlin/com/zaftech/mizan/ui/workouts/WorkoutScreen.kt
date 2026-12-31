package com.zaftech.mizan.ui.workouts

import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.itemsIndexed
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.api.Workout
import com.zaftech.mizan.api.WorkoutExercise
import com.zaftech.mizan.ui.HairRule
import com.zaftech.mizan.ui.Loaded
import com.zaftech.mizan.ui.LoadedPage
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.PrimaryButton
import com.zaftech.mizan.ui.RemoveDialog
import com.zaftech.mizan.ui.Rule
import com.zaftech.mizan.ui.SecondaryButton

@OptIn(ExperimentalLayoutApi::class)
@Composable
fun WorkoutScreen(
    state: Loaded<Workout>,
    unfinished: Boolean,
    onBack: () -> Unit,
    onRefresh: () -> Unit,
    onRepeat: (Workout) -> Unit,
    onEdit: (Workout) -> Unit,
    onSaveAsTemplate: () -> Unit,
    onExercise: (WorkoutExercise) -> Unit,
    onRemove: () -> Unit,
) {
    var removing by remember { mutableStateOf(false) }
    val start = askBeforeReplacing(unfinished)
    val workout = state.value

    LoadedPage(
        workout?.let { workoutName(it.name) } ?: stringResource(R.string.workout),
        state,
        onBack,
        onRefresh,
        bottom = {
            PrimaryButton(
                stringResource(R.string.repeat_workout),
                { if (workout != null) start { onRepeat(workout) } },
                Modifier.fillMaxWidth(),
                enabled = workout != null && !state.loading,
            )
        },
    ) { shown ->
        item("summary") {
            Text(shortDate(shown.day), style = MaterialTheme.typography.labelLarge)
            MutedText(summaryText(shown), Modifier.padding(bottom = 16.dp))
        }
        itemsIndexed(shown.exercises) { _, exercise ->
            ExerciseLine(exercise.exerciseName, setsDoneText(exercise), exercise.notes, exercise.supersetWithNext) { onExercise(exercise) }
        }
        shown.notes?.let { notes -> item("notes") { MutedText(notes, Modifier.padding(top = 12.dp)) } }
        item("actions") {
            Rule(Modifier.padding(top = 12.dp))
            FlowRow(Modifier.padding(top = 12.dp), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                SecondaryButton(stringResource(R.string.edit), { start { onEdit(shown) } }, enabled = !state.loading)
                SecondaryButton(stringResource(R.string.save_as_template), onSaveAsTemplate)
                SecondaryButton(stringResource(R.string.remove), { removing = true }, enabled = !state.loading)
            }
        }
    }

    if (removing) {
        RemoveDialog(
            stringResource(R.string.remove_workout_title),
            stringResource(R.string.remove_workout_body),
            onConfirm = {
                removing = false
                onRemove()
            },
            onDismiss = { removing = false },
        )
    }
}

/** An exercise as it was done or is planned. */
@Composable
fun ExerciseLine(name: String, detail: String, notes: String?, supersetWithNext: Boolean, onClick: (() -> Unit)? = null) {
    HairRule()
    Column((if (onClick == null) Modifier else Modifier.clickable(onClick = onClick)).fillMaxWidth().padding(vertical = 10.dp)) {
        Text(name, style = MaterialTheme.typography.labelLarge)
        MutedText(detail)
        if (!notes.isNullOrBlank()) MutedText(notes)
        if (supersetWithNext) MutedText(stringResource(R.string.superset_with_next))
    }
}
