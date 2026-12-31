package com.zaftech.mizan.ui.workouts

import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.offset
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.wrapContentWidth
import androidx.compose.foundation.lazy.items
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.api.Exercise
import com.zaftech.mizan.api.ExerciseHistory
import com.zaftech.mizan.api.ExerciseRecord
import com.zaftech.mizan.api.ExerciseSession
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.ui.HairRule
import com.zaftech.mizan.ui.Loaded
import com.zaftech.mizan.ui.LoadedPage
import com.zaftech.mizan.ui.LoadingViewModel
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.QuietButton
import com.zaftech.mizan.ui.Rule
import com.zaftech.mizan.ui.SecondaryButton
import com.zaftech.mizan.ui.SectionHeader
import java.time.LocalDate

class ExerciseViewModel(private val api: MizanApi, private val id: String) : LoadingViewModel<ExerciseHistory>() {
    private var pages = 1

    override suspend fun load(): ExerciseHistory {
        val first = api.exerciseHistory(id, 1)
        val older = (2..pages).flatMap { api.exerciseHistory(id, it).sessions.items }
        return first.copy(sessions = first.sessions.copy(items = first.sessions.items + older))
    }

    fun older() = change { pages++ }
}

/** One exercise: how it is done, the person's records in it, and every time they did it. */
@Composable
fun ExerciseScreen(
    name: String,
    state: Loaded<ExerciseHistory>,
    onBack: () -> Unit,
    onRefresh: () -> Unit,
    onOlder: () -> Unit,
    onVideo: (String) -> Unit,
) {
    LoadedPage(state.value?.exercise?.name ?: name, state, onBack, onRefresh) { history ->
        item("about") { About(history.exercise, onVideo) }
        if (history.sessions.items.isEmpty()) {
            item("never") {
                Rule(Modifier.padding(top = 20.dp))
                MutedText(stringResource(R.string.exercise_never_done), Modifier.padding(top = 12.dp))
            }
            return@LoadedPage
        }
        item("records") {
            Rule(Modifier.padding(top = 20.dp))
            SectionHeader(stringResource(R.string.personal_records))
            history.records.forEach { Record(recordName(it.measure), it) }
            history.estimatedOneRepMax?.let { Record(stringResource(R.string.one_rep_max), it) }
            // A way of recording that changed in between cannot be compared.
            val best = history.points.filter { it.measure == history.points.last().measure }.map { it.best }
            if (best.size > 1) Line(best, Modifier.fillMaxWidth().padding(top = 16.dp, bottom = 4.dp).height(72.dp))
        }
        item("history") {
            Rule(Modifier.padding(top = 20.dp))
            SectionHeader(stringResource(R.string.workout_history))
        }
        items(history.sessions.items) { Session(it) }
        if (history.sessions.items.size < history.sessions.totalCount) {
            item("older") {
                SecondaryButton(stringResource(R.string.older_workouts), onOlder, Modifier.padding(top = 12.dp), enabled = !state.loading)
            }
        }
    }
}

@Composable
private fun About(exercise: Exercise, onVideo: (String) -> Unit) {
    Column {
        MuscleFigure(exercise.muscleGroup, Modifier.fillMaxWidth().height(200.dp).padding(bottom = 16.dp).wrapContentWidth())
        val parts = listOfNotNull(exercise.muscleGroup?.let { muscleName(it) }, exercise.equipment?.takeIf { it != "None" })
        MutedText(parts.joinToString(" · "))
        if (!exercise.description.isNullOrBlank()) {
            Text(exercise.description, Modifier.padding(top = 8.dp), style = MaterialTheme.typography.bodyLarge)
        }
        exercise.videoUrl?.takeIf { it.startsWith("https://") }?.let { video ->
            QuietButton(stringResource(R.string.watch_video), { onVideo(video) }, Modifier.offset(x = (-12).dp))
        }
    }
}

@Composable
private fun Record(name: String, record: ExerciseRecord) =
    Figure("$name · ${shortDate(LocalDate.parse(record.date))}", measureText(record.measure, record.value))

@Composable
private fun recordName(measure: String) = stringResource(
    when (measure) {
        "Reps" -> R.string.record_reps
        "Distance" -> R.string.record_distance
        "Time" -> R.string.record_time
        else -> R.string.record_weight
    },
)

@Composable
private fun Session(session: ExerciseSession) {
    HairRule()
    Column(Modifier.fillMaxWidth().padding(vertical = 10.dp)) {
        Text("${shortDate(LocalDate.parse(session.date))} · ${workoutName(session.workoutName)}", style = MaterialTheme.typography.labelLarge)
        MutedText(setsText(session.sets))
        if (!session.notes.isNullOrBlank()) MutedText(session.notes)
    }
}
