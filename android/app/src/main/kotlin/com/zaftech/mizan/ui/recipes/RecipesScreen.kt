package com.zaftech.mizan.ui.recipes

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.items
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.api.Recipe
import com.zaftech.mizan.ui.Choices
import com.zaftech.mizan.ui.ErrorNote
import com.zaftech.mizan.ui.LinkRow
import com.zaftech.mizan.ui.ListPage
import com.zaftech.mizan.ui.LoadingRows
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.PrimaryButton
import com.zaftech.mizan.ui.SecondaryButton
import com.zaftech.mizan.ui.figure
import com.zaftech.mizan.ui.measured

@Composable
fun RecipesScreen(
    state: RecipesState,
    model: RecipesViewModel,
    onBack: () -> Unit,
    onRecipe: (Recipe) -> Unit,
    onAdd: () -> Unit,
) {
    ListPage(
        stringResource(R.string.recipes),
        onBack,
        bottom = { PrimaryButton(stringResource(R.string.new_recipe), onAdd, Modifier.fillMaxWidth()) },
    ) {
        item("search") {
            Column(verticalArrangement = Arrangement.spacedBy(4.dp)) {
                OutlinedTextField(
                    state.query,
                    model::search,
                    Modifier.fillMaxWidth(),
                    label = { Text(stringResource(R.string.search_recipes)) },
                    singleLine = true,
                )
                Choices(
                    listOf(false, true),
                    state.pinned,
                    { stringResource(if (it) R.string.pinned_recipes else R.string.all_recipes) },
                    model::setPinned,
                    Modifier.padding(top = 4.dp),
                )
                Choices(RecipeOrder.entries, state.order, { stringResource(it.label) }, model::setOrder, Modifier.padding(bottom = 8.dp))
            }
        }
        state.error?.let { error -> item("error") { ErrorNote(error, onRetry = model::refresh) } }
        val recipes = state.recipes
        when {
            recipes == null -> if (state.error == null) item("loading") { LoadingRows() }
            recipes.isEmpty() -> item("none") {
                MutedText(stringResource(if (state.pinned && state.query.isBlank()) R.string.no_pinned_recipes else R.string.no_recipes_found))
            }
            else -> items(recipes, key = Recipe::id) { recipe ->
                LinkRow(
                    recipe.title,
                    about(recipe),
                    { onRecipe(recipe) },
                    trailing = recipe.nutrition?.caloriesPerServing?.let { stringResource(R.string.kcal, figure(it)) },
                )
            }
        }
        if (state.hasMore) {
            item("more") { SecondaryButton(stringResource(R.string.more_recipes), model::more, Modifier.padding(top = 12.dp)) }
        }
    }
}

/** What decides between two recipes besides their calories: "Pinned · 32 g protein · 40 min". */
@Composable
private fun about(recipe: Recipe): String {
    val minutes = (recipe.prepTimeMinutes ?: 0) + (recipe.cookTimeMinutes ?: 0)
    return listOfNotNull(
        stringResource(R.string.pinned).takeIf { recipe.isFavorited },
        recipe.nutrition?.proteinGrams?.let { stringResource(R.string.grams_protein, measured(it)) },
        if (minutes > 0) lengthText(minutes * 60) else null,
    ).joinToString(" · ")
}
