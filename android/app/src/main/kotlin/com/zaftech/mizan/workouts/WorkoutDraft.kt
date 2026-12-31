package com.zaftech.mizan.workouts

import com.zaftech.mizan.api.Exercise
import com.zaftech.mizan.api.LogExercise
import com.zaftech.mizan.api.LogWorkout
import com.zaftech.mizan.api.MizanJson
import com.zaftech.mizan.api.NextSession
import com.zaftech.mizan.api.Workout
import com.zaftech.mizan.api.WorkoutSet
import com.zaftech.mizan.api.WorkoutTemplate
import kotlinx.serialization.EncodeDefault
import kotlinx.serialization.ExperimentalSerializationApi
import kotlinx.serialization.KSerializer
import kotlinx.serialization.Serializable
import kotlinx.serialization.descriptors.PrimitiveKind
import kotlinx.serialization.descriptors.PrimitiveSerialDescriptor
import kotlinx.serialization.encoding.Decoder
import kotlinx.serialization.encoding.Encoder
import java.time.Instant
import java.time.LocalDate
import java.util.UUID
import kotlin.math.roundToInt

// The session in progress. Another phone, an older version of this app or an agent can go on with it, so a
// name keeps its meaning and a new field is optional.

/** What a set of an exercise records. */
@Serializable
enum class Tracking { WeightReps, Reps, Time, Distance }

/** What a set was for. A warm-up counts in no record, volume or progression. */
@Serializable
enum class SetKind { Working, WarmUp, Drop, Failure }

val Tracking.isTimed get() = this == Tracking.Time || this == Tracking.Distance

/** A count. The website's numbers have no integer type, so one may arrive as 8.0. */
typealias Count = @Serializable(CountSerializer::class) Int

object CountSerializer : KSerializer<Int> {
    override val descriptor = PrimitiveSerialDescriptor("Count", PrimitiveKind.INT)
    override fun serialize(encoder: Encoder, value: Int) = encoder.encodeInt(value)
    override fun deserialize(decoder: Decoder): Int = decoder.decodeDouble().roundToInt()
}

@Serializable
data class DraftSet(
    val uid: String = newId(),
    val targetReps: Count? = null,
    val repsCompleted: Count? = null,
    /** Missing until it is known: a planned lift with no history has no weight. */
    val weightKg: Double? = null,
    val targetSeconds: Count? = null,
    val durationSeconds: Count? = null,
    val targetDistanceMeters: Double? = null,
    val distanceMeters: Double? = null,
    val completedAt: String? = null,
    val kind: SetKind = SetKind.Working,
    /** How hard it was, from 1 to 10 in half steps. */
    val rpe: Double? = null,
    // Kept for a workout that is being changed; no screen shows them.
    val resistanceLevel: Double? = null,
    val inclinePercent: Double? = null,
    val steps: Count? = null,
) {
    val isDone get() = completedAt != null
    val isWarmUp get() = kind == SetKind.WarmUp
    val reps get() = repsCompleted ?: targetReps
    val seconds get() = durationSeconds ?: targetSeconds
    val meters get() = distanceMeters ?: targetDistanceMeters
}

@OptIn(ExperimentalSerializationApi::class)
@Serializable
data class DraftExercise(
    val uid: String,
    val exerciseId: String,
    val name: String,
    val category: String,
    val muscleGroup: String? = null,
    /** An older draft has none, so the category decides. */
    @EncodeDefault val tracking: Tracking = if (category == "Cardio") Tracking.Distance else Tracking.WeightReps,
    val notes: String? = null,
    @EncodeDefault val supersetWithNext: Boolean = false,
    val restSecondsMin: Count? = null,
    val restSecondsMax: Count? = null,
    /** The empty bar that the plates go on. */
    val barKg: Double? = null,
    val sets: List<DraftSet>,
)

@Serializable
data class RestTimer(val startedAt: String, val seconds: Count) {
    val endsAt: Instant get() = Instant.parse(startedAt).plusSeconds(seconds.toLong())
}

@Serializable
data class WorkoutDraft(
    val name: String,
    val workoutDate: String,
    val templateId: String? = null,
    /** Set while a workout that was already logged is being changed. */
    val workoutId: String? = null,
    val bodyweightKg: Double? = null,
    val startedAt: String,
    val exercises: List<DraftExercise>,
    val restTimer: RestTimer? = null,
    // What a logged workout holds that no screen changes, kept so that saving it does not lose them.
    val completedAt: String? = null,
    val durationMinutes: Count? = null,
    val caloriesBurned: Count? = null,
    val notes: String? = null,
) {
    val date: LocalDate get() = LocalDate.parse(workoutDate.take(10))
    val isEdit get() = workoutId != null
    val setCount get() = exercises.sumOf { it.sets.size }
    val doneCount get() = exercises.sumOf { exercise -> exercise.sets.count { it.isDone } }
}

