package com.zaftech.mizan.ui.workouts

import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewModelScope
import com.zaftech.mizan.api.Exercise
import com.zaftech.mizan.api.IdempotencyKey
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.api.SaveTemplate
import com.zaftech.mizan.api.SaveTemplateExercise
import com.zaftech.mizan.api.TemplateExercise
import com.zaftech.mizan.api.Workout
import com.zaftech.mizan.api.WorkoutTemplate
import com.zaftech.mizan.workouts.Tracking
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch
import java.io.IOException
import java.util.UUID

/** What a planned set aims at. The names are the API's. */
enum class Target { Reps, Time, Distance }

/** How the weight grows once every set was done. The names are the API's. */
enum class Progression { None, IncreaseAllEvenly, IncreaseLowestSet }

data class TemplateRow(
    val exerciseId: String,
    val name: String,
    val tracking: Tracking,
    val target: Target,
    val sets: Int? = 3,
    val reps: Int? = null,
    val seconds: Int? = null,
    val meters: Double? = null,
    val weightKg: Double? = null,
    val restMin: Int? = null,
    val restMax: Int? = null,
    val progression: Progression = Progression.None,
    val stepKg: Double? = null,
    val supersetWithNext: Boolean = false,
    val notes: String = "",
    val uid: String = UUID.randomUUID().toString(),
) {
    val canProgress get() = target == Target.Reps && tracking == Tracking.WeightReps
}

data class TemplateForm(
    val name: String = "",
    val program: String = "",
    val order: Int? = null,
    val notes: String = "",
    val rows: List<TemplateRow> = emptyList(),
) {
    fun change(uid: String, edit: (TemplateRow) -> TemplateRow) = copy(rows = rows.map { if (it.uid == uid) edit(it) else it })

    fun move(uid: String, by: Int): TemplateForm {
        val from = rows.indexOfFirst { it.uid == uid }
        val to = from + by
        if (from < 0 || to !in rows.indices) return this
        return copy(rows = rows.toMutableList().apply { add(to, removeAt(from)) })
    }
}

data class TemplateEditorState(
    /** Null until what it starts from has loaded. */
    val form: TemplateForm? = null,
    val changed: Boolean = false,
    val busy: Boolean = true,
    val error: IOException? = null,
    val saved: Boolean = false,
) {
    val canSave get() = form != null && !busy && form.name.isNotBlank() && form.rows.isNotEmpty()
}

/** Changes [templateId], or makes a new template, from the workout [workoutId] when there is one. */
class TemplateEditorViewModel(
    private val api: MizanApi,
    private val templateId: String?,
    private val workoutId: String?,
    private val workoutName: String,
) : ViewModel() {
    private val _state = MutableStateFlow(TemplateEditorState())
    val state: StateFlow<TemplateEditorState> = _state.asStateFlow()

    private val key = IdempotencyKey<SaveTemplate>()
    private var sortOrder = 0

    init {
        load()
    }

    fun load() = work {
        val form = when {
            templateId != null -> {
                val template = api.workoutTemplates().firstOrNull { it.id == templateId }
                sortOrder = template?.sortOrder ?: 0
                template?.toForm()
            }
            workoutId != null -> api.workout(workoutId).toForm(workoutName)
            else -> null
        }
        _state.update { it.copy(form = form ?: TemplateForm()) }
    }

    fun change(edit: (TemplateForm) -> TemplateForm) = _state.update { state ->
        state.copy(form = state.form?.let(edit), changed = true)
    }

    fun save() {
        if (!_state.value.canSave) return
        val body = _state.value.form?.toSave(templateId, sortOrder) ?: return
        work {
            if (templateId != null) {
                api.changeTemplate(templateId, body)
            } else {
                api.createTemplate(body, key.of(body))
                key.done()
            }
            _state.update { it.copy(saved = true) }
        }
    }

    private fun work(task: suspend () -> Unit) {
        _state.update { it.copy(busy = true, error = null) }
        viewModelScope.launch {
            try {
                task()
            } catch (e: IOException) {
                _state.update { it.copy(error = e) }
            } finally {
                _state.update { it.copy(busy = false) }
            }
        }
    }
}

