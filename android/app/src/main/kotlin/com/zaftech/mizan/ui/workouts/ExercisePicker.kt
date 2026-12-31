package com.zaftech.mizan.ui.workouts

import androidx.activity.compose.BackHandler
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardCapitalization
import androidx.compose.ui.unit.dp
import androidx.lifecycle.ViewModel
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import androidx.lifecycle.viewModelScope
import androidx.lifecycle.viewmodel.compose.viewModel
import com.zaftech.mizan.R
import com.zaftech.mizan.api.Exercise
import com.zaftech.mizan.api.IdempotencyKey
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.api.NewExercise
import com.zaftech.mizan.ui.Choices
import com.zaftech.mizan.ui.ErrorNote
import com.zaftech.mizan.ui.IconAction
import com.zaftech.mizan.ui.LinkRow
import com.zaftech.mizan.ui.ListPage
import com.zaftech.mizan.ui.LoadingRows
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.PrimaryButton
import com.zaftech.mizan.ui.SecondaryButton
import com.zaftech.mizan.ui.atEdge
import com.zaftech.mizan.workouts.Tracking
import java.io.IOException
import kotlinx.coroutines.Job
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch

data class PickerState(
    val query: String = "",
    val muscle: String? = null,
    /** Null until the first answer. */
    val results: List<Exercise>? = null,
    val hasMore: Boolean = false,
    /** Set while the person describes an exercise that the catalogue does not have. */
    val new: NewExercise? = null,
    val busy: Boolean = false,
    val error: IOException? = null,
    val picked: Exercise? = null,
)

class ExercisePickerViewModel(private val api: MizanApi) : ViewModel() {
    private val _state = MutableStateFlow(PickerState())
    val state: StateFlow<PickerState> = _state.asStateFlow()

    private var searching: Job? = null
    private var pages = 1
    private val createKey = IdempotencyKey<NewExercise>()

    init {
        search()
    }

    fun setQuery(query: String) {
        _state.update { it.copy(query = query) }
        search(TYPING_MS)
    }

    /** Choosing the same muscle again shows them all. */
    fun setMuscle(muscle: String) {
        _state.update { it.copy(muscle = muscle.takeIf { _ -> it.muscle != muscle }) }
        search()
    }

    fun search(wait: Long = 0) {
        pages = 1
        load(wait)
    }

    fun more() {
        pages++
        load(0)
    }

    private fun load(wait: Long) {
        searching?.cancel()
        searching = viewModelScope.launch {
            delay(wait)
            _state.update { it.copy(error = null) }
            try {
                val (query, muscle, shown) = _state.value
                val page = api.exercises(query.trim(), muscle, pages, PAGE_SIZE)
                _state.update {
                    it.copy(
                        results = (if (pages > 1) shown.orEmpty() + page.items else page.items).distinctBy(Exercise::id),
                        hasMore = pages * PAGE_SIZE < page.totalCount,
                    )
                }
            } catch (e: IOException) {
                _state.update { it.copy(error = e) }
            }
        }
    }

    fun describe() = _state.update {
        it.copy(new = NewExercise(it.query.trim(), Kinds.first(), it.muscle, Equipment.first()), error = null)
    }

    fun change(new: NewExercise?) = _state.update { it.copy(new = new, error = null) }

    fun create() {
        val typed = _state.value.new ?: return
        if (_state.value.busy) return
        val exercise = typed.copy(
            name = typed.name.trim(),
            equipment = typed.equipment.takeIf { it != OTHER_EQUIPMENT },
        )
        _state.update { it.copy(busy = true, error = null) }
        viewModelScope.launch {
            try {
                val id = api.createExercise(exercise, createKey.of(exercise))
                createKey.done()
                val created = Exercise(id, exercise.name, exercise.category, exercise.muscleGroup, exercise.equipment, exercise.tracking())
                _state.update { it.copy(picked = created) }
            } catch (e: IOException) {
                _state.update { it.copy(error = e) }
            } finally {
                _state.update { it.copy(busy = false) }
            }
        }
    }

    private companion object {
        const val PAGE_SIZE = 24
        const val TYPING_MS = 250L
    }
}

/** What the server records for a new exercise, so that its first sets ask for the right thing. */
private fun NewExercise.tracking() = when {
    category == "Cardio" -> Tracking.Distance
    category == "Flexibility" || category == "Balance" -> Tracking.Time
    equipment == "Bodyweight" -> Tracking.Reps
    else -> Tracking.WeightReps
}

// The catalogue's own names.
private const val OTHER_EQUIPMENT = "Other"
private val Kinds = listOf("Strength", "Cardio", "Flexibility", "Balance")
private val Equipment =
    listOf("Bodyweight", "Barbell", "Dumbbell", "Kettlebell", "Cable", "Machine", "Band", OTHER_EQUIPMENT)

@Composable
private fun kindName(kind: String) = stringResource(
    when (kind) {
        "Cardio" -> R.string.muscle_cardio
        "Flexibility" -> R.string.kind_flexibility
        "Balance" -> R.string.kind_balance
        else -> R.string.kind_strength
    },
)

