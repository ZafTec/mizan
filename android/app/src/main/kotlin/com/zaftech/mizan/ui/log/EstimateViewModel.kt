package com.zaftech.mizan.ui.log

import androidx.lifecycle.SavedStateHandle
import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewModelScope
import com.zaftech.mizan.Photos
import com.zaftech.mizan.api.Estimate
import com.zaftech.mizan.api.EstimatedFood
import com.zaftech.mizan.api.LogDrink
import com.zaftech.mizan.api.LogFood
import com.zaftech.mizan.api.LogMeal
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.api.MizanJson
import com.zaftech.mizan.api.Per100g
import com.zaftech.mizan.api.Preview
import com.zaftech.mizan.api.PreviewLine
import com.zaftech.mizan.api.PreviewRequest
import com.zaftech.mizan.api.askAssistant
import kotlinx.coroutines.Job
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch
import kotlinx.serialization.Serializable
import java.io.IOException
import java.util.UUID
import kotlin.math.roundToInt

sealed interface MealSource {
    data class Words(val text: String) : MealSource
    data class Photo(val address: String) : MealSource
}

enum class AmountUnit { Grams, Millilitres, Servings }

/** One food or drink of an estimated meal, with the amount for the person to correct. */
@Serializable
data class MealRow(
    val id: String,
    val name: String,
    val unit: AmountUnit,
    /** Null until the person says how much of a drink it was. */
    val amount: Double?,
    val recipeId: String? = null,
    /** Null for a recipe, which has its own, and for a drink that counts in hydration alone. */
    val per100g: Per100g? = null,
    /** From the catalogue rather than the assistant's own guess. */
    val known: Boolean = false,
    /** Names the write of this very row, so that sending it again cannot log it twice. A changed row is another write. */
    val key: String = UUID.randomUUID().toString(),
) {
    val hydrationOnly: Boolean get() = recipeId == null && per100g == null
    val ready: Boolean
        get() = amount != null && amount > 0 && (unit != AmountUnit.Millilitres || amount in 1.0..MAX_DRINK_ML)
}

const val MAX_DRINK_ML = 5000.0

@Serializable
data class EstimatedMeal(
    val mealType: String,
    val rows: List<MealRow>,
    val fromPhoto: Boolean,
    val confidence: Double,
    val note: String? = null,
    val imageUrl: String? = null,
    val photoDeleted: Boolean = false,
    /** The assistant found nothing to eat or drink. */
    val nothingFound: Boolean = false,
    /** Some rows are logged already and gone from [rows]. */
    val partlyLogged: Boolean = false,
)

data class EstimateState(
    /** Null until the assistant has answered. */
    val meal: EstimatedMeal? = null,
    val preview: Preview? = null,
    val saving: Boolean = false,
    val saved: Boolean = false,
    val error: IOException? = null,
)

