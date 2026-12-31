package com.zaftech.mizan.ui.recipes

import androidx.activity.compose.BackHandler
import androidx.annotation.StringRes
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.lazy.itemsIndexed
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.focus.FocusRequester
import androidx.compose.ui.focus.focusRequester
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.input.KeyboardCapitalization
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.api.Food
import com.zaftech.mizan.ui.ErrorNote
import com.zaftech.mizan.ui.HairRule
import com.zaftech.mizan.ui.IconAction
import com.zaftech.mizan.ui.LinkRow
import com.zaftech.mizan.ui.ListPage
import com.zaftech.mizan.ui.LoadingRows
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.NumberField
import com.zaftech.mizan.ui.PrimaryButton
import com.zaftech.mizan.ui.RemoveDialog
import com.zaftech.mizan.ui.Rule
import com.zaftech.mizan.ui.SecondaryButton
import com.zaftech.mizan.ui.SectionHeader
import com.zaftech.mizan.ui.atEdge
import com.zaftech.mizan.ui.figure
import com.zaftech.mizan.ui.foods.FoodsState
import com.zaftech.mizan.ui.typedAmount
import com.zaftech.mizan.ui.typedFigure

@Composable
fun EditRecipeScreen(
    state: EditRecipeState,
    foods: FoodsState,
    isNew: Boolean,
    onBack: () -> Unit,
    onChange: ((RecipeForm) -> RecipeForm) -> Unit,
    onSearch: (String) -> Unit,
    onSave: () -> Unit,
) {
    var picking by rememberSaveable { mutableStateOf(false) }
    var leaving by remember { mutableStateOf(false) }
    val leave = { if (state.changed) leaving = true else onBack() }
    BackHandler(enabled = state.changed && !picking, onBack = leave)
    if (picking) {
        BackHandler { picking = false }
        return IngredientPicker(
            foods,
            onSearch,
            onBack = { picking = false },
            onPick = { row ->
                onChange { it.copy(ingredients = it.ingredients + row) }
                onSearch("")
                picking = false
            },
        )
    }
    val form = state.form
    // The row that Enter began, which takes the keyboard once it is there.
    var begun by remember { mutableStateOf<String?>(null) }

    ListPage(
        stringResource(if (isNew) R.string.new_recipe else R.string.edit_recipe),
        leave,
        bottom = {
            state.error?.let { ErrorNote(it) }
            if (state.changed) form.missing?.let { MutedText(stringResource(it.text), Modifier.padding(bottom = 8.dp)) }
            PrimaryButton(
                stringResource(if (state.busy) R.string.saving_food else R.string.save_recipe),
                onSave,
                Modifier.fillMaxWidth(),
                enabled = form.missing == null && !state.busy,
            )
        },
    ) {
        item("about") { About(form, onChange) }
        item("ingredients") { Heading(R.string.ingredients) }
        items(form.ingredients, key = { it.key }) { row -> IngredientLine(row, onChange) }
        item("add-ingredient") {
            SecondaryButton(stringResource(R.string.add_ingredient), { picking = true }, Modifier.padding(top = 12.dp))
        }
        item("steps") {
            Heading(R.string.steps)
            MutedText(stringResource(R.string.steps_hint), Modifier.padding(bottom = 4.dp))
        }
        val numbers = numbers(form.steps)
        itemsIndexed(form.steps, key = { _, row -> row.key }) { index, row ->
            StepLine(
                row,
                numbers[index],
                index,
                form.steps.lastIndex,
                begins = begun == row.key,
                onBegun = { begun = null },
                onText = { text ->
                    val next = form.steps.changeText(row.key, text)
                    if (next.size > form.steps.size) begun = next[index + next.size - form.steps.size].key
                    onChange { it.copy(steps = next) }
                },
                onSteps = { change -> onChange { it.copy(steps = change(it.steps)) } },
            )
        }
        item("add-step") {
            Row(Modifier.padding(top = 12.dp), horizontalArrangement = Arrangement.spacedBy(12.dp)) {
                val add = { isPart: Boolean ->
                    val row = StepRow(isPart, "")
                    begun = row.key
                    onChange { it.copy(steps = it.steps + row) }
                }
                SecondaryButton(stringResource(R.string.add_step), { add(false) })
                SecondaryButton(stringResource(R.string.add_part), { add(true) })
            }
        }
        item("rest") { Rest(form, onChange) }
    }

    if (leaving) {
        RemoveDialog(
            stringResource(R.string.discard_changes_title),
            stringResource(R.string.discard_changes_body),
            onConfirm = onBack,
            onDismiss = { leaving = false },
            confirm = stringResource(R.string.discard),
        )
    }
}