@Composable
private fun equipmentName(equipment: String) = stringResource(
    when (equipment) {
        "Bodyweight" -> R.string.equipment_bodyweight
        "Barbell" -> R.string.equipment_barbell
        "Dumbbell" -> R.string.equipment_dumbbell
        "Kettlebell" -> R.string.equipment_kettlebell
        "Cable" -> R.string.equipment_cable
        "Machine" -> R.string.equipment_machine
        "Band" -> R.string.equipment_band
        else -> R.string.equipment_other
    },
)

/** Finds one exercise, or makes one. It covers the screen that asked for it. */
@Composable
fun ExercisePicker(
    api: MizanApi,
    visit: Int,
    onPick: (Exercise) -> Unit,
    onBack: () -> Unit,
    onShow: (Exercise) -> Unit,
    title: Int = R.string.add_exercise,
) {
    // A new search for every visit.
    val model = viewModel(key = "exercises-$visit") { ExercisePickerViewModel(api) }
    val state by model.state.collectAsStateWithLifecycle()
    LaunchedEffect(state.picked) { state.picked?.let(onPick) }

    val new = state.new
    BackHandler { if (new == null) onBack() else model.change(null) }
    if (new == null) Find(state, model, title, onPick, onShow, onBack) else Create(state, new, model)
}

@Composable
private fun Find(
    state: PickerState,
    model: ExercisePickerViewModel,
    title: Int,
    onPick: (Exercise) -> Unit,
    onShow: (Exercise) -> Unit,
    onBack: () -> Unit,
) {
    ListPage(stringResource(title), onBack) {
        item("search") {
            OutlinedTextField(
                state.query,
                model::setQuery,
                Modifier.fillMaxWidth(),
                label = { Text(stringResource(R.string.search_exercises)) },
                singleLine = true,
                keyboardOptions = KeyboardOptions(imeAction = ImeAction.Search),
            )
            Choices(MuscleGroups.keys.toList(), state.muscle, { muscleName(it) }, model::setMuscle, Modifier.padding(vertical = 8.dp))
        }
        state.error?.let { error -> item("error") { ErrorNote(error, onRetry = { model.search() }) } }
        val results = state.results
        when {
            results == null -> if (state.error == null) item("loading") { LoadingRows() }
            results.isEmpty() -> item("none") { MutedText(stringResource(R.string.no_exercises)) }
            else -> items(results, key = { it.id }) { exercise ->
                val detail = listOfNotNull(exercise.muscleGroup?.let { muscleName(it) }, exercise.equipment?.takeIf { it != "None" })
                Row(horizontalArrangement = Arrangement.spacedBy(12.dp), verticalAlignment = Alignment.CenterVertically) {
                    MuscleThumbnail(exercise.muscleGroup)
                    LinkRow(exercise.name, detail.joinToString(" · "), { onPick(exercise) }, Modifier.weight(1f), opens = false)
                    IconAction(
                        R.drawable.ic_info,
                        stringResource(R.string.exercise_page_of, exercise.name),
                        { onShow(exercise) },
                        Modifier.atEdge(),
                    )
                }
            }
        }
        if (state.hasMore) {
            item("more") { SecondaryButton(stringResource(R.string.more_exercises), model::more, Modifier.padding(top = 12.dp)) }
        }
        item("create") {
            MutedText(stringResource(R.string.exercise_missing), Modifier.padding(top = 24.dp, bottom = 8.dp))
            SecondaryButton(stringResource(R.string.create_exercise), model::describe)
        }
    }
}

@Composable
private fun Create(state: PickerState, new: NewExercise, model: ExercisePickerViewModel) {
    ListPage(
        stringResource(R.string.create_exercise),
        { model.change(null) },
        bottom = {
            PrimaryButton(
                stringResource(R.string.create_and_add),
                model::create,
                Modifier.fillMaxWidth(),
                enabled = new.name.isNotBlank() && !state.busy,
            )
        },
    ) {
        state.error?.let { error -> item("error") { ErrorNote(error) } }
        item("name") {
            OutlinedTextField(
                new.name,
                { model.change(new.copy(name = it.take(100))) },
                Modifier.fillMaxWidth(),
                label = { Text(stringResource(R.string.name)) },
                singleLine = true,
                keyboardOptions = KeyboardOptions(KeyboardCapitalization.Sentences),
            )
        }
        item("kind") {
            Choice(stringResource(R.string.kind), Kinds, new.category, { kindName(it) }) { model.change(new.copy(category = it)) }
        }
        item("muscle") {
            Choice(stringResource(R.string.muscle_group), MuscleGroups.keys.toList(), new.muscleGroup, { muscleName(it) }) {
                model.change(new.copy(muscleGroup = it))
            }
        }
        item("equipment") {
            Choice(stringResource(R.string.equipment), Equipment, new.equipment, { equipmentName(it) }) {
                model.change(new.copy(equipment = it))
            }
        }
    }
}

/** [Choices] under their name. */
@Composable
fun <T> Choice(title: String, options: List<T>, selected: T?, name: @Composable (T) -> String, onSelect: (T) -> Unit) {
    MutedText(title, Modifier.padding(top = 16.dp))
    Choices(options, selected, name, onSelect)
}
