package com.zaftech.mizan.ui.plans

import androidx.activity.compose.BackHandler
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import com.zaftech.mizan.R
import com.zaftech.mizan.api.Food
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.api.Recipe
import com.zaftech.mizan.ui.ErrorNote
import com.zaftech.mizan.ui.ListPage
import com.zaftech.mizan.ui.LoadingRows
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.log.Results
import com.zaftech.mizan.ui.log.find
import com.zaftech.mizan.ui.log.found
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Job
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch
import java.io.IOException
import kotlin.time.Duration.Companion.milliseconds

/** [results] is null until a search has answered. */
data class Finding(val query: String = "", val results: Results? = null, val error: IOException? = null)

/** Looks for what a plan can hold as the person types. */
class FoodFinder(private val api: MizanApi, private val scope: CoroutineScope) {
    private val _state = MutableStateFlow(Finding())
    val state: StateFlow<Finding> = _state.asStateFlow()

    private var searching: Job? = null

    fun search(query: String) {
        searching?.cancel()
        _state.value = Finding(query)
        val term = query.trim()
        if (term.length < SHORTEST) return
        searching = scope.launch {
            delay(TYPING_PAUSE)
            val (results, failure) = api.find(term)
            _state.update { it.copy(results = results, error = failure) }
        }
    }
}

/** Without [onRecipe] it offers only foods. */
@Composable
internal fun FoodPicker(finder: FoodFinder, onBack: () -> Unit, onRecipe: ((Recipe) -> Unit)?, onFood: (Food) -> Unit) {
    val state by finder.state.collectAsStateWithLifecycle()
    val done = {
        finder.search("")
        onBack()
    }
    BackHandler(onBack = done)
    ListPage(stringResource(if (onRecipe == null) R.string.food else R.string.pick_dish), done) {
        item("search") {
            OutlinedTextField(
                state.query,
                finder::search,
                Modifier.fillMaxWidth().padding(bottom = 8.dp),
                label = { Text(stringResource(if (onRecipe == null) R.string.search_foods_only else R.string.search_foods)) },
                singleLine = true,
            )
        }
        state.error?.let { error -> item("error") { ErrorNote(error, onRetry = { finder.search(state.query) }) } }
        val results = state.results?.let { if (onRecipe == null) it.copy(recipes = emptyList()) else it }
        when {
            results != null && results.none -> item("none") { MutedText(stringResource(R.string.no_foods, state.query.trim())) }
            results != null -> found(
                results,
                onRecipe = {
                    onRecipe?.invoke(it)
                    done()
                },
                onFood = {
                    onFood(it)
                    done()
                },
            )
            state.query.trim().length < SHORTEST -> item("hint") { MutedText(stringResource(R.string.search_hint)) }
            state.error == null -> item("loading") { LoadingRows() }
        }
    }
}

private const val SHORTEST = 2
private val TYPING_PAUSE = 250.milliseconds