@Composable
private fun Heading(@StringRes name: Int) = Column {
    Rule(Modifier.padding(top = 24.dp))
    SectionHeader(stringResource(name))
}

@Composable
private fun Words(
    text: String,
    onChange: (String) -> Unit,
    label: String,
    modifier: Modifier = Modifier,
    singleLine: Boolean = false,
    hint: String? = null,
    keyboard: KeyboardOptions = KeyboardOptions(KeyboardCapitalization.Sentences),
) = OutlinedTextField(
    text,
    onChange,
    modifier.fillMaxWidth(),
    label = { Text(label) },
    supportingText = hint?.let { { Text(it) } },
    singleLine = singleLine,
    keyboardOptions = keyboard,
)

@Composable
private fun About(form: RecipeForm, onChange: ((RecipeForm) -> RecipeForm) -> Unit) {
    Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
        Words(form.title, { text -> onChange { it.copy(title = text.take(255)) } }, stringResource(R.string.name), singleLine = true)
        Words(form.description, { text -> onChange { it.copy(description = text) } }, optional(R.string.description))
        Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            NumberField(
                form.servings, { text -> onChange { it.copy(servings = text) } }, stringResource(R.string.amount_servings), Modifier.weight(1f),
            )
            NumberField(form.prep, { text -> onChange { it.copy(prep = text) } }, stringResource(R.string.prep_minutes), Modifier.weight(1f))
            NumberField(form.cook, { text -> onChange { it.copy(cook = text) } }, stringResource(R.string.cook_minutes), Modifier.weight(1f))
        }
    }
}

@Composable
private fun optional(@StringRes label: Int) = stringResource(R.string.optional_field, stringResource(label))

@Composable
private fun IngredientLine(row: IngredientRow, onChange: ((RecipeForm) -> RecipeForm) -> Unit) {
    val name = if (row.foodId == null) row.text else row.name
    Column {
        if (row.foodId != null) HairRule()
        Row(
            Modifier.padding(vertical = 4.dp),
            horizontalArrangement = Arrangement.spacedBy(8.dp),
            verticalAlignment = Alignment.CenterVertically,
        ) {
            if (row.foodId == null) {
                Words(row.text, { text -> onChange { it.changeLine(row.key, text) } }, stringResource(R.string.ingredient), Modifier.weight(1f))
            } else {
                Column(Modifier.weight(1f)) {
                    Text(row.name, style = MaterialTheme.typography.labelLarge)
                    listOfNotNull(row.was?.section, row.was?.detail ?: row.was?.note).takeIf { it.isNotEmpty() }?.let {
                        MutedText(it.joinToString(" · "))
                    }
                }
                NumberField(
                    row.amount,
                    { text ->
                        onChange { form -> form.copy(ingredients = form.ingredients.map { if (it.key == row.key) it.copy(amount = text) else it }) }
                    },
                    row.unit,
                    Modifier.width(112.dp),
                )
            }
            IconAction(
                R.drawable.ic_x,
                stringResource(R.string.remove_named, name),
                { onChange { form -> form.copy(ingredients = form.ingredients.filterNot { it.key == row.key }) } },
                Modifier.atEdge(),
            )
        }
    }
}

