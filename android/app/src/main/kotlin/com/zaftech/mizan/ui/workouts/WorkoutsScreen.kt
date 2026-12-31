package com.zaftech.mizan.ui.workouts

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.items
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.pluralStringResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.api.Workout
import com.zaftech.mizan.api.WorkoutTemplate
import com.zaftech.mizan.ui.IconAction
import com.zaftech.mizan.ui.LinkRow
import com.zaftech.mizan.ui.Loaded
import com.zaftech.mizan.ui.LoadedPage
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.PrimaryButton
import com.zaftech.mizan.ui.RemoveDialog
import com.zaftech.mizan.ui.Rule
import com.zaftech.mizan.ui.SecondaryButton
import com.zaftech.mizan.ui.SectionHeader
import com.zaftech.mizan.ui.atEdge
import com.zaftech.mizan.workouts.SessionState
import com.zaftech.mizan.workouts.WorkoutDraft

class WorkoutsActions(
    val onBack: () -> Unit,
    val onRefresh: () -> Unit,
    val onStartEmpty: () -> Unit,
    val onStart: (WorkoutTemplate) -> Unit,
    val onResume: () -> Unit,
    val onDiscard: () -> Unit,
    val onTemplates: () -> Unit,
    val onProgress: () -> Unit,
    val onWorkout: (Workout) -> Unit,
    val onOlder: () -> Unit,
    val onRemind: () -> Unit,
)

@OptIn(ExperimentalLayoutApi::class)
@Composable
fun WorkoutsScreen(state: Loaded<Training>, session: SessionState, actions: WorkoutsActions) {
    val draft = session.draft
    var discarding by remember { mutableStateOf(false) }
    val start = askBeforeReplacing(draft != null)

    LoadedPage(
        stringResource(R.string.workouts),
        state,
        actions.onBack,
        actions.onRefresh,
        bottom = {
            PrimaryButton(
                stringResource(if (draft == null) R.string.start_empty_workout else R.string.resume_workout),
                if (draft == null) actions.onStartEmpty else actions.onResume,
                Modifier.fillMaxWidth(),
                // Until the server answered, a session from the website could be replaced unseen.
                enabled = session.ready || draft != null,
            )
        },
        trailing = { IconAction(R.drawable.ic_bell_plus, stringResource(R.string.remind_me), actions.onRemind) },
    ) { training ->
        if (draft != null) item("unfinished") { Unfinished(draft) { discarding = true } }
        training.next?.let { next ->
            item("next") {
                SectionHeader(stringResource(R.string.next_up))
                Text(next.name, style = MaterialTheme.typography.labelLarge)
                MutedText(namesText(next))
                SecondaryButton(
                    stringResource(R.string.start_workout),
                    { start { actions.onStart(next) } },
                    Modifier.padding(top = 12.dp, bottom = 12.dp),
                    enabled = !state.loading && session.ready,
                )
                Rule(Modifier.padding(top = 12.dp))
            }
        }
        item("more") {
            FlowRow(Modifier.padding(vertical = 12.dp), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                SecondaryButton(stringResource(R.string.templates), actions.onTemplates)
                SecondaryButton(stringResource(R.string.progress), actions.onProgress)
            }
        }
        item("history") {
            Rule(Modifier.padding(top = 12.dp))
            SectionHeader(stringResource(R.string.workout_history))
            if (training.history.isEmpty()) MutedText(stringResource(R.string.no_workouts))
        }
        items(training.history, key = { it.id }) { workout -> WorkoutRow(workout) { actions.onWorkout(workout) } }
        if (training.hasOlder) {
            item("older") {
                SecondaryButton(
                    stringResource(R.string.older_workouts), actions.onOlder, Modifier.padding(top = 12.dp), enabled = !state.loading,
                )
            }
        }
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

@Composable
private fun Unfinished(draft: WorkoutDraft, onDiscard: () -> Unit) {
    Column {
        SectionHeader(stringResource(R.string.unfinished_workout)) {
            IconAction(R.drawable.ic_trash, stringResource(R.string.discard), onDiscard, Modifier.atEdge())
        }
        Text(workoutName(draft.name), style = MaterialTheme.typography.labelLarge)
        MutedText(progressText(draft))
        Rule(Modifier.padding(top = 20.dp))
    }
}

@Composable
fun progressText(draft: WorkoutDraft): String = pluralStringResource(R.plurals.sets_done, draft.setCount, draft.doneCount, draft.setCount)

@Composable
private fun WorkoutRow(workout: Workout, onClick: () -> Unit) {
    LinkRow(workoutName(workout.name), summaryText(workout), onClick, trailing = shortDate(workout.day))
}

@Composable
fun DiscardDialog(onConfirm: () -> Unit, onDismiss: () -> Unit) {
    RemoveDialog(
        stringResource(R.string.discard_workout_title),
        stringResource(R.string.discard_workout_body),
        onConfirm,
        onDismiss,
        confirm = stringResource(R.string.discard),
    )
}

/** Asks first when a start would replace the [unfinished] session. */
@Composable
fun askBeforeReplacing(unfinished: Boolean): (start: () -> Unit) -> Unit {
    var waiting by remember { mutableStateOf<(() -> Unit)?>(null) }
    waiting?.let { start ->
        DiscardDialog(
            onConfirm = {
                waiting = null
                start()
            },
            onDismiss = { waiting = null },
        )
    }
    return { start -> if (unfinished) waiting = start else start() }
}
