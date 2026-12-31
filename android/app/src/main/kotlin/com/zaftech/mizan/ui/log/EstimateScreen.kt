package com.zaftech.mizan.ui.log

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ColumnScope
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.offset
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.lazy.items
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.api.ApiException
import com.zaftech.mizan.ui.Choices
import com.zaftech.mizan.ui.ErrorNote
import com.zaftech.mizan.ui.HairRule
import com.zaftech.mizan.ui.IconAction
import com.zaftech.mizan.ui.ListPage
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.NumberCell
import com.zaftech.mizan.ui.PrimaryButton
import com.zaftech.mizan.ui.QuietButton
import com.zaftech.mizan.ui.SecondaryButton
import com.zaftech.mizan.ui.atEdge
import com.zaftech.mizan.ui.figure
import com.zaftech.mizan.ui.mealName

class EstimateActions(
    val onBack: () -> Unit,
    val onRetry: () -> Unit,
    val onMealType: (String) -> Unit,
    val onAmount: (id: String, amount: Double?) -> Unit,
    val onRemove: (id: String) -> Unit,
    val onDeletePhoto: () -> Unit,
    val onSave: () -> Unit,
)

/** What the assistant made of a meal, for the person to correct and log. */
@Composable
fun EstimateScreen(state: EstimateState, actions: EstimateActions) {
    val meal = state.meal
    val bottom: @Composable (ColumnScope.() -> Unit)? =
        if (meal == null || meal.rows.isEmpty()) null else ({ Total(state, meal, actions.onSave) })
    ListPage(stringResource(R.string.check_meal), actions.onBack, bottom = bottom) {
        when {
            meal == null && state.error == null -> item("working") {
                MutedText(stringResource(R.string.working_it_out), Modifier.semantics { liveRegion = LiveRegionMode.Polite })
            }

            meal == null -> item("failed") {
                state.error?.let { error ->
                    // Asking again cannot help before the allowance is back.
                    val spent = (error as? ApiException)?.code == "ai_quota_exceeded"
                    ErrorNote(error, onRetry = actions.onRetry.takeUnless { spent })
                }
                SecondaryButton(stringResource(R.string.search_instead), actions.onBack)
            }

            meal.nothingFound -> item("nothing") {
                Text(stringResource(R.string.no_food_in_it), style = MaterialTheme.typography.labelLarge)
                meal.note?.let { MutedText(it, Modifier.padding(top = 4.dp)) }
                Photo(meal, actions.onDeletePhoto)
                SecondaryButton(stringResource(R.string.search_instead), actions.onBack, Modifier.padding(top = 12.dp))
            }

            else -> {
                item("meal") { Choices(MealTypes, meal.mealType, { mealName(it) }, actions.onMealType) }
                item("about") {
                    val sure = figure(meal.confidence * 100)
                    MutedText(
                        stringResource(if (meal.fromPhoto) R.string.estimated_from_photo else R.string.estimated_from_words, sure),
                        Modifier.padding(top = 8.dp),
                    )
                    meal.note?.let { MutedText(it, Modifier.padding(top = 4.dp)) }
                    Photo(meal, actions.onDeletePhoto)
                }
                items(meal.rows, key = { it.id }) { row ->
                    val calories = state.preview?.lines?.find { it.key == row.id }?.calories
                    MealRowItem(row, calories, { actions.onAmount(row.id, it) }, { actions.onRemove(row.id) })
                }
                if (meal.rows.isEmpty()) item("empty") { MutedText(stringResource(R.string.nothing_left), Modifier.padding(top = 12.dp)) }
            }
        }
    }
}

@Composable
private fun Photo(meal: EstimatedMeal, onDelete: () -> Unit) {
    if (meal.photoDeleted) {
        MutedText(stringResource(R.string.photo_deleted), Modifier.padding(top = 4.dp))
    } else if (meal.imageUrl != null) {
        Row(verticalAlignment = Alignment.CenterVertically) {
            MutedText(stringResource(R.string.photo_kept), Modifier.weight(1f, fill = false))
            IconAction(R.drawable.ic_trash, stringResource(R.string.delete_photo), onDelete)
        }
    }
}

@Composable
private fun MealRowItem(row: MealRow, calories: Double?, onAmount: (Double?) -> Unit, onRemove: () -> Unit) {
    val unit = stringResource(
        when (row.unit) {
            AmountUnit.Grams -> R.string.unit_grams
            AmountUnit.Millilitres -> R.string.unit_ml
            AmountUnit.Servings -> R.string.unit_servings
        },
    )
    Column(Modifier.padding(top = 8.dp)) {
        HairRule()
        Row(verticalAlignment = Alignment.CenterVertically) {
            Column(Modifier.weight(1f).padding(vertical = 8.dp)) {
                Text(row.name, style = MaterialTheme.typography.labelLarge)
                val kind = stringResource(
                    when {
                        row.recipeId != null -> R.string.your_recipe
                        row.hydrationOnly -> R.string.counts_as_water
                        row.known -> R.string.food
                        else -> R.string.estimated
                    },
                )
                MutedText(listOfNotNull(kind, calories?.let { stringResource(R.string.kcal, figure(it)) }).joinToString(" · "))
            }
            IconAction(R.drawable.ic_x, stringResource(R.string.remove_named, row.name), onRemove, Modifier.atEdge())
        }
        Row(horizontalArrangement = Arrangement.spacedBy(8.dp), verticalAlignment = Alignment.CenterVertically) {
            NumberCell(
                row.amount,
                onAmount,
                stringResource(R.string.amount_of, row.name, unit),
                Modifier.width(96.dp),
                whole = row.unit == AmountUnit.Millilitres,
                max = if (row.unit == AmountUnit.Millilitres) MAX_DRINK_ML else 10_000.0,
            )
            Text(unit, style = MaterialTheme.typography.bodyMedium)
            if (row.amount == null && row.unit == AmountUnit.Millilitres) {
                MutedText(stringResource(R.string.how_much_drunk), Modifier.weight(1f))
            }
        }
        if (row.amount == null && row.unit == AmountUnit.Millilitres) {
            Row(Modifier.offset(x = (-12).dp)) {
                QuietButton(stringResource(R.string.glass, figure(GLASS_ML)), { onAmount(GLASS_ML) })
                QuietButton(stringResource(R.string.bottle, figure(BOTTLE_ML)), { onAmount(BOTTLE_ML) })
            }
        }
    }
}

/** What the whole meal comes to, and logging it. */
@Composable
private fun Total(state: EstimateState, meal: EstimatedMeal, onSave: () -> Unit) {
    if (state.error != null) {
        ErrorNote(state.error)
        if (meal.partlyLogged) MutedText(stringResource(R.string.partly_logged), Modifier.padding(bottom = 8.dp))
    }
    // Holds its height while a new answer is on its way, so the button does not jump.
    Column(Modifier.heightIn(min = 56.dp)) {
        state.preview?.let { preview ->
            Text(stringResource(R.string.kcal, figure(preview.calories)), style = MaterialTheme.typography.titleLarge)
            MutedText(
                stringResource(R.string.macros, figure(preview.proteinGrams), figure(preview.carbsGrams), figure(preview.fatGrams)),
            )
        }
    }
    PrimaryButton(
        stringResource(if (state.saving) R.string.logging else R.string.log_food),
        onSave,
        Modifier.fillMaxWidth().padding(top = 8.dp),
        enabled = !state.saving && meal.rows.all { it.ready },
    )
}

private const val GLASS_ML = 250.0
private const val BOTTLE_ML = 500.0
