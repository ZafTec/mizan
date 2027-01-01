package com.zaftech.mizan.ui.recipes

import androidx.annotation.StringRes
import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewModelScope
import com.zaftech.mizan.R
import com.zaftech.mizan.api.IdempotencyKey
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.api.Recipe
import com.zaftech.mizan.api.RecipeDetails
import com.zaftech.mizan.api.SaveRecipe
import com.zaftech.mizan.ui.LoadingViewModel
import com.zaftech.mizan.ui.Next
import com.zaftech.mizan.ui.PagePicture
import com.zaftech.mizan.ui.storedPicture
import kotlinx.coroutines.Job
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch
import java.io.IOException

enum class RecipeOrder(@param:StringRes val label: Int, val by: String? = null, val order: String? = null) {
    Recent(R.string.order_recent),
    Protein(R.string.order_protein, "protein", "desc"),
    ProteinShare(R.string.order_protein_share, "proteinCalorieRatio", "desc"),
    Calories(R.string.order_calories, "calories", "asc"),
    Carbs(R.string.order_carbs, "carbs", "asc"),
    Fat(R.string.order_fat, "fat", "asc"),
    Quick(R.string.order_quick, "totalTime", "asc"),
    Logged(R.string.order_logged, "frequent", "desc"),
    New(R.string.order_new, "createdAt", "desc"),
    Edited(R.string.order_edited, "updatedAt", "desc"),
    Name(R.string.order_name, "title", "asc"),
}

data class RecipesState(
    val query: String = "",
    val pinned: Boolean = false,
    val order: RecipeOrder = RecipeOrder.Recent,
    /** Null until the first answer. */
    val recipes: List<Recipe>? = null,
    val hasMore: Boolean = false,
    val error: IOException? = null,
)

class RecipesViewModel(private val api: MizanApi) : ViewModel() {
    private val _state = MutableStateFlow(RecipesState())
    val state: StateFlow<RecipesState> = _state.asStateFlow()

    private var loading: Job? = null
    private var pages = 1

    fun search(query: String) {
        _state.update { it.copy(query = query) }
        load(1, wait = TYPING_PAUSE_MILLIS)
    }

    fun setPinned(pinned: Boolean) {
        _state.update { it.copy(pinned = pinned) }
        load(1)
    }

    fun setOrder(order: RecipeOrder) {
        _state.update { it.copy(order = order) }
        load(1)
    }

    fun more() = load(pages + 1)

    /** Every page shown so far, so that coming back from a recipe finds the list where it was. */
    fun refresh() = load(pages)

    private fun load(count: Int, wait: Long = 0) {
        loading?.cancel()
        loading = viewModelScope.launch {
            delay(wait)
            _state.update { it.copy(error = null) }
            val (query, pinned, order) = _state.value
            try {
                val answers = (1..count).map { api.recipes(query.trim(), pinned, order.by, order.order, it, PAGE_SIZE) }
                pages = count
                _state.update {
                    it.copy(
                        recipes = answers.flatMap { page -> page.items }.distinctBy(Recipe::id),
                        hasMore = count * PAGE_SIZE < answers.last().totalCount,
                    )
                }
            } catch (e: IOException) {
                _state.update { it.copy(error = e) }
            }
        }
    }

    private companion object {
        const val PAGE_SIZE = 25
        const val TYPING_PAUSE_MILLIS = 250L
    }
}

/** [savedAsFood] is true once the finished batch was saved as an ingredient here. */
data class ShownRecipe(val recipe: RecipeDetails, val savedAsFood: Boolean)

class RecipeViewModel(private val api: MizanApi, private val id: String) : LoadingViewModel<ShownRecipe>() {
    private var savedAsFood = false

    private val _picture = MutableStateFlow<PagePicture?>(null)
    private var pictured: String? = null

    /** Null for a recipe without one. It comes after the recipe, which does not wait for it. */
    val picture: StateFlow<PagePicture?> = _picture.asStateFlow()

    override suspend fun load(): ShownRecipe {
        val recipe = api.recipe(id)
        showPicture(recipe.imageUrl)
        return ShownRecipe(recipe, savedAsFood)
    }

    private fun showPicture(address: String?) {
        if (address == pictured && _picture.value != PagePicture.Missing) return
        pictured = address
        _picture.value = address?.let { PagePicture.Loading }
        if (address == null) return
        viewModelScope.launch {
            val image = storedPicture(api, address, WIDEST_PICTURE)
            if (pictured == address) _picture.value = image?.let { PagePicture.Here(it) } ?: PagePicture.Missing
        }
    }

    fun togglePin() = change { api.togglePin(id) }

    fun saveAsFood(grams: Double) = change {
        val _ = api.saveAsFood(id, grams)
        savedAsFood = true
    }

    fun delete() = finish(Next.Close) { api.deleteRecipe(id) }

    private companion object {
        const val WIDEST_PICTURE = 1280
    }
}

data class EditRecipeState(
    val form: RecipeForm,
    val changed: Boolean = false,
    val busy: Boolean = false,
    val error: IOException? = null,
    /** The recipe's id once it is saved. */
    val saved: String? = null,
)

/** Without a [recipe] it writes a new one. */
class EditRecipeViewModel(private val api: MizanApi, private val recipe: RecipeDetails?) : ViewModel() {
    private val _state = MutableStateFlow(EditRecipeState(recipe?.let(RecipeForm::of) ?: RecipeForm()))
    val state: StateFlow<EditRecipeState> = _state.asStateFlow()

    private val key = IdempotencyKey<SaveRecipe>()

    fun change(edit: (RecipeForm) -> RecipeForm) = _state.update { it.copy(form = edit(it.form), changed = true) }

    fun save() {
        val typed = _state.value.form.save(recipe) ?: return
        if (_state.value.busy || _state.value.saved != null) return
        _state.update { it.copy(busy = true, error = null) }
        viewModelScope.launch {
            try {
                val id = if (recipe == null) {
                    api.createRecipe(typed, key.of(typed)).also { key.done() }
                } else {
                    recipe.id.also { api.changeRecipe(it, typed) }
                }
                _state.update { it.copy(saved = id) }
            } catch (e: IOException) {
                _state.update { it.copy(error = e) }
            } finally {
                _state.update { it.copy(busy = false) }
            }
        }
    }
}