@Composable
private fun StepLine(
    row: StepRow,
    number: Int?,
    index: Int,
    last: Int,
    begins: Boolean,
    onBegun: () -> Unit,
    onText: (String) -> Unit,
    onSteps: ((List<StepRow>) -> List<StepRow>) -> Unit,
) {
    val focus = remember { FocusRequester() }
    LaunchedEffect(begins) {
        if (begins) {
            focus.requestFocus()
            onBegun()
        }
    }
    val label = if (number == null) stringResource(R.string.part_name) else stringResource(R.string.step_number, number)
    var open by remember { mutableStateOf(false) }

    @Composable
    fun Option(@StringRes name: Int, change: (List<StepRow>) -> List<StepRow>) = DropdownMenuItem({ Text(stringResource(name)) }, {
        open = false
        onSteps(change)
    })

    fun replaced(change: (StepRow) -> StepRow) = { rows: List<StepRow> -> rows.map { if (it.key == row.key) change(it) else it } }

    Row(horizontalArrangement = Arrangement.spacedBy(8.dp), verticalAlignment = Alignment.CenterVertically) {
        Words(
            row.text,
            onText,
            label,
            Modifier.weight(1f).focusRequester(focus).padding(vertical = 4.dp),
            hint = stringResource(R.string.step_estimated).takeIf { row.estimated },
        )
        Box(Modifier.atEdge()) {
            IconAction(R.drawable.ic_ellipsis_vertical, stringResource(R.string.more_for, label), { open = true })
            DropdownMenu(open, { open = false }) {
                if (index > 0) Option(R.string.up) { rows -> rows.move(rows.indexOfFirst { it.key == row.key }, -1) }
                if (index < last) Option(R.string.down) { rows -> rows.move(rows.indexOfFirst { it.key == row.key }, 1) }
                if (row.isPart) {
                    Option(R.string.make_step, replaced { it.copy(isPart = false) })
                } else {
                    Option(if (row.estimated) R.string.mark_from_source else R.string.mark_estimated, replaced { it.copy(estimated = !it.estimated) })
                    if (row.text.length <= PART_LIMIT) Option(R.string.make_part, replaced { it.copy(isPart = true, estimated = false) })
                }
                Option(R.string.remove) { rows -> rows.filterNot { it.key == row.key } }
            }
        }
    }
}

@Composable
private fun Rest(form: RecipeForm, onChange: ((RecipeForm) -> RecipeForm) -> Unit) {
    Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
        Heading(R.string.notes)
        Words(form.notes, { text -> onChange { it.copy(notes = text) } }, optional(R.string.notes), hint = stringResource(R.string.one_per_line))
        Heading(R.string.sources)
        Words(
            form.sources,
            { text -> onChange { it.copy(sources = text) } },
            optional(R.string.source_links),
            hint = stringResource(R.string.one_per_line),
            keyboard = KeyboardOptions(keyboardType = KeyboardType.Uri),
        )
        Heading(R.string.in_one_serving)
        MutedText(stringResource(R.string.stated_nutrition_hint))
        StatedNutrients.forEach { nutrient ->
            val name = stringResource(nutrient.label)
            val text = form.nutrition[nutrient].orEmpty()
            NumberField(
                text,
                { typed -> onChange { it.copy(nutrition = it.nutrition + (nutrient to typed)) } },
                nutrient.unit?.let { stringResource(it, name) } ?: name,
                Modifier.fillMaxWidth(),
                stringResource(R.string.not_a_figure).takeIf { text.isNotBlank() && typedFigure(text) == null },
            )
        }
    }
}

/** A food, whose nutrition then counts, or a line of words, such as "salt to taste". */
@Composable
private fun IngredientPicker(foods: FoodsState, onSearch: (String) -> Unit, onBack: () -> Unit, onPick: (IngredientRow) -> Unit) {
    val words = foods.query.trim()
    ListPage(stringResource(R.string.add_ingredient), onBack) {
        item("search") {
            OutlinedTextField(
                foods.query,
                onSearch,
                Modifier.fillMaxWidth().padding(bottom = 8.dp),
                label = { Text(stringResource(R.string.search_foods_only)) },
                singleLine = true,
            )
        }
        if (words.isNotEmpty()) {
            item("words") {
                LinkRow(
                    stringResource(R.string.add_words, words),
                    stringResource(R.string.add_words_detail),
                    { onPick(IngredientRow(null, text = words)) },
                    opens = false,
                )
            }
        }
        foods.error?.let { error -> item("error") { ErrorNote(error, onRetry = { onSearch(foods.query) }) } }
        val found = foods.foods
        when {
            found == null -> if (foods.error == null) item("loading") { LoadingRows() }
            found.isEmpty() -> item("none") { MutedText(stringResource(R.string.no_food_matches), Modifier.padding(top = 12.dp)) }
            else -> items(found, key = Food::id) { food ->
                LinkRow(
                    food.name,
                    food.brand.orEmpty(),
                    { onPick(IngredientRow(food.id, food.name)) },
                    trailing = stringResource(R.string.kcal_per_100g, figure(food.caloriesPer100g)),
                    opens = false,
                )
            }
        }
    }
}
