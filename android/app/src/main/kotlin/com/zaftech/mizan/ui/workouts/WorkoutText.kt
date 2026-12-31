package com.zaftech.mizan.ui.workouts

import androidx.compose.runtime.Composable
import androidx.compose.ui.res.pluralStringResource
import androidx.compose.ui.res.stringResource
import com.zaftech.mizan.R
import com.zaftech.mizan.api.TemplateExercise
import com.zaftech.mizan.api.Workout
import com.zaftech.mizan.api.WorkoutExercise
import com.zaftech.mizan.api.WorkoutSet
import com.zaftech.mizan.api.WorkoutTemplate
import com.zaftech.mizan.ui.dateText
import com.zaftech.mizan.ui.figure
import com.zaftech.mizan.ui.measured
import com.zaftech.mizan.workouts.DraftSet
import com.zaftech.mizan.workouts.SetKind
import com.zaftech.mizan.workouts.Tracking
import java.text.NumberFormat
import kotlin.math.roundToInt

/** "45 s", "28:00" or "1:05:00". */
@Composable
fun timeText(seconds: Int): String =
    if (seconds < 60) stringResource(R.string.seconds, seconds) else clockText(seconds)

/** Minutes and seconds, with hours once there are any. */
fun clockText(seconds: Int): String {
    val hours = seconds / 3600
    val rest = "%02d:%02d".format(seconds % 3600 / 60, seconds % 60)
    return if (hours > 0) "$hours:$rest" else rest.removePrefix("0")
}

@Composable
fun distanceText(meters: Double): String =
    if (meters >= 1000) {
        val km = NumberFormat.getNumberInstance().apply { maximumFractionDigits = 2 }.format(meters / 1000)
        stringResource(R.string.km, km)
    } else {
        stringResource(R.string.meters, figure(meters))
    }

@Composable
fun setsText(count: Int): String = pluralStringResource(R.plurals.sets, count, count)

@Composable
fun exercisesText(count: Int): String = pluralStringResource(R.plurals.exercises, count, count)

/** A set as it was done, with its type and effort where those say something. */
@Composable
fun setText(set: WorkoutSet): String {
    val kind = when (set.kind) {
        SetKind.Working -> null
        SetKind.WarmUp -> R.string.set_warm_up
        SetKind.Drop -> R.string.set_drop
        SetKind.Failure -> R.string.set_failure
    }
    val details = listOfNotNull(kind?.let { stringResource(it) }, set.rpe?.let { stringResource(R.string.effort_of, measured(it)) })
    val done = doneText(set)
    return if (details.isEmpty()) done else stringResource(R.string.set_with_details, done, details.joinToString(", ").replaceFirstChar(Char::lowercase))
}

@Composable
private fun doneText(set: WorkoutSet): String {
    val seconds = set.durationSeconds?.takeIf { it > 0 }?.let { timeText(it) }
    val meters = set.distanceMeters?.takeIf { it > 0 }?.let { distanceText(it) }
    val weight = set.weightKg?.takeIf { it > 0 }
    return when {
        meters != null && seconds != null -> stringResource(R.string.distance_in_time, meters, seconds)
        meters != null -> meters
        weight != null -> stringResource(R.string.weight_by_reps, measured(weight), set.reps ?: 0)
        seconds != null -> seconds
        else -> repsText(set.reps ?: 0)
    }
}

/** A set of the workout in progress: what was done, or what is planned. */
@Composable
fun setText(set: DraftSet, tracking: Tracking): String = when (tracking) {
    Tracking.WeightReps -> {
        val weight = set.weightKg?.takeIf { it > 0 }
        val reps = set.reps
        when {
            weight != null && reps != null -> stringResource(R.string.weight_by_reps, measured(weight), reps)
            weight != null -> stringResource(R.string.kg, measured(weight))
            else -> reps?.let { repsText(it) }.orEmpty()
        }
    }
    Tracking.Reps -> set.reps?.let { repsText(it) }.orEmpty()
    Tracking.Time -> set.seconds?.let { timeText(it) }.orEmpty()
    Tracking.Distance -> listOfNotNull(
        set.meters?.takeIf { it > 0 }?.let { distanceText(it) },
        set.seconds?.takeIf { it > 0 }?.let { timeText(it) },
    ).joinToString(" · ")
}

