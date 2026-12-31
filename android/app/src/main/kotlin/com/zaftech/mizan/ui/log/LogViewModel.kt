package com.zaftech.mizan.ui.log

import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewModelScope
import com.zaftech.mizan.api.Food
import com.zaftech.mizan.api.IdempotencyKey
import com.zaftech.mizan.api.LogFood
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.api.Preview
import com.zaftech.mizan.api.PreviewLine
import com.zaftech.mizan.api.PreviewRequest
import com.zaftech.mizan.api.Recipe
import com.zaftech.mizan.api.Suggestion
import com.zaftech.mizan.ui.typedAmount
import kotlinx.coroutines.Job
import kotlinx.coroutines.async
import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch
import java.io.IOException
import java.time.LocalDate

val MealTypes = listOf("BREAKFAST", "LUNCH", "DINNER", "SNACK", "DRINK")

/** The meal a person most likely means at this hour; the web app picks the same way. */
fun mealTypeAt(hour: Int): String = when {
    hour < 11 -> "BREAKFAST"
    hour < 15 -> "LUNCH"
    hour < 17 -> "SNACK"
    hour < 21 -> "DINNER"
    else -> "SNACK"
}

/** What is about to be logged. The amount is grams, or servings when [inServings]. */
data class Choice(
    val name: String,
    val foodId: String?,
    val recipeId: String?,
    val inServings: Boolean,
    val amount: String,
) {
    /** Null while the typed amount is not one. */
    val value: Double? get() = typedAmount(amount)
}

data class Results(val recipes: List<Recipe>, val foods: List<Food>) {
    val none: Boolean get() = recipes.isEmpty() && foods.isEmpty()
}

private suspend fun <T> answered(call: suspend () -> T): Result<T> = try {
    Result.success(call())
} catch (e: IOException) {
    Result.failure(e)
}

/** One half that failed does not hide the other; an empty half is not called "no match". */
internal suspend fun MizanApi.find(term: String): Pair<Results?, IOException?> = coroutineScope {
    val recipes = async { answered { searchRecipes(term) } }
    val foods = async { answered { searchFoods(term) } }
    val results = Results(recipes.await().getOrDefault(emptyList()), foods.await().getOrDefault(emptyList()))
    val failure = (recipes.await().exceptionOrNull() ?: foods.await().exceptionOrNull()) as IOException?
    results.takeUnless { failure != null && it.none } to failure
}

data class LogState(
    val mealType: String,
    val query: String = "",
    val suggestions: List<Suggestion> = emptyList(),
    /** Null until a search has answered. */
    val results: Results? = null,
    val choice: Choice? = null,
    val preview: Preview? = null,
    val saving: Boolean = false,
    val saved: Boolean = false,
    val error: IOException? = null,
)

/** With a [food] or a [recipe], only the amount is left to say, and with an [idea] not even that. */
class LogViewModel(
    private val api: MizanApi,
    private val date: LocalDate,
    mealType: String,
    food: Food? = null,
    recipe: Recipe? = null,
    idea: Suggestion? = null,
) : ViewModel() {
    private val _state = MutableStateFlow(LogState(mealType))
    val state: StateFlow<LogState> = _state.asStateFlow()

    private var searching: Job? = null
    private var previewing: Job? = null
    private var suggesting: Job? = null
    private val key = IdempotencyKey<LogFood>()

    init {
        suggest()
        food?.let(::choose)
        recipe?.let(::choose)
        idea?.let(::choose)
    }

    fun setMealType(mealType: String) {
        if (mealType == _state.value.mealType) return
        _state.update { it.copy(mealType = mealType) }
        suggest()
    }

    private fun suggest() {
        suggesting?.cancel()
        suggesting = attempt {
            val suggestions = api.suggestions(_state.value.mealType, date)
            _state.update { it.copy(suggestions = suggestions) }
        }
    }

    /** Sends again what failed while looking for a food. */
    fun retry() {
        _state.update { it.copy(error = null) }
        if (_state.value.suggestions.isEmpty()) suggest()
        search(_state.value.query)
    }

    fun search(query: String) {
        searching?.cancel()
        _state.update { it.copy(query = query, results = null, error = null) }
        val term = query.trim()
        if (term.length < 2) return
        searching = attempt {
            delay(TYPING_PAUSE_MILLIS)
            val (results, failure) = api.find(term)
            _state.update { it.copy(results = results, error = failure) }
        }
    }

    fun choose(food: Food) {
        val weighed = food.servingUnit.lowercase() in setOf("g", "ml")
        choose(Choice(food.name, food.id, null, false, if (weighed) plain(food.servingSize) else ""))
    }

    fun choose(recipe: Recipe) = choose(Choice(recipe.title, null, recipe.id, inServings = true, amount = "1"))

    fun choose(suggestion: Suggestion) {
        val grams = suggestion.grams.takeIf { suggestion.recipeId == null }
        choose(
            Choice(
                suggestion.name, suggestion.foodId, suggestion.recipeId,
                inServings = grams == null,
                amount = plain(grams ?: suggestion.servings ?: 1.0),
            ),
        )
    }

    fun setAmount(amount: String) {
        _state.value.choice?.let { choose(it.copy(amount = amount)) }
    }

    fun clearChoice() {
        previewing?.cancel()
        _state.update { it.copy(choice = null, preview = null, error = null) }
    }

    private fun choose(choice: Choice) {
        previewing?.cancel()
        _state.update { it.copy(choice = choice, preview = null, error = null) }
        val value = choice.value ?: return
        previewing = attempt {
            delay(TYPING_PAUSE_MILLIS)
            val line = PreviewLine(
                "1", choice.foodId, choice.recipeId,
                grams = value.takeUnless { choice.inServings },
                servings = value.takeIf { choice.inServings },
            )
            val preview = api.preview(PreviewRequest(listOf(line), date.toString()))
            _state.update { it.copy(preview = preview) }
        }
    }

    fun save() {
        val current = _state.value
        val choice = current.choice ?: return
        val value = choice.value ?: return
        if (current.saving || current.saved) return
        val food = LogFood(
            date.toString(), current.mealType, choice.foodId, choice.recipeId,
            amountGrams = value.takeUnless { choice.inServings },
            servings = value.takeIf { choice.inServings },
        )
        _state.update { it.copy(saving = true, error = null) }
        attempt {
            api.logFood(food, key.of(food))
            key.done()
            _state.update { it.copy(saved = true) }
        }.invokeOnCompletion { _state.update { it.copy(saving = false) } }
    }

    private fun attempt(work: suspend () -> Unit): Job = viewModelScope.launch {
        try {
            work()
        } catch (e: IOException) {
            _state.update { it.copy(error = e) }
        }
    }

    private companion object {
        const val TYPING_PAUSE_MILLIS = 250L

        /** 150.0 as "150", 0.5 as "0.5": text for the field, which the person can edit. */
        fun plain(value: Double): String = value.toBigDecimal().stripTrailingZeros().toPlainString()
    }
}
