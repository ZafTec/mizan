package com.zaftech.mizan.ui.goal

import androidx.annotation.StringRes
import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewModelScope
import com.zaftech.mizan.R
import com.zaftech.mizan.api.CheckIn
import com.zaftech.mizan.api.EstimateInput
import com.zaftech.mizan.api.Goal
import com.zaftech.mizan.api.IdempotencyKey
import com.zaftech.mizan.api.MacroSplit
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.api.SetGoal
import com.zaftech.mizan.ui.typed
import com.zaftech.mizan.ui.typedAmount
import kotlinx.coroutines.async
import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.collectLatest
import kotlinx.coroutines.flow.distinctUntilChanged
import kotlinx.coroutines.flow.map
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch
import java.io.IOException
import java.time.LocalDate
import kotlin.math.roundToInt

/** [wire] is Mizan's name for it. */
enum class GoalType(val wire: String, @param:StringRes val label: Int) {
    General("general", R.string.goal_general),
    WeightLoss("weight_loss", R.string.goal_weight_loss),
    MuscleGain("muscle_gain", R.string.goal_muscle_gain),
    Maintenance("maintenance", R.string.goal_maintenance),
}

/** [bounds] are those Mizan accepts, so that a slip shows beside the field and not after saving. */
enum class GoalField(val of: (Goal) -> Double?, val bounds: ClosedFloatingPointRange<Double>? = null) {
    Calories(Goal::targetCalories),
    Protein(Goal::targetProteinGrams),
    Carbs(Goal::targetCarbsGrams),
    Fat(Goal::targetFatGrams),
    Fiber(Goal::targetFiberGrams),
    ProteinShare(Goal::targetProteinCalorieRatio, 1.0..100.0),
    Weight(Goal::targetWeight),
    BodyFat(Goal::targetBodyFatPercentage, 1.0..60.0),
    MuscleMass(Goal::targetMuscleMassKg, 1.0..200.0),
}

enum class Sex(val wire: String, @param:StringRes val label: Int) {
    Male("male", R.string.male),
    Female("female", R.string.female),
}

enum class Activity(val wire: String, @param:StringRes val label: Int, @param:StringRes val detail: Int) {
    Sedentary("sedentary", R.string.activity_sedentary, R.string.activity_sedentary_detail),
    Light("light", R.string.activity_light, R.string.activity_light_detail),
    Moderate("moderate", R.string.activity_moderate, R.string.activity_moderate_detail),
    Active("active", R.string.activity_active, R.string.activity_active_detail),
    Extra("extra", R.string.activity_extra, R.string.activity_extra_detail),
}

private val MACROS = listOf(GoalField.Protein, GoalField.Carbs, GoalField.Fat)

/** The targets as typed; a field left alone has no entry. */
data class GoalForm(
    val type: GoalType = GoalType.General,
    val amounts: Map<GoalField, String> = emptyMap(),
    val pounds: Boolean = false,
    val date: LocalDate? = null,
) {
    fun amount(field: GoalField): Double? = amounts[field]?.let(::typedAmount)

    val calories: Int? get() = amount(GoalField.Calories)?.roundToInt()?.takeIf { it > 0 }

    /** Text that Mizan would not take stops the save, so a slip is never dropped without a word. */
    fun isWrong(field: GoalField): Boolean {
        if (amounts[field].isNullOrBlank()) return false
        val amount = if (field == GoalField.Calories) calories?.toDouble() else amount(field)
        return amount == null || field.bounds?.contains(amount) == false
    }

    /** There is something to share the calories between. */
    val hasSplit get() = calories != null && MACROS.any { amount(it) != null }

    val isValid get() = calories != null && GoalField.entries.none(::isWrong)
}

/** What the estimator asks. It leaves the phone for the estimate only, and nothing keeps it. */
data class EstimateForm(
    val sex: Sex? = null,
    val age: String = "",
    val weight: String = "",
    val pounds: Boolean = false,
    val centimetres: String = "",
    val feet: String = "",
    val inches: String = "",
    val inFeet: Boolean = false,
    val activity: Activity = Activity.Moderate,
) {
    /** Null until there is enough to estimate from. */
    fun toInput(): EstimateInput? {
        val height = typedAmount(if (inFeet) feet else centimetres)
        return EstimateInput(
            sex = sex?.wire ?: return null,
            age = typedAmount(age) ?: return null,
            weight = typedAmount(weight) ?: return null,
            weightUnit = if (pounds) "lb" else "kg",
            heightCm = (height ?: return null).takeUnless { inFeet },
            heightFeet = height.takeIf { inFeet },
            heightInches = if (inFeet) typedAmount(inches) else null,
            activity = activity.wire,
        )
    }
}

sealed interface Estimate {
    data object Missing : Estimate
    data object Waiting : Estimate
    data object Impossible : Estimate
    data class Failed(val error: IOException) : Estimate
    data class Ready(val calories: Int) : Estimate
}

data class GoalState(
    /** False until the saved goal is known: a form that looks empty must not replace a goal unseen. */
    val ready: Boolean = false,
    /** The id of the saved goal. */
    val goalId: String? = null,
    val checkIns: List<CheckIn> = emptyList(),
    val form: GoalForm = GoalForm(),
    val split: MacroSplit? = null,
    val estimating: Boolean = false,
    val estimateForm: EstimateForm = EstimateForm(),
    val estimate: Estimate = Estimate.Missing,
    val busy: Boolean = false,
    val error: IOException? = null,
    /** What Mizan says of the goal just saved, until it is changed again. */
    val warnings: List<String> = emptyList(),
    val finished: Boolean = false,
)