/** The draft in a saved session. Null for anything that is not one. */
fun parseDraft(payload: String): WorkoutDraft? = try {
    MizanJson.decodeFromString<WorkoutDraft>(payload).also {
        val _ = Instant.parse(it.startedAt)
        val _ = it.date
        val _ = it.restTimer?.endsAt
    }
} catch (_: IllegalArgumentException) {
    null
} catch (_: java.time.DateTimeException) {
    null
}

private fun newId() = UUID.randomUUID().toString()

fun emptyDraft(now: Instant = Instant.now(), today: LocalDate = LocalDate.now()) =
    WorkoutDraft(name = "", workoutDate = today.toString(), startedAt = now.toString(), exercises = emptyList())

fun NextSession.toDraft() = emptyDraft().copy(
    name = name,
    templateId = templateId,
    exercises = exercises.map { exercise ->
        DraftExercise(
            uid = newId(),
            exerciseId = exercise.exerciseId,
            name = exercise.name,
            category = exercise.category,
            muscleGroup = exercise.muscleGroup,
            tracking = exercise.tracking,
            notes = exercise.notes,
            supersetWithNext = exercise.supersetWithNext,
            restSecondsMin = exercise.restSecondsMin,
            restSecondsMax = exercise.restSecondsMax,
            sets = exercise.sets.map {
                DraftSet(
                    targetReps = it.targetReps,
                    weightKg = it.weightKg,
                    targetSeconds = it.targetSeconds,
                    targetDistanceMeters = it.targetDistanceMeters,
                )
            },
        )
    },
)

/**
 * The same workout again: what was done becomes the target. The template stays, so that its progression
 * counts, and so do its rests, where [template] has the exercise.
 */
fun Workout.repeated(template: WorkoutTemplate?) = emptyDraft().copy(
    name = name.orEmpty(),
    templateId = templateId,
    exercises = exercises.map { exercise ->
        val planned = template?.exercises?.firstOrNull { it.exerciseId == exercise.exerciseId }
        exercise.toDraft(planned?.restSecondsMin, planned?.restSecondsMax) { set ->
            DraftSet(
                targetReps = set.reps,
                weightKg = set.weightKg ?: 0.0,
                targetSeconds = set.durationSeconds,
                targetDistanceMeters = set.distanceMeters,
                kind = set.kind,
            )
        }
    },
)

/** The logged workout itself, to change it. */
fun Workout.edited(now: Instant = Instant.now()) = WorkoutDraft(
    name = name.orEmpty(),
    workoutDate = day.toString(),
    templateId = templateId,
    workoutId = id,
    bodyweightKg = bodyweightKg,
    startedAt = startedAt ?: now.toString(),
    completedAt = completedAt,
    durationMinutes = durationMinutes,
    caloriesBurned = caloriesBurned,
    notes = notes,
    exercises = exercises.map { exercise ->
        exercise.toDraft(null, null) { set ->
            DraftSet(
                targetReps = set.reps,
                repsCompleted = set.reps.takeIf { set.completed },
                weightKg = set.weightKg,
                targetSeconds = set.durationSeconds,
                durationSeconds = set.durationSeconds,
                targetDistanceMeters = set.distanceMeters,
                distanceMeters = set.distanceMeters,
                completedAt = if (set.completed) set.completedAt ?: now.toString() else null,
                kind = set.kind,
                rpe = set.rpe,
                resistanceLevel = set.resistanceLevel,
                inclinePercent = set.inclinePercent,
                steps = set.steps,
            )
        }
    },
)

private fun com.zaftech.mizan.api.WorkoutExercise.toDraft(restMin: Int?, restMax: Int?, set: (WorkoutSet) -> DraftSet) =
    DraftExercise(
        uid = newId(),
        exerciseId = exerciseId,
        name = exerciseName,
        category = category,
        muscleGroup = muscleGroup,
        tracking = tracking,
        notes = notes,
        supersetWithNext = supersetWithNext,
        restSecondsMin = restMin ?: 60,
        restSecondsMax = restMax ?: 120,
        sets = sets.map(set),
    )

private fun Exercise.toDraft() = DraftExercise(
    uid = newId(),
    exerciseId = id,
    name = name,
    category = category,
    muscleGroup = muscleGroup,
    tracking = tracking,
    restSecondsMin = 60.takeIf { tracking != Tracking.Distance },
    restSecondsMax = 90.takeIf { tracking != Tracking.Distance },
    sets = when (tracking) {
        Tracking.WeightReps -> List(3) { DraftSet(targetReps = 10, weightKg = 0.0) }
        Tracking.Reps -> List(3) { DraftSet(targetReps = 10) }
        Tracking.Time -> List(3) { DraftSet(targetSeconds = 30) }
        Tracking.Distance -> listOf(DraftSet(targetSeconds = 1800))
    },
)

