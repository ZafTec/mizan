package com.zaftech.mizan.ui.log

import android.net.Uri
import androidx.activity.compose.BackHandler
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.WindowInsets
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.safeDrawing
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.LazyListScope
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.text.KeyboardActions
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.remember
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.focus.FocusRequester
import androidx.compose.ui.focus.focusRequester
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.api.Food
import com.zaftech.mizan.api.Recipe
import com.zaftech.mizan.api.Suggestion
import com.zaftech.mizan.ui.Choices
import com.zaftech.mizan.ui.ErrorNote
import com.zaftech.mizan.ui.HairRule
import com.zaftech.mizan.ui.IconAction
import com.zaftech.mizan.ui.LoadingRows
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.PhoneInputs
import com.zaftech.mizan.ui.PrimaryButton
import com.zaftech.mizan.ui.ScreenPadding
import com.zaftech.mizan.ui.SecondaryButton
import com.zaftech.mizan.ui.SectionHeader
import com.zaftech.mizan.ui.figure
import com.zaftech.mizan.ui.mealName
import com.zaftech.mizan.ui.pageWidth

class LogActions(
    val onBack: () -> Unit,
    val onMealType: (String) -> Unit,
    val onSearch: (String) -> Unit,
    val onRetry: () -> Unit,
    val onFood: (Food) -> Unit,
    val onRecipe: (Recipe) -> Unit,
    val onSuggestion: (Suggestion) -> Unit,
    val onAmount: (String) -> Unit,
    val onClearChoice: () -> Unit,
    val onSave: () -> Unit,
    val onAddFood: (name: String) -> Unit,
    /** Has the assistant work out a meal in the person's own words. */
    val onDescribe: (words: String) -> Unit,
    val onPhoto: (Uri) -> Unit,
    /** Where the camera leaves its picture. */
    val picture: () -> Uri,
)

@Composable
fun LogScreen(state: LogState, actions: LogActions) {
    val choice = state.choice
    BackHandler(enabled = choice != null, onBack = actions.onClearChoice)

    Scaffold(contentWindowInsets = WindowInsets.safeDrawing) { insets ->
        Column(Modifier.fillMaxSize().padding(insets).pageWidth()) {
            Row(Modifier.padding(horizontal = 8.dp), verticalAlignment = Alignment.CenterVertically) {
                IconAction(R.drawable.ic_chevron_left, stringResource(R.string.back), if (choice != null) actions.onClearChoice else actions.onBack)
                SectionHeader(choice?.name ?: stringResource(R.string.log_entry), Modifier.weight(1f))
            }
            Choices(MealTypes, state.mealType, { mealName(it) }, actions.onMealType, Modifier.padding(horizontal = ScreenPadding))
            if (choice == null) Find(state, actions) else Amount(state, choice, actions)
        }
    }
}

