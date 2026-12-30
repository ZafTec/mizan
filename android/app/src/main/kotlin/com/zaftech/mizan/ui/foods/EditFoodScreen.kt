package com.zaftech.mizan.ui.foods

import androidx.annotation.StringRes
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.unit.dp
import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewModelScope
import com.zaftech.mizan.R
import com.zaftech.mizan.api.Food
import com.zaftech.mizan.api.IdempotencyKey
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.api.SaveFood
import com.zaftech.mizan.ui.Choices
import com.zaftech.mizan.ui.ErrorNote
import com.zaftech.mizan.ui.FormPage
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.NumberField
import com.zaftech.mizan.ui.PrimaryButton
import com.zaftech.mizan.ui.SectionHeader
import com.zaftech.mizan.ui.typed
import com.zaftech.mizan.ui.typedFigure
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch
import java.io.IOException

/** What 100 g of a food holds, in the order of a label. */
enum class Nutrient(@param:StringRes val label: Int, @param:StringRes val unit: Int?, val required: Boolean, val of: (Food) -> Double?) {
    Calories(R.string.calories_field, null, true, Food::caloriesPer100g),
    Protein(R.string.protein, R.string.field_grams, true, Food::proteinPer100g),
    Carbs(R.string.carbs, R.string.field_grams, true, Food::carbsPer100g),
    Fat(R.string.fat, R.string.field_grams, true, Food::fatPer100g),
    Fiber(R.string.fiber, R.string.field_grams, false, Food::fiberPer100g),
    Sugar(R.string.sugar, R.string.field_grams, false, Food::sugarPer100g),
    Sodium(R.string.sodium, R.string.field_milligrams, false, Food::sodiumPer100g),
}

data class FoodForm(
    val name: String = "",
    val brand: String = "",
    val barcode: String = "",
    val nutrients: Map<Nutrient, String> = emptyMap(),
    val servingSize: String = "100",
    val servingUnit: String = "g",
) {
    fun isWrong(nutrient: Nutrient): Boolean = nutrients[nutrient].orEmpty().let { it.isNotBlank() && typedFigure(it) == null }

    /** Null while something is missing or wrong. A figure that a label leaves out stays unknown, not zero. */
    fun food(): SaveFood? {
        val figures = nutrients.mapValues { typedFigure(it.value) }
        val size = typedFigure(servingSize)?.takeIf { it > 0 }
        if (name.isBlank() || size == null || Nutrient.entries.any { isWrong(it) || (it.required && figures[it] == null) }) return null
        return SaveFood(
            name = name.trim(),
            brand = brand.trim().ifEmpty { null },
            barcode = barcode.trim().ifEmpty { null },
            caloriesPer100g = figures.getValue(Nutrient.Calories)!!,
            proteinPer100g = figures.getValue(Nutrient.Protein)!!,
            carbsPer100g = figures.getValue(Nutrient.Carbs)!!,
            fatPer100g = figures.getValue(Nutrient.Fat)!!,
            fiberPer100g = figures[Nutrient.Fiber],
            sugarPer100g = figures[Nutrient.Sugar],
            sodiumPer100g = figures[Nutrient.Sodium],
            servingSize = size,
            servingUnit = servingUnit,
        )
    }

    companion object {
        fun of(food: Food) = FoodForm(
            food.name,
            food.brand.orEmpty(),
            food.barcode.orEmpty(),
            Nutrient.entries.associateWith { typed(it.of(food)) },
            typed(food.servingSize),
            food.servingUnit,
        )
    }
}

data class EditFoodState(val form: FoodForm, val busy: Boolean = false, val error: IOException? = null, val saved: Food? = null)

/** Without a [food] it makes a new one, called [name] to begin with. */
class EditFoodViewModel(private val api: MizanApi, private val food: Food?, name: String) : ViewModel() {
    private val _state = MutableStateFlow(EditFoodState(food?.let(FoodForm::of) ?: FoodForm(name)))
    val state: StateFlow<EditFoodState> = _state.asStateFlow()

    private val key = IdempotencyKey<SaveFood>()

    fun change(form: FoodForm) = _state.update { it.copy(form = form) }

    fun save() {
        val typed = _state.value.form.food() ?: return
        if (_state.value.busy || _state.value.saved != null) return
        _state.update { it.copy(busy = true, error = null) }
        viewModelScope.launch {
            try {
                val id = if (food == null) {
                    api.createFood(typed, key.of(typed)).also { key.done() }
                } else {
                    food.id.also { api.changeFood(it, typed) }
                }
                _state.update { it.copy(saved = Food(id, typed.name, typed.brand, typed.servingSize, typed.servingUnit, typed.caloriesPer100g)) }
            } catch (e: IOException) {
                _state.update { it.copy(error = e) }
            } finally {
                _state.update { it.copy(busy = false) }
            }
        }
    }
}

@Composable
fun EditFoodScreen(state: EditFoodState, isNew: Boolean, onBack: () -> Unit, onChange: (FoodForm) -> Unit, onSave: () -> Unit) {
    val form = state.form
    FormPage(
        stringResource(if (isNew) R.string.add_food else R.string.edit_food),
        onBack,
        bottom = {
            state.error?.let { ErrorNote(it) }
            PrimaryButton(
                stringResource(if (state.busy) R.string.saving_food else R.string.save_food),
                onSave,
                Modifier.fillMaxWidth(),
                enabled = form.food() != null && !state.busy,
            )
        },
    ) {
        if (isNew) MutedText(stringResource(R.string.only_you_see_it))
        Words(form.name, { onChange(form.copy(name = it)) }, R.string.food_name)
        Words(form.brand, { onChange(form.copy(brand = it)) }, R.string.brand_optional)

        SectionHeader(stringResource(R.string.in_100g), Modifier.padding(top = 16.dp))
        Nutrient.entries.forEach { nutrient ->
            val name = stringResource(nutrient.label)
            val label = nutrient.unit?.let { stringResource(it, name) } ?: name
            NumberField(
                form.nutrients[nutrient].orEmpty(),
                { onChange(form.copy(nutrients = form.nutrients + (nutrient to it))) },
                if (nutrient.required) label else stringResource(R.string.optional_field, label),
                Modifier.fillMaxWidth(),
                stringResource(R.string.not_a_figure).takeIf { form.isWrong(nutrient) },
            )
        }

        SectionHeader(stringResource(R.string.serving), Modifier.padding(top = 16.dp)) {
            Choices(ServingUnits, form.servingUnit, { it }, { onChange(form.copy(servingUnit = it)) })
        }
        NumberField(
            form.servingSize,
            { onChange(form.copy(servingSize = it)) },
            stringResource(R.string.serving_size, form.servingUnit),
            Modifier.fillMaxWidth(),
        )
        Words(form.barcode, { onChange(form.copy(barcode = it)) }, R.string.barcode_optional, KeyboardType.Number, ImeAction.Done)
    }
}

@Composable
private fun Words(
    text: String,
    onChange: (String) -> Unit,
    @StringRes label: Int,
    keyboard: KeyboardType = KeyboardType.Text,
    next: ImeAction = ImeAction.Next,
) {
    OutlinedTextField(
        text,
        onChange,
        Modifier.fillMaxWidth(),
        label = { Text(stringResource(label)) },
        singleLine = true,
        keyboardOptions = KeyboardOptions(keyboardType = keyboard, imeAction = next),
    )
}

private val ServingUnits = listOf("g", "ml")
