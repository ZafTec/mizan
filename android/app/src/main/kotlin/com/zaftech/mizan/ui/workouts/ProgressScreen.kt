package com.zaftech.mizan.ui.workouts

import androidx.compose.foundation.Canvas
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.lazy.items
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.geometry.Offset
import androidx.compose.ui.graphics.Path
import androidx.compose.ui.graphics.StrokeCap
import androidx.compose.ui.graphics.StrokeJoin
import androidx.compose.ui.graphics.drawscope.Stroke
import androidx.compose.ui.res.pluralStringResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.api.ExerciseStats
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.api.WorkoutStats
import com.zaftech.mizan.ui.Bar
import com.zaftech.mizan.ui.Choices
import com.zaftech.mizan.ui.HairRule
import com.zaftech.mizan.ui.Loaded
import com.zaftech.mizan.ui.LoadedPage
import com.zaftech.mizan.ui.LoadingViewModel
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.Rule
import com.zaftech.mizan.ui.SectionHeader
import com.zaftech.mizan.ui.figure
import com.zaftech.mizan.ui.measured
import com.zaftech.mizan.ui.theme.ledger
import java.time.LocalDate

/** How many days back the figures go. */
private val Ranges = listOf(30, 90, 365)

data class Progress(val days: Int, val stats: WorkoutStats)

class ProgressViewModel(private val api: MizanApi) : LoadingViewModel<Progress>() {
    private var days = 90

    override suspend fun load(): Progress {
        val today = LocalDate.now()
        return Progress(days, api.workoutStats(today.minusDays(days - 1L), today))
    }

    fun show(days: Int) = change { this.days = days }
}

@Composable
fun ProgressScreen(
    state: Loaded<Progress>,
    onBack: () -> Unit,
    onRefresh: () -> Unit,
    onRange: (Int) -> Unit,
    onExercise: (ExerciseStats) -> Unit,
) {
    LoadedPage(stringResource(R.string.progress), state, onBack, onRefresh) { (days, stats) ->
        item("range") {
            Choices(Ranges, days, { pluralStringResource(R.plurals.days, it, it) }, onRange, Modifier.padding(bottom = 8.dp))
        }
        item("figures") {
            Figure(R.string.workouts_a_week, measured(stats.workoutsPerWeek))
            Figure(R.string.sets_a_week, measured(stats.setsPerWeek))
            Figure(R.string.average_session, stringResource(R.string.minutes, stats.averageSessionMinutes.toInt()))
            Figure(R.string.total_volume, stringResource(R.string.kg, figure(stats.totalVolumeKg)))
            Figure(R.string.personal_records, figure(stats.personalRecordCount))
            stats.heaviestLift?.let { lift ->
                Figure(R.string.heaviest_lift, "${lift.name} · ${stringResource(R.string.kg, measured(lift.weightKg))}")
            }
        }
        if (stats.perMuscleGroup.isNotEmpty()) {
            item("muscles") {
                Rule(Modifier.padding(top = 20.dp))
                SectionHeader(stringResource(R.string.sets_by_muscle))
                val most = stats.perMuscleGroup.maxOf { it.setsPerWeek }
                stats.perMuscleGroup.forEach { muscle ->
                    Row(Modifier.fillMaxWidth().padding(top = 8.dp), horizontalArrangement = Arrangement.SpaceBetween) {
                        MutedText(muscleName(muscle.muscleGroup))
                        Text(measured(muscle.setsPerWeek), style = MaterialTheme.typography.labelLarge)
                    }
                    Bar(muscle.setsPerWeek, most, MaterialTheme.ledger.teal, Modifier.padding(top = 4.dp))
                }
            }
        }
        item("exercises") {
            Rule(Modifier.padding(top = 20.dp))
            SectionHeader(stringResource(R.string.by_exercise))
            if (stats.perExercise.isEmpty()) MutedText(stringResource(R.string.no_workouts))
        }
        items(stats.perExercise.filter { it.points.isNotEmpty() }, key = { it.exerciseId }) { exercise ->
            ExerciseProgress(exercise) { onExercise(exercise) }
        }
    }
}

@Composable
private fun Figure(name: Int, value: String) = Figure(stringResource(name), value)

@Composable
internal fun Figure(name: String, value: String) {
    HairRule()
    Row(
        Modifier.fillMaxWidth().padding(vertical = 10.dp).semantics(mergeDescendants = true) {},
        horizontalArrangement = Arrangement.spacedBy(12.dp),
    ) {
        MutedText(name, Modifier.weight(1f))
        Text(value, style = MaterialTheme.typography.labelLarge)
    }
}

@Composable
private fun ExerciseProgress(exercise: ExerciseStats, onClick: () -> Unit) {
    val points = exercise.points
    // A way of recording that changed in between cannot be compared.
    val measure = points.last().measure
    val same = points.filter { it.measure == measure }
    HairRule()
    Row(
        Modifier.fillMaxWidth().clickable(onClick = onClick).padding(vertical = 10.dp),
        horizontalArrangement = Arrangement.spacedBy(12.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Column(Modifier.weight(1f)) {
            Text(exercise.name, style = MaterialTheme.typography.labelLarge)
            MutedText(pluralStringResource(R.plurals.sessions, points.size, points.size))
            MutedText(
                stringResource(
                    R.string.latest_and_best,
                    measureText(measure, same.last().best),
                    measureText(measure, same.maxOf { it.best }),
                ),
            )
        }
        if (same.size > 1) Line(same.map { it.best }, Modifier.width(96.dp).height(32.dp))
    }
}

/** The course of an exercise. The text beside it has the figures, so it has no label. */
@Composable
internal fun Line(values: List<Double>, modifier: Modifier) {
    val ink = MaterialTheme.colorScheme.onBackground
    Canvas(modifier) {
        val low = values.min()
        val range = (values.max() - low).takeIf { it > 0 }
        val points = values.mapIndexed { index, value ->
            Offset(
                index * size.width / values.lastIndex,
                if (range == null) size.height / 2 else size.height * (1 - ((value - low) / range).toFloat()),
            )
        }
        val path = Path().apply {
            moveTo(points.first().x, points.first().y)
            points.drop(1).forEach { lineTo(it.x, it.y) }
        }
        drawPath(path, ink, style = Stroke(2.dp.toPx(), cap = StrokeCap.Round, join = StrokeJoin.Round))
        drawCircle(ink, 3.dp.toPx(), points.last())
    }
}
