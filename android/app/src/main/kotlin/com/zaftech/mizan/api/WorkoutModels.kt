package com.zaftech.mizan.api

import com.zaftech.mizan.workouts.SetKind
import com.zaftech.mizan.workouts.Tracking
import kotlinx.serialization.Serializable
import java.time.LocalDate

@Serializable
data class WorkoutPage(val items: List<Workout>, val totalCount: Int)

@Serializable
data class Workout(
    val id: String,
    val name: String? = null,
    val workoutDate: String,
    val templateId: String? = null,
    val bodyweightKg: Double? = null,
    val startedAt: String? = null,
    val completedAt: String? = null,
    val durationMinutes: Int? = null,
    val caloriesBurned: Int? = null,
    val notes: String? = null,
    val completedSets: Int = 0,
    val volumeKg: Double = 0.0,
    val exercises: List<WorkoutExercise> = emptyList(),
) {
    val day: LocalDate get() = LocalDate.parse(workoutDate.take(10))
}

@Serializable
data class WorkoutExercise(
    val exerciseId: String,
    val exerciseName: String,
    val category: String,
    val muscleGroup: String? = null,
    val notes: String? = null,
    val supersetWithNext: Boolean = false,
    val tracking: Tracking,
    val sets: List<WorkoutSet> = emptyList(),
)

@Serializable
data class WorkoutSet(
    val reps: Int? = null,
    val weightKg: Double? = null,
    val durationSeconds: Int? = null,
    val distanceMeters: Double? = null,
    val resistanceLevel: Double? = null,
    val inclinePercent: Double? = null,
    val steps: Int? = null,
    val completedAt: String? = null,
    val completed: Boolean,
    val kind: SetKind = SetKind.Working,
    val rpe: Double? = null,
)

/** The body of both logging a workout and changing one. [publish] is read only when logging. */
@Serializable
data class LogWorkout(
    val id: String? = null,
    val name: String,
    val workoutDate: String,
    val templateId: String?,
    val bodyweightKg: Double?,
    val startedAt: String?,
    val completedAt: String?,
    val durationMinutes: Int?,
    val caloriesBurned: Int?,
    val notes: String?,
    val exercises: List<LogExercise>,
    val publish: Boolean? = null,
)

@Serializable
data class LogExercise(
    val exerciseId: String,
    val notes: String?,
    val supersetWithNext: Boolean,
    val sets: List<WorkoutSet>,
)

@Serializable
data class LoggedWorkout(
    val id: String,
    val totalExercises: Int,
    val totalSets: Int,
    val personalRecords: List<PersonalRecord> = emptyList(),
    val unlockedAchievements: List<UnlockedAchievement> = emptyList(),
)

/** [measure] names the unit of [value]: Weight (kg), Reps, Distance (metres) or Time (seconds). */
@Serializable
data class PersonalRecord(
    val exerciseName: String,
    val measure: String,
    val value: Double,
    val previousBest: Double? = null,
)

@Serializable
data class UnlockedAchievement(val name: String)

@Serializable
data class SaveDraft(val payload: String)

/** A session as the server holds it, with the time it was saved there. */
@Serializable
data class SavedDraft(val payload: String, val updatedAt: String)

@Serializable
data class ShareWorkout(val workoutId: String, val caption: String?, val type: String)

@Serializable
data class ExercisePage(val items: List<Exercise>, val totalCount: Int)

@Serializable
data class Exercise(
    val id: String,
    val name: String,
    val category: String,
    val muscleGroup: String? = null,
    val equipment: String? = null,
    val tracking: Tracking,
    /** How it is done. */
    val description: String? = null,
    val videoUrl: String? = null,
)

/** An exercise as one earlier workout had it. */
@Serializable
data class ExerciseSession(
    val workoutId: String,
    val workoutName: String? = null,
    val date: String,
    val notes: String? = null,
    val sets: List<WorkoutSet>,
)

/** The best so far, in the unit that [measure] names, as in [PersonalRecord]. */
@Serializable
data class ExerciseRecord(val measure: String, val value: Double, val date: String)

/** What to look at while doing an exercise again. [last] has one entry for each time the last workout had it. */
@Serializable
data class ExercisePerformance(
    val exerciseId: String,
    val last: List<ExerciseSession> = emptyList(),
    val records: List<ExerciseRecord> = emptyList(),
)