@Composable
private fun Find(state: LogState, actions: LogActions) {
    OutlinedTextField(
        state.query,
        actions.onSearch,
        Modifier.fillMaxWidth().padding(horizontal = ScreenPadding, vertical = 8.dp),
        label = { Text(stringResource(R.string.search_foods)) },
        singleLine = true,
        keyboardOptions = KeyboardOptions(imeAction = ImeAction.Search),
        keyboardActions = KeyboardActions(onSearch = {
            if (readsAsSentence(state.query)) actions.onDescribe(state.query.trim()) else defaultKeyboardAction(ImeAction.Search)
        }),
    )
    PhoneInputs(
        stringResource(R.string.say_what_you_ate),
        onHeard = actions.onSearch,
        onPhoto = actions.onPhoto,
        picture = actions.picture,
        Modifier.padding(horizontal = ScreenPadding),
    )
    val results = state.results
    val sentence = readsAsSentence(state.query)
    LazyColumn(contentPadding = PaddingValues(horizontal = ScreenPadding, vertical = 8.dp)) {
        state.error?.let { error ->
            item("error") { ErrorNote(error, onRetry = actions.onRetry) }
        }
        if (sentence) {
            item("describe") {
                PrimaryButton(
                    stringResource(R.string.work_it_out), { actions.onDescribe(state.query.trim()) },
                    Modifier.fillMaxWidth().padding(bottom = 8.dp),
                )
            }
        }
        when {
            results != null && results.none ->
                item("none") { MutedText(stringResource(R.string.no_foods, state.query.trim())) }

            results != null -> {
                item("results") { SectionHeader(stringResource(R.string.results)) }
                found(results, actions.onRecipe, actions.onFood)
            }

            state.query.trim().length >= 2 && state.error == null ->
                item("loading") { LoadingRows() }

            state.query.trim().length < 2 -> {
                if (state.suggestions.isNotEmpty()) {
                    item("often") { SectionHeader(stringResource(R.string.often_logged)) }
                    items(state.suggestions, key = { "${it.foodId}-${it.recipeId}" }) { suggestion ->
                        Option(
                            suggestion.name,
                            stringResource(if (suggestion.recipeId == null) R.string.food else R.string.recipe),
                            suggestion.grams?.let { stringResource(R.string.grams, figure(it)) },
                            suggestion.calories?.let { stringResource(R.string.kcal, figure(it)) },
                        ) { actions.onSuggestion(suggestion) }
                    }
                } else {
                    item("hint") { MutedText(stringResource(R.string.search_hint)) }
                }
            }
        }
        if (results != null) {
            // Also under results: a recipe may match when the food itself is missing.
            item("add") {
                FlowRow(Modifier.padding(top = 12.dp), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                    SecondaryButton(stringResource(R.string.add_food), { actions.onAddFood(state.query.trim()) })
                    if (!sentence) SecondaryButton(stringResource(R.string.work_it_out), { actions.onDescribe(state.query.trim()) })
                }
            }
        }
    }
}

internal fun LazyListScope.found(results: Results, onRecipe: (Recipe) -> Unit, onFood: (Food) -> Unit) {
    items(results.recipes, key = { "recipe-${it.id}" }) { recipe ->
        val calories = recipe.nutrition?.caloriesPerServing
        Option(
            recipe.title,
            stringResource(R.string.recipe),
            if (calories == null) stringResource(R.string.nutrition_unknown) else stringResource(R.string.per_serving, figure(calories)),
        ) { onRecipe(recipe) }
    }
    items(results.foods, key = { "food-${it.id}" }) { food ->
        Option(
            food.name,
            stringResource(R.string.food), food.brand, stringResource(R.string.per_100g, figure(food.caloriesPer100g)),
        ) { onFood(food) }
    }
}

@Composable
private fun Option(name: String, vararg details: String?, onClick: () -> Unit) {
    Column(Modifier.fillMaxWidth().clickable(onClick = onClick).heightIn(min = 48.dp)) {
        HairRule()
        Text(name, Modifier.padding(top = 8.dp), style = MaterialTheme.typography.labelLarge)
        MutedText(details.filterNotNull().joinToString(" · "), Modifier.padding(bottom = 8.dp))
    }
}

@Composable
private fun Amount(state: LogState, choice: Choice, actions: LogActions) {
    val focus = remember { FocusRequester() }
    LaunchedEffect(Unit) { focus.requestFocus() }

    Column(Modifier.verticalScroll(rememberScrollState()).padding(horizontal = ScreenPadding, vertical = 8.dp)) {
        OutlinedTextField(
            choice.amount,
            actions.onAmount,
            Modifier.fillMaxWidth().focusRequester(focus),
            label = { Text(stringResource(if (choice.inServings) R.string.amount_servings else R.string.amount_grams)) },
            singleLine = true,
            keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Decimal, imeAction = ImeAction.Done),
            keyboardActions = KeyboardActions(onDone = { actions.onSave() }),
        )
        // Holds its height while a new answer is on its way, so the button does not jump.
        Column(Modifier.heightIn(min = 72.dp).padding(vertical = 12.dp)) {
            state.preview?.let { preview ->
                Text(stringResource(R.string.kcal, figure(preview.calories)), style = MaterialTheme.typography.titleLarge)
                MutedText(
                    stringResource(
                        R.string.macros, figure(preview.proteinGrams), figure(preview.carbsGrams), figure(preview.fatGrams),
                    ),
                )
            }
        }
        state.error?.let { ErrorNote(it) }
        PrimaryButton(
            stringResource(if (state.saving) R.string.logging else R.string.log_food),
            actions.onSave,
            Modifier.fillMaxWidth(),
            enabled = choice.value != null && !state.saving,
        )
    }
}