class GoalViewModel(private val api: MizanApi) : ViewModel() {
    private val _state = MutableStateFlow(GoalState())
    val state: StateFlow<GoalState> = _state.asStateFlow()

    private val key = IdempotencyKey<SetGoal>()

    init {
        load()
        viewModelScope.launch { followSplit() }
        viewModelScope.launch { followEstimate() }
    }

    fun load() = work {
        val (goal, checkIns) = coroutineScope {
            val goal = async { api.goal() }
            val checkIns = async { api.checkIns() }
            goal.await() to checkIns.await()
        }
        _state.update { it.copy(ready = true, goalId = goal?.id, checkIns = checkIns, form = goal?.toForm() ?: it.form) }
    }

    fun setType(type: GoalType) = edit { it.copy(type = type) }

    fun setAmount(field: GoalField, text: String) = edit { it.copy(amounts = it.amounts + (field to text)) }

    fun setPounds(pounds: Boolean) = edit { it.copy(pounds = pounds) }

    fun setDate(date: LocalDate?) = edit { it.copy(date = date) }

    fun toggleEstimator() = _state.update { it.copy(estimating = !it.estimating) }

    fun setEstimate(form: EstimateForm) = _state.update {
        val input = form.toInput()
        // An estimate never stands beside numbers it was not made from.
        val estimate = when (input) {
            it.estimateForm.toInput() -> it.estimate
            null -> Estimate.Missing
            else -> Estimate.Waiting
        }
        it.copy(estimateForm = form, estimate = estimate)
    }

    fun useEstimate(calories: Int) {
        setAmount(GoalField.Calories, calories.toString())
        _state.update { it.copy(estimating = false) }
    }

    fun save() {
        val form = _state.value.form
        val goal = form.toGoal() ?: return
        work {
            val saved = api.setGoal(goal, key.of(goal))
            key.done()
            _state.update { it.copy(warnings = saved.warnings, finished = saved.warnings.isEmpty()) }
        }
    }

    /** The person has read the warnings. */
    fun finish() = _state.update { it.copy(finished = true) }

    fun delete() {
        val id = _state.value.goalId ?: return
        work {
            api.deleteGoal(id)
            _state.update { it.copy(finished = true) }
        }
    }

    fun delete(checkIn: CheckIn) = work {
        api.deleteCheckIn(checkIn.id)
        _state.update { state -> state.copy(checkIns = state.checkIns.filter { it.id != checkIn.id }) }
    }

    private fun edit(change: (GoalForm) -> GoalForm) =
        _state.update { it.copy(form = change(it.form), warnings = emptyList(), error = null) }

    private fun work(task: suspend () -> Unit) {
        if (_state.value.busy) return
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

    /** The bar keeps its last shares until the new ones come, and is empty when they cannot. */
    private suspend fun followSplit() {
        _state.map { it.form.calories to MACROS.map(it.form::amount) }.distinctUntilChanged().collectLatest { (calories, grams) ->
            val split = if (calories == null || grams.all { it == null }) {
                null
            } else {
                delay(TYPING_PAUSE_MILLIS)
                try {
                    api.macroSplit(calories, grams[0], grams[1], grams[2])
                } catch (_: IOException) {
                    null
                }
            }
            _state.update { it.copy(split = split) }
        }
    }

    private suspend fun followEstimate() {
        _state.map { it.estimateForm.toInput() }.distinctUntilChanged().collectLatest { input ->
            if (input == null) return@collectLatest
            delay(TYPING_PAUSE_MILLIS)
            val estimate = try {
                api.estimateCalories(input)?.let(Estimate::Ready) ?: Estimate.Impossible
            } catch (e: IOException) {
                Estimate.Failed(e)
            }
            _state.update { if (it.estimateForm.toInput() == input) it.copy(estimate = estimate) else it }
        }
    }

    private fun Goal.toForm() = GoalForm(
        type = GoalType.entries.find { it.wire == goalType } ?: GoalType.General,
        amounts = GoalField.entries.associateWith { typed(it.of(this)) }.filterValues { it.isNotEmpty() },
        pounds = weightUnit == "lb",
        date = targetDate?.let { LocalDate.parse(it.take(10)) },
    )

    private fun GoalForm.toGoal(): SetGoal? {
        if (!isValid) return null
        val weight = amount(GoalField.Weight)
        return SetGoal(
            goalType = type.wire,
            targetCalories = calories ?: return null,
            targetProteinGrams = amount(GoalField.Protein),
            targetCarbsGrams = amount(GoalField.Carbs),
            targetFatGrams = amount(GoalField.Fat),
            targetFiberGrams = amount(GoalField.Fiber),
            targetProteinCalorieRatio = amount(GoalField.ProteinShare),
            targetWeight = weight,
            weightUnit = if (pounds) "lb" else "kg",
            targetBodyFatPercentage = amount(GoalField.BodyFat),
            targetMuscleMassKg = amount(GoalField.MuscleMass),
            targetDate = date?.toString(),
        )
    }

    private companion object {
        const val TYPING_PAUSE_MILLIS = 250L
    }
}
