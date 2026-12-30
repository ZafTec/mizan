package com.zaftech.mizan.ui.foods

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.api.Food
import com.zaftech.mizan.api.FoodPrice
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.ui.HairRule
import com.zaftech.mizan.ui.Loaded
import com.zaftech.mizan.ui.LoadedPage
import com.zaftech.mizan.ui.LoadingViewModel
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.Next
import com.zaftech.mizan.ui.PrimaryButton
import com.zaftech.mizan.ui.QuietButton
import com.zaftech.mizan.ui.RemoveDialog
import com.zaftech.mizan.ui.Rule
import com.zaftech.mizan.ui.SecondaryButton
import com.zaftech.mizan.ui.SectionHeader
import com.zaftech.mizan.ui.dateText
import com.zaftech.mizan.ui.figure
import com.zaftech.mizan.ui.measured
import com.zaftech.mizan.ui.money
import kotlinx.coroutines.async
import kotlinx.coroutines.coroutineScope
import java.io.IOException
import java.time.LocalDate

/** [price] is null when it could not be read, which does not keep the food from showing. */
data class FoodDetails(val food: Food, val price: FoodPrice?)

class FoodViewModel(private val api: MizanApi, private val id: String) : LoadingViewModel<FoodDetails>() {
    override suspend fun load(): FoodDetails = coroutineScope {
        val price = async {
            try {
                api.foodPrice(id)
            } catch (_: IOException) {
                null
            }
        }
        FoodDetails(api.food(id), price.await())
    }

    fun delete() = finish(Next.Close) { api.deleteFood(id) }
}

@OptIn(ExperimentalLayoutApi::class)
@Composable
fun FoodScreen(
    state: Loaded<FoodDetails>,
    onBack: () -> Unit,
    onRefresh: () -> Unit,
    onLog: (Food) -> Unit,
    onEdit: (Food) -> Unit,
    onDelete: () -> Unit,
    onReportPrice: (Food, FoodPrice) -> Unit,
) {
    var deleting by rememberSaveable { mutableStateOf(false) }
    val food = state.value?.food
    LoadedPage(
        food?.name ?: stringResource(R.string.food),
        state,
        onBack,
        onRefresh,
        bottom = food?.let { { PrimaryButton(stringResource(R.string.log_this_food), { onLog(it) }, Modifier.fillMaxWidth()) } },
    ) { (shown, price) ->
        item("nutrition") { Nutrition(shown) }
        if (price != null) item("price") { Price(price) { onReportPrice(shown, price) } }
        if (shown.isMine) {
            item("own") {
                Rule(Modifier.padding(top = 24.dp))
                SectionHeader(stringResource(R.string.your_food))
                MutedText(stringResource(R.string.only_you_see_it), Modifier.padding(bottom = 8.dp))
                FlowRow(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                    SecondaryButton(stringResource(R.string.edit), { onEdit(shown) })
                    QuietButton(stringResource(R.string.delete), { deleting = true })
                }
            }
        }
    }
    if (deleting && food != null) {
        RemoveDialog(
            stringResource(R.string.delete_food_title, food.name),
            stringResource(R.string.delete_food_body),
            onConfirm = {
                deleting = false
                onDelete()
            },
            onDismiss = { deleting = false },
            confirm = stringResource(R.string.delete),
        )
    }
}

@Composable
private fun Nutrition(food: Food) {
    Column {
        food.brand?.let { MutedText(it) }
        SectionHeader(stringResource(R.string.in_100g)) {
            Text(stringResource(R.string.kcal, figure(food.caloriesPer100g)), style = MaterialTheme.typography.titleLarge)
        }
        Figure(stringResource(R.string.protein), stringResource(R.string.grams, measured(food.proteinPer100g)))
        Figure(stringResource(R.string.carbs), stringResource(R.string.grams, measured(food.carbsPer100g)))
        Figure(stringResource(R.string.fat), stringResource(R.string.grams, measured(food.fatPer100g)))
        food.fiberPer100g?.let { Figure(stringResource(R.string.fiber), stringResource(R.string.grams, measured(it))) }
        food.sugarPer100g?.let { Figure(stringResource(R.string.sugar), stringResource(R.string.grams, measured(it))) }
        food.sodiumPer100g?.let { Figure(stringResource(R.string.sodium), stringResource(R.string.milligrams, measured(it))) }
        Figure(stringResource(R.string.protein_share), stringResource(R.string.percent, figure(food.proteinCalorieRatio)))
        Figure(stringResource(R.string.serving), stringResource(R.string.named_value, measured(food.servingSize), food.servingUnit))
    }
}

@Composable
private fun Figure(name: String, value: String) {
    HairRule()
    Row(Modifier.padding(vertical = 10.dp).semantics(mergeDescendants = true) {}, horizontalArrangement = Arrangement.spacedBy(12.dp)) {
        Text(name, Modifier.weight(1f), style = MaterialTheme.typography.bodyMedium)
        Text(value, style = MaterialTheme.typography.labelLarge)
    }
}

@Composable
private fun Price(price: FoodPrice, onReport: () -> Unit) {
    Column {
        Rule(Modifier.padding(top = 12.dp))
        SectionHeader(stringResource(R.string.price)) {
            price.pricePerKg?.let {
                Text(stringResource(R.string.price_per_kg, money(it, price.currency)), style = MaterialTheme.typography.labelLarge)
            }
        }
        if (price.priced) {
            if (price.price != null && price.quantity != null && price.unit != null) {
                MutedText(stringResource(R.string.price_for, money(price.price, price.currency), measured(price.quantity), price.unit))
            }
            val seen = price.observedAt?.let { dateText(LocalDate.parse(it.take(DATE_LENGTH)), "dMMMy") }
            val origin = listOfNotNull(
                price.confidence?.let { confidenceName(it) },
                price.sourceName,
                seen,
                stringResource(R.string.price_out_of_date).takeIf { price.outOfDate },
            )
            if (origin.isNotEmpty()) MutedText(origin.joinToString(" · "))
        } else {
            MutedText(price.unpricedReason ?: stringResource(R.string.no_price))
        }
        SecondaryButton(stringResource(R.string.report_price), onReport, Modifier.padding(top = 12.dp))
    }
}

@Composable
private fun confidenceName(confidence: String) = when (confidence) {
    "Paid" -> stringResource(R.string.price_paid)
    "Observed" -> stringResource(R.string.price_observed)
    "Reported" -> stringResource(R.string.price_reported)
    "Estimated" -> stringResource(R.string.price_estimated)
    else -> confidence
}

/** "2026-12-28" of "2026-12-28T10:00:00Z". */
private const val DATE_LENGTH = 10