private inline fun <reified T : Enum<T>> named(name: String?, other: T): T = enumValues<T>().firstOrNull { it.name == name } ?: other

private val Tracking.target get() = when (this) {
    Tracking.WeightReps, Tracking.Reps -> Target.Reps
    Tracking.Time -> Target.Time
    Tracking.Distance -> Target.Distance
}

fun Exercise.toRow() = TemplateRow(
    exerciseId = id,
    name = name,
    tracking = tracking,
    target = tracking.target,
    sets = if (tracking == Tracking.Distance) 1 else 3,
    reps = 10.takeIf { tracking.target == Target.Reps },
    seconds = 30.takeIf { tracking == Tracking.Time },
    meters = 5000.0.takeIf { tracking == Tracking.Distance },
    restMin = 60.takeIf { tracking != Tracking.Distance },
    restMax = 90.takeIf { tracking != Tracking.Distance },
)

private fun WorkoutTemplate.toForm() = TemplateForm(
    name, programName.orEmpty(), sessionOrder.takeIf { it > 0 }, notes.orEmpty(), exercises.map(TemplateExercise::toRow),
)

private fun TemplateExercise.toRow() = TemplateRow(
    exerciseId = exerciseId,
    name = exerciseName,
    tracking = tracking,
    target = named(targetType, Target.Reps),
    sets = sets,
    reps = repsPerSet,
    seconds = targetSeconds,
    meters = targetDistanceMeters,
    weightKg = targetWeightKg,
    restMin = restSecondsMin,
    restMax = restSecondsMax,
    progression = named(progressionType, Progression.None),
    stepKg = progressionAmountKg,
    supersetWithNext = supersetWithNext,
    notes = notes.orEmpty(),
)

private fun Workout.toForm(unnamed: String) = TemplateForm(
    name = name?.ifBlank { null } ?: unnamed,
    rows = exercises.filter { it.sets.isNotEmpty() }.map { exercise ->
        val first = exercise.sets.first()
        TemplateRow(
            exerciseId = exercise.exerciseId,
            name = exercise.exerciseName,
            tracking = exercise.tracking,
            target = exercise.tracking.target,
            sets = exercise.sets.size,
            reps = first.reps,
            seconds = first.durationSeconds,
            meters = first.distanceMeters,
            weightKg = first.weightKg,
            restMin = 60,
            restMax = 120,
            supersetWithNext = exercise.supersetWithNext,
            notes = exercise.notes.orEmpty(),
        )
    },
)

/** What is sent. A row carries only what its target reads. */
private fun TemplateForm.toSave(id: String?, sortOrder: Int): SaveTemplate {
    val program = program.trim().ifEmpty { null }
    return SaveTemplate(
        id = id,
        name = name.trim(),
        programName = program,
        // Only a session of a program has a place in it.
        sessionOrder = if (program == null) 0 else order ?: 0,
        notes = notes.trim().ifEmpty { null },
        sortOrder = sortOrder,
        exercises = rows.mapIndexed { index, row ->
            val progression = if (row.canProgress) row.progression else Progression.None
            SaveTemplateExercise(
                exerciseId = row.exerciseId,
                sortOrder = index,
                sets = (row.sets ?: 1).coerceAtLeast(1),
                repsPerSet = row.reps.takeIf { row.target == Target.Reps },
                targetWeightKg = row.weightKg.takeIf { row.tracking == Tracking.WeightReps },
                restSecondsMin = row.restMax?.let { minOf(row.restMin ?: it, it) },
                restSecondsMax = row.restMax,
                restSecondsFailure = null,
                supersetWithNext = row.supersetWithNext && index < rows.lastIndex,
                notes = row.notes.trim().ifEmpty { null },
                progressionType = progression.name,
                progressionStrategy = "all",
                progressionAmountKg = if (progression == Progression.None) null else row.stepKg ?: DEFAULT_STEP_KG,
                targetType = row.target.name,
                targetSeconds = row.seconds.takeIf { row.target == Target.Time },
                targetDistanceMeters = row.meters.takeIf { row.target == Target.Distance },
            )
        },
    )
}

const val DEFAULT_STEP_KG = 2.5