@Composable
fun repsText(count: Int): String = pluralStringResource(R.plurals.reps, count, count)

@Composable
fun setsText(sets: List<WorkoutSet>): String = sets.map { setText(it) }.joinToString(" · ")

@Composable
fun setsDoneText(exercise: WorkoutExercise): String {
    val (done, missed) = exercise.sets.partition { it.completed }
    val left = if (missed.isEmpty()) null else pluralStringResource(R.plurals.sets_not_done, missed.size, missed.size)
    return listOfNotNull(setsText(done).ifEmpty { null }, left).joinToString(" · ")
}

/** "3 exercises · 9 sets · 48 min · 1,240 kg". */
@Composable
fun summaryText(workout: Workout): String = listOfNotNull(
    exercisesText(workout.exercises.size),
    setsText(workout.completedSets),
    workout.durationMinutes?.takeIf { it > 0 }?.let { stringResource(R.string.minutes, it) },
    workout.volumeKg.takeIf { it > 0 }?.let { stringResource(R.string.kg, figure(it)) },
).joinToString(" · ")

@Composable
fun workoutName(name: String?): String = name?.ifBlank { null } ?: stringResource(R.string.workout)

/** "4 × 6 · 60 kg", "3 × 45 s" or "1 × 5 km". */
@Composable
fun planText(exercise: TemplateExercise): String {
    val target = when (exercise.targetType) {
        "Time" -> exercise.targetSeconds?.let { timeText(it) }
        "Distance" -> exercise.targetDistanceMeters?.let { distanceText(it) }
        else -> exercise.repsPerSet?.toString()
    }
    val sets = if (target == null) setsText(exercise.sets) else stringResource(R.string.sets_by_target, exercise.sets, target)
    val weight = exercise.targetWeightKg?.takeIf { it > 0 }?.let { stringResource(R.string.kg, measured(it)) }
    return listOfNotNull(sets, weight).joinToString(" · ")
}

@Composable
fun namesText(template: WorkoutTemplate): String = template.exercises.joinToString(" · ") { it.exerciseName }

/** A value in the unit its measure names. */
@Composable
fun measureText(measure: String, value: Double): String = when (measure) {
    "Reps" -> repsText(value.roundToInt())
    "Distance" -> distanceText(value)
    "Time" -> timeText(value.roundToInt())
    else -> stringResource(R.string.kg, measured(value))
}

@Composable
fun trackingName(tracking: Tracking): String = stringResource(
    when (tracking) {
        Tracking.WeightReps -> R.string.tracking_weight
        Tracking.Reps -> R.string.tracking_reps
        Tracking.Time -> R.string.tracking_time
        Tracking.Distance -> R.string.tracking_distance
    },
)

/** The catalogue's own names, which the API filters by. */
val MuscleGroups = mapOf(
    "Chest" to R.string.chest,
    "Back" to R.string.muscle_back,
    "Shoulders" to R.string.muscle_shoulders,
    "Arms" to R.string.muscle_arms,
    "Legs" to R.string.muscle_legs,
    "Glutes" to R.string.muscle_glutes,
    "Hamstrings" to R.string.muscle_hamstrings,
    "Core" to R.string.muscle_core,
    "Full Body" to R.string.muscle_full_body,
    "Cardio" to R.string.muscle_cardio,
)

@Composable
fun muscleName(group: String): String = MuscleGroups[group]?.let { stringResource(it) } ?: group

@Composable
fun shortDate(date: java.time.LocalDate): String = dateText(date, "dMMMy")