fun WorkoutDraft.add(exercise: Exercise) = copy(exercises = exercises + exercise.toDraft())

fun WorkoutDraft.removeExercise(uid: String) = copy(exercises = exercises.filter { it.uid != uid })

/** Moves an exercise by [places] among the others. */
fun WorkoutDraft.moveExercise(uid: String, places: Int): WorkoutDraft {
    val from = exercises.indexOfFirst { it.uid == uid }
    if (from < 0) return this
    val rest = exercises.toMutableList()
    val moved = rest.removeAt(from)
    rest.add((from + places).coerceIn(0, rest.size), moved)
    return copy(exercises = rest)
}

/**
 * Puts [exercise] in the place of another, as when a machine is taken: as many sets, the same rest. What was
 * already done of the other stays before it.
 */
fun WorkoutDraft.swapExercise(uid: String, exercise: Exercise) = copy(
    exercises = exercises.flatMap { old ->
        if (old.uid != uid) return@flatMap listOf(old)
        val new = exercise.toDraft()
        val (done, left) = old.sets.partition { it.isDone }
        val swapped = new.copy(
            supersetWithNext = old.supersetWithNext,
            restSecondsMin = old.restSecondsMin ?: new.restSecondsMin,
            restSecondsMax = old.restSecondsMax ?: new.restSecondsMax,
            sets = left.map { new.sets.first().copy(uid = newId(), kind = it.kind) }.ifEmpty { new.sets },
        )
        if (done.isEmpty()) listOf(swapped) else listOf(old.copy(sets = done, supersetWithNext = false), swapped)
    },
)

fun WorkoutDraft.changeExercise(uid: String, change: (DraftExercise) -> DraftExercise) =
    copy(exercises = exercises.map { if (it.uid == uid) change(it) else it })

fun WorkoutDraft.changeSet(exerciseUid: String, setUid: String, change: (DraftSet) -> DraftSet) =
    changeExercise(exerciseUid) { it.changeSet(setUid, change) }

/**
 * A new weight also goes to the later sets that are not done and had the same one, so that it is typed once.
 * A warm-up's does not go to the sets after it.
 */
private fun DraftExercise.changeSet(uid: String, change: (DraftSet) -> DraftSet): DraftExercise {
    val index = sets.indexOfFirst { it.uid == uid }
    if (index < 0) return this
    val before = sets[index]
    val after = change(before)
    return copy(
        sets = sets.mapIndexed { at, set ->
            when {
                at == index -> after
                at > index && !set.isDone && set.isWarmUp == before.isWarmUp && set.weightKg == before.weightKg -> set.copy(weightKg = after.weightKg)
                else -> set
            }
        },
    )
}

/** One more set like the last. */
fun DraftExercise.addSet(): DraftExercise {
    val last = sets.lastOrNull { !it.isWarmUp }
    val next = DraftSet(
        targetReps = last?.targetReps,
        weightKg = if (last == null) 0.0 else last.weightKg,
        targetSeconds = last?.targetSeconds,
        targetDistanceMeters = last?.targetDistanceMeters,
    )
    return copy(sets = sets + next)
}

/** A warm-up before the first set that counts. Its weight is for the person to say. */
fun DraftExercise.addWarmUp(): DraftExercise {
    val before = sets.indexOfFirst { !it.isWarmUp }.takeIf { it >= 0 } ?: sets.size
    val like = sets.getOrNull(before)
    val warmUp = DraftSet(
        targetReps = like?.targetReps,
        targetSeconds = like?.targetSeconds,
        targetDistanceMeters = like?.targetDistanceMeters,
        kind = SetKind.WarmUp,
    )
    return copy(sets = sets.take(before) + warmUp + sets.drop(before))
}

fun DraftExercise.removeSet(uid: String) = copy(sets = sets.filter { it.uid != uid })

/** The rest after each set. Nothing or 0 starts none. */
fun DraftExercise.rest(seconds: Int?) =
    copy(restSecondsMax = seconds ?: 0, restSecondsMin = restSecondsMin?.coerceAtMost(seconds ?: 0))

/** The set to do now: the first that is not done, or the last. */
val DraftExercise.currentSet get() = sets.firstOrNull { !it.isDone } ?: sets.lastOrNull()

/** Puts the current set's weight on the others that are not done. */
fun DraftExercise.spreadWeight(): DraftExercise {
    val current = currentSet ?: return this
    return copy(sets = sets.map { if (it.isDone || it.isWarmUp != current.isWarmUp) it else it.copy(weightKg = current.weightKg) })
}

