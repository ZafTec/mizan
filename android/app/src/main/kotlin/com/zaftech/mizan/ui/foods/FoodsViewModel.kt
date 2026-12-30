package com.zaftech.mizan.ui.foods

import androidx.annotation.StringRes
import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewModelScope
import com.zaftech.mizan.R
import com.zaftech.mizan.api.Food
import com.zaftech.mizan.api.MizanApi
import kotlinx.coroutines.Job
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch
import java.io.IOException

/** [by] and [order] are the API's names; without them it puts the foods the person logged last first. */
enum class FoodOrder(@param:StringRes val label: Int, val by: String? = null, val order: String? = null) {
    Recent(R.string.order_recent),
    Name(R.string.order_name, "name", "asc"),
    Protein(R.string.order_protein, "protein", "desc"),
    ProteinShare(R.string.order_protein_share, "proteinCalorieRatio", "desc"),
    Calories(R.string.order_calories, "calories", "asc"),
}

data class FoodsState(
    val query: String = "",
    val order: FoodOrder = FoodOrder.Recent,
    /** Null until the first answer. */
    val foods: List<Food>? = null,
    val hasMore: Boolean = false,
    val error: IOException? = null,
)

class FoodsViewModel(private val api: MizanApi) : ViewModel() {
    private val _state = MutableStateFlow(FoodsState())
    val state: StateFlow<FoodsState> = _state.asStateFlow()

    private var loading: Job? = null
    private var pages = 1

    fun search(query: String) {
        _state.update { it.copy(query = query) }
        load(1, wait = TYPING_PAUSE_MILLIS)
    }

    fun setOrder(order: FoodOrder) {
        _state.update { it.copy(order = order) }
        load(1)
    }

    fun more() = load(pages + 1)

    /** Every page shown so far, so that coming back from a food finds the list where it was. */
    fun refresh() = load(pages)

    private fun load(count: Int, wait: Long = 0) {
        loading?.cancel()
        loading = viewModelScope.launch {
            delay(wait)
            _state.update { it.copy(error = null) }
            val (query, order) = _state.value
            try {
                val answers = (1..count).map { api.foods(query.trim(), order.by, order.order, it, PAGE_SIZE) }
                pages = count
                _state.update {
                    it.copy(
                        foods = answers.flatMap { page -> page.items }.distinctBy(Food::id),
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
