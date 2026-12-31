package com.zaftech.mizan.workouts

import com.zaftech.mizan.api.ExercisePerformance
import com.zaftech.mizan.api.ExerciseRecord

/** The measure that a set of this exercise sets a record in, by the API's name, and its value. */
private fun DraftExercise.measured(set: DraftSet): Pair<String, Double>? = when (tracking) {
    Tracking.WeightReps -> set.weightKg?.takeIf { it > 0 }?.let { "Weight" to it } ?: ("Reps" to (set.reps ?: 0).toDouble())
    Tracking.Reps -> "Reps" to (set.reps ?: 0).toDouble()
    Tracking.Time -> set.seconds?.let { "Time" to it.toDouble() }
    Tracking.Distance -> set.meters?.let { "Distance" to it }
}

/** The one of [records] that this exercise is out to beat. */
fun DraftExercise.recordToBeat(records: List<ExerciseRecord>): ExerciseRecord? {
    val measure = sets.firstOrNull { !it.isWarmUp }?.let { measured(it) }?.first
    return records.firstOrNull { it.measure == measure }
}

/** The best set done today if it beats [record]. The server says so for good once the workout is logged. */
fun DraftExercise.newRecord(record: ExerciseRecord): Double? = sets
    .filter { it.isDone && !it.isWarmUp }
    .mapNotNull { set -> measured(set)?.takeIf { it.first == record.measure }?.second }
    .maxOrNull()
    ?.takeIf { it > record.value }

/** Last time's sets for each exercise here. One that is here twice looks at its own turn of last time. */
fun WorkoutDraft.lastTime(performance: Map<String, ExercisePerformance>) = buildMap {
    val turns = mutableMapOf<String, Int>()
    for (exercise in exercises) {
        val turn = turns.merge(exercise.exerciseId, 1, Int::plus)!! - 1
        performance[exercise.exerciseId]?.last?.getOrNull(turn)?.let { put(exercise.uid, it) }
    }
}