private fun DraftSet.done(tracking: Tracking, now: Instant) = when (tracking) {
    Tracking.Time -> copy(durationSeconds = seconds ?: 0)
    Tracking.Distance -> copy(distanceMeters = meters, durationSeconds = seconds)
    Tracking.WeightReps, Tracking.Reps -> copy(repsCompleted = reps ?: 0)
}.copy(completedAt = now.toString())

/**
 * Marks a set done, or not done after all. Finishing one starts the rest, except in a superset: its
 * partner comes straight after.
 */
fun WorkoutDraft.toggleSet(exerciseUid: String, setUid: String, now: Instant = Instant.now()): WorkoutDraft {
    val exercise = exercises.firstOrNull { it.uid == exerciseUid } ?: return this
    val set = exercise.sets.firstOrNull { it.uid == setUid } ?: return this
    if (set.isDone) return changeSet(exerciseUid, setUid) { it.copy(completedAt = null) }
    val rest = exercise.restSecondsMax ?: 0
    return changeSet(exerciseUid, setUid) { it.done(exercise.tracking, now) }.copy(
        restTimer = when {
            // Someone who changes an earlier workout is not resting.
            exercise.supersetWithNext || isEdit -> null
            rest > 0 -> RestTimer(now.toString(), rest)
            else -> restTimer
        },
    )
}

/** The other exercise of a superset that comes after a set of this one, while it has sets left. */
fun WorkoutDraft.partnerAfter(exerciseUid: String): DraftExercise? {
    val at = exercises.indexOfFirst { it.uid == exerciseUid }
    if (at < 0) return null
    var first = at
    while (first > 0 && exercises[first - 1].supersetWithNext) first--
    var last = at
    while (last < exercises.lastIndex && exercises[last].supersetWithNext) last++
    val after = exercises.subList(at + 1, last + 1) + exercises.subList(first, at)
    return after.firstOrNull { exercise -> exercise.sets.any { !it.isDone } }
}

/** What comes after the set that was done last: more of the same exercise, or the next one with sets left. */
val WorkoutDraft.nextExercise: DraftExercise?
    get() {
        val at = exercises.indices.maxByOrNull { index -> exercises[index].sets.mapNotNull { it.completedAt }.maxOrNull().orEmpty() } ?: return null
        return (exercises.drop(at) + exercises.take(at)).firstOrNull { exercise -> exercise.sets.any { !it.isDone } }
    }

fun WorkoutDraft.finishSets(now: Instant = Instant.now()) = copy(
    restTimer = null,
    exercises = exercises.map { exercise ->
        exercise.copy(sets = exercise.sets.map { if (it.isDone) it else it.done(exercise.tracking, now) })
    },
)

/** Only the sets that were done, and the exercises that have one. */
fun WorkoutDraft.onlyDone() = copy(
    exercises = exercises
        .map { exercise -> exercise.copy(sets = exercise.sets.filter(DraftSet::isDone)) }
        .filter { it.sets.isNotEmpty() },
)

/** What is sent. A set carries only what its exercise records. */
fun WorkoutDraft.toLog(unnamed: String, now: Instant = Instant.now()) = LogWorkout(
    id = workoutId,
    name = name.trim().ifEmpty { unnamed },
    workoutDate = workoutDate,
    templateId = templateId,
    bodyweightKg = bodyweightKg,
    startedAt = startedAt,
    completedAt = if (isEdit) completedAt else now.toString(),
    durationMinutes = durationMinutes,
    caloriesBurned = caloriesBurned,
    notes = notes,
    // The person decides about sharing on the next screen.
    publish = if (isEdit) null else false,
    exercises = exercises.filter { it.sets.isNotEmpty() }.map { exercise ->
        LogExercise(
            exercise.exerciseId,
            exercise.notes?.trim()?.ifEmpty { null },
            exercise.supersetWithNext,
            exercise.sets.map { set ->
                val tracking = exercise.tracking
                WorkoutSet(
                    reps = set.reps.takeIf { !tracking.isTimed },
                    weightKg = set.weightKg.takeIf { tracking == Tracking.WeightReps },
                    durationSeconds = set.seconds.takeIf { tracking.isTimed },
                    distanceMeters = set.meters.takeIf { tracking == Tracking.Distance },
                    resistanceLevel = set.resistanceLevel,
                    inclinePercent = set.inclinePercent,
                    steps = set.steps,
                    completedAt = set.completedAt,
                    completed = set.isDone,
                    kind = set.kind,
                    rpe = set.rpe.takeIf { set.isDone },
                )
            },
        )
    },
)