@Serializable
data class ExerciseHistory(
    val exercise: Exercise,
    val records: List<ExerciseRecord> = emptyList(),
    val estimatedOneRepMax: ExerciseRecord? = null,
    /** Oldest first. */
    val points: List<ExercisePoint> = emptyList(),
    /** Newest first. */
    val sessions: ExerciseSessionPage,
)

@Serializable
data class ExerciseSessionPage(val items: List<ExerciseSession>, val totalCount: Int)

@Serializable
data class NewExercise(
    val name: String,
    val category: String,
    val muscleGroup: String?,
    val equipment: String?,
)

@Serializable
data class CreatedId(val id: String)

@Serializable
data class WorkoutTemplate(
    val id: String,
    val name: String,
    val programName: String? = null,
    val sessionOrder: Int = 0,
    val notes: String? = null,
    val sortOrder: Int = 0,
    val isBuiltIn: Boolean = false,
    val isNext: Boolean = false,
    val lastLoggedOn: String? = null,
    val exercises: List<TemplateExercise> = emptyList(),
)

@Serializable
data class TemplateExercise(
    val exerciseId: String,
    val exerciseName: String,
    val muscleGroup: String? = null,
    val tracking: Tracking,
    val sets: Int,
    val repsPerSet: Int? = null,
    val targetWeightKg: Double? = null,
    val targetType: String,
    val targetSeconds: Int? = null,
    val targetDistanceMeters: Double? = null,
    val restSecondsMin: Int? = null,
    val restSecondsMax: Int? = null,
    val restSecondsFailure: Int? = null,
    val supersetWithNext: Boolean = false,
    val notes: String? = null,
    val progressionType: String = "None",
    val progressionStrategy: String? = null,
    val progressionAmountKg: Double? = null,
)

@Serializable
data class SaveTemplate(
    val id: String?,
    val name: String,
    val programName: String?,
    val sessionOrder: Int,
    val notes: String?,
    val sortOrder: Int,
    val exercises: List<SaveTemplateExercise>,
)

@Serializable
data class SaveTemplateExercise(
    val exerciseId: String,
    val sortOrder: Int,
    val sets: Int,
    val repsPerSet: Int?,
    val targetWeightKg: Double?,
    val restSecondsMin: Int?,
    val restSecondsMax: Int?,
    val restSecondsFailure: Int?,
    val supersetWithNext: Boolean,
    val notes: String?,
    val progressionType: String,
    val progressionStrategy: String,
    val progressionAmountKg: Double?,
    val targetType: String,
    val targetSeconds: Int?,
    val targetDistanceMeters: Double?,
)

/** What to do in the next session of a template, with the server's weights. */
@Serializable
data class NextSession(
    val templateId: String,
    val name: String,
    val exercises: List<NextExercise>,
    val weightNote: String? = null,
)

@Serializable
data class NextExercise(
    val exerciseId: String,
    val name: String,
    val category: String,
    val muscleGroup: String? = null,
    val notes: String? = null,
    val supersetWithNext: Boolean = false,
    val restSecondsMin: Int? = null,
    val restSecondsMax: Int? = null,
    val tracking: Tracking,
    val sets: List<PlannedSet>,
)

@Serializable
data class PlannedSet(
    val targetReps: Int? = null,
    val weightKg: Double? = null,
    val targetSeconds: Int? = null,
    val targetDistanceMeters: Double? = null,
)

@Serializable
data class WorkoutStats(
    val workoutsPerWeek: Double,
    val setsPerWeek: Double,
    val averageSessionMinutes: Double,
    val totalVolumeKg: Double,
    val personalRecordCount: Int,
    val heaviestLift: HeaviestLift? = null,
    val perExercise: List<ExerciseStats> = emptyList(),
    val perMuscleGroup: List<MuscleSets> = emptyList(),
)

@Serializable
data class HeaviestLift(val name: String, val weightKg: Double, val date: String)

@Serializable
data class ExerciseStats(val exerciseId: String, val name: String, val points: List<ExercisePoint>)

/** [best] is in the unit that [measure] names, as in [PersonalRecord]. */
@Serializable
data class ExercisePoint(val date: String, val measure: String, val best: Double, val isPersonalRecord: Boolean = false)

@Serializable
data class MuscleSets(val muscleGroup: String, val sets: Int, val setsPerWeek: Double)