/** The answer is kept in [handle]: an estimate counts against the day's allowance, so it is not asked for twice. */
class EstimateViewModel(
    private val api: MizanApi,
    private val photos: Photos,
    private val source: MealSource,
    private val date: String,
    private val mealType: String,
    private val handle: SavedStateHandle,
) : ViewModel() {
    private val _state = MutableStateFlow(
        EstimateState(meal = handle.get<String>(MEAL)?.let { MizanJson.decodeFromString<EstimatedMeal>(it) }),
    )
    val state: StateFlow<EstimateState> = _state.asStateFlow()

    private var asking: Job? = null
    private var previewing: Job? = null

    init {
        if (_state.value.meal == null) ask() else preview()
    }

    fun ask() {
        if (asking?.isActive == true) return
        _state.update { it.copy(error = null) }
        asking = attempt {
            val answer = askAssistant {
                when (source) {
                    is MealSource.Words -> api.estimate(source.text)
                    is MealSource.Photo -> api.estimate(photos.read(source.address))
                }
            }
            change { meal(answer) }
        }
    }

    fun setMealType(mealType: String) = edit { meal ->
        if (meal.mealType == mealType) meal else meal.copy(mealType = mealType, rows = meal.rows.map { it.copy(key = newKey()) })
    }

    fun setAmount(id: String, amount: Double?) = edit { meal ->
        meal.copy(rows = meal.rows.map { if (it.id == id && it.amount != amount) it.copy(amount = amount, key = newKey()) else it })
    }

    fun remove(id: String) = edit { meal -> meal.copy(rows = meal.rows.filter { it.id != id }) }

    fun deletePhoto() {
        val address = _state.value.meal?.imageUrl ?: return
        attempt {
            api.deleteEstimatePhoto(address)
            keep { it.copy(imageUrl = null, photoDeleted = true) }
        }
    }

    fun save() {
        val meal = _state.value.meal ?: return
        if (_state.value.saving || _state.value.saved || meal.rows.isEmpty() || meal.rows.any { !it.ready }) return
        _state.update { it.copy(saving = true, error = null) }
        attempt {
            for (row in meal.rows) {
                log(row, checkNotNull(row.amount), meal.mealType)
                // A logged row leaves at once, so trying again sends only the rest.
                keep { left -> left.copy(rows = left.rows.filter { it.id != row.id }, partlyLogged = true) }
            }
            _state.update { it.copy(saved = true) }
        }.invokeOnCompletion {
            _state.update { it.copy(saving = false) }
            if (!_state.value.saved) preview()
        }
    }

    private suspend fun log(row: MealRow, amount: Double, mealType: String) {
        val volume = amount.toInt().takeIf { row.unit == AmountUnit.Millilitres }
        when {
            row.recipeId != null -> api.logFood(LogFood(date, mealType, recipeId = row.recipeId, servings = amount), row.key)
            row.per100g != null -> api.logMeal(LogMeal(row.name, date, mealType, amount, volume, row.per100g), row.key)
            else -> api.logDrink(LogDrink(amount.toInt(), date, row.name), row.key)
        }
    }

    override fun onCleared() = photos.forget()

    private fun edit(change: (EstimatedMeal) -> EstimatedMeal) {
        val meal = _state.value.meal ?: return
        if (_state.value.saving || _state.value.saved) return
        _state.update { it.copy(error = null) }
        change { change(meal) }
    }

    private fun change(meal: () -> EstimatedMeal) {
        val next = meal()
        _state.update { it.copy(meal = next) }
        handle[MEAL] = MizanJson.encodeToString(next)
        preview()
    }

    private fun keep(change: (EstimatedMeal) -> EstimatedMeal) {
        val next = change(_state.value.meal ?: return)
        _state.update { it.copy(meal = next) }
        handle[MEAL] = MizanJson.encodeToString(next)
    }

    private fun preview() {
        previewing?.cancel()
        val lines = _state.value.meal?.rows.orEmpty().filter { it.ready && !it.hydrationOnly }.map { row ->
            PreviewLine(
                row.id,
                recipeId = row.recipeId,
                grams = row.amount.takeIf { row.recipeId == null },
                servings = row.amount.takeIf { row.recipeId != null },
                per100g = row.per100g,
            )
        }
        if (lines.isEmpty()) {
            _state.update { it.copy(preview = null) }
            return
        }
        previewing = attempt {
            delay(TYPING_PAUSE_MILLIS)
            val preview = api.preview(PreviewRequest(lines, date))
            _state.update { it.copy(preview = preview) }
        }
    }

    private fun meal(answer: Estimate): EstimatedMeal {
        val rows = answer.foods.flatMap(::rows)
        return EstimatedMeal(
            mealType, rows, source is MealSource.Photo, answer.confidence, answer.note, answer.imageUrl,
            nothingFound = rows.isEmpty(),
        )
    }

    private fun rows(food: EstimatedFood): List<MealRow> {
        val volume = food.volumeMl?.toDouble()
        return when {
            // The recipe holds the nutrition of a drink made from it; its volume is a row of its own.
            food.source == "recipe" && food.recipeId != null && food.servings != null -> listOfNotNull(
                MealRow(newKey(), food.name, AmountUnit.Servings, food.servings, recipeId = food.recipeId),
                volume?.let { MealRow(newKey(), food.name, AmountUnit.Millilitres, it) },
            )
            food.hydrationOnly -> listOf(MealRow(newKey(), food.name, AmountUnit.Millilitres, volume))
            food.per100g == null || food.portionGrams <= 0 -> emptyList()
            else -> listOf(
                MealRow(
                    newKey(), food.name,
                    if (food.isDrink) AmountUnit.Millilitres else AmountUnit.Grams,
                    if (food.isDrink) volume else food.portionGrams.roundToInt().coerceAtLeast(1).toDouble(),
                    per100g = food.per100g,
                    known = food.source != "estimate",
                ),
            )
        }
    }

    private fun attempt(work: suspend () -> Unit): Job = viewModelScope.launch {
        try {
            work()
        } catch (e: IOException) {
            _state.update { it.copy(error = e) }
        }
    }

    private companion object {
        const val MEAL = "meal"
        const val TYPING_PAUSE_MILLIS = 250L

        fun newKey() = UUID.randomUUID().toString()
    }
}
