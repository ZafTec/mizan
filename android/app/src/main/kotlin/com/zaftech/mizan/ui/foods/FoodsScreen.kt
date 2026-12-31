package com.zaftech.mizan.ui.foods

import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.api.Food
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
fun FoodsScreen(state: FoodsState, model: FoodsViewModel, onBack: () -> Unit, onFood: (Food) -> Unit, onAdd: () -> Unit) {
    ListPage(
        stringResource(R.string.foods),
        onBack,
        bottom = { PrimaryButton(stringResource(R.string.add_food), onAdd, Modifier.fillMaxWidth()) },
    ) {
        item("search") {
            OutlinedTextField(
                state.query,
                model::search,
                Modifier.fillMaxWidth(),
                label = { Text(stringResource(R.string.search_foods_only)) },
                singleLine = true,
                keyboardOptions = KeyboardOptions(imeAction = ImeAction.Search),
            )
            Choices(FoodOrder.entries, state.order, { stringResource(it.label) }, model::setOrder, Modifier.padding(vertical = 8.dp))
        }
        state.error?.let { error -> item("error") { ErrorNote(error, onRetry = model::refresh) } }
        val foods = state.foods
        when {
            foods == null -> if (state.error == null) item("loading") { LoadingRows() }
            foods.isEmpty() -> item("none") { MutedText(stringResource(R.string.no_foods_found)) }
            else -> items(foods, key = { it.id }) { food ->
                val detail = listOfNotNull(
                    stringResource(R.string.your_food).takeIf { food.isMine },
                    food.brand,
                    stringResource(R.string.protein_per_100g, measured(food.proteinPer100g)),
                )
                LinkRow(
                    food.name,
                    detail.joinToString(" · "),
                    { onFood(food) },
                    trailing = stringResource(R.string.kcal, figure(food.caloriesPer100g)),
                )
            }
        }
        if (state.hasMore) {
            item("more") { SecondaryButton(stringResource(R.string.more_foods), model::more, Modifier.padding(top = 12.dp)) }
        }
    }
}
