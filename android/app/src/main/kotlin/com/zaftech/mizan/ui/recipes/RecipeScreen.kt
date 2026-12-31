package com.zaftech.mizan.ui.recipes

import androidx.annotation.StringRes
import androidx.compose.foundation.Image
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.aspectRatio
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.widthIn
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.draw.clip
import androidx.compose.ui.graphics.ImageBitmap
import androidx.compose.ui.layout.ContentScale
import androidx.compose.ui.res.pluralStringResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.api.RecipeDetails
import com.zaftech.mizan.api.RecipeIngredient
import com.zaftech.mizan.api.RecipeSource
import com.zaftech.mizan.ui.HairRule
import com.zaftech.mizan.ui.IconAction
import com.zaftech.mizan.ui.LinkRow
import com.zaftech.mizan.ui.Loaded
import com.zaftech.mizan.ui.LoadedPage
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.NumberField
import com.zaftech.mizan.ui.PrimaryButton
import com.zaftech.mizan.ui.QuietButton
import com.zaftech.mizan.ui.RemoveDialog
import com.zaftech.mizan.ui.Rule
import com.zaftech.mizan.ui.SecondaryButton
import com.zaftech.mizan.ui.SectionHeader
import com.zaftech.mizan.ui.figure
import com.zaftech.mizan.ui.measured
import com.zaftech.mizan.ui.typedAmount

class RecipeActions(
    val onBack: () -> Unit,
    val onRefresh: () -> Unit,
    val onLog: (RecipeDetails) -> Unit,
    val onCook: (RecipeDetails) -> Unit,
    val onPin: () -> Unit,
    val onShare: (RecipeDetails) -> Unit,
    val onEdit: (RecipeDetails) -> Unit,
    val onSaveAsFood: (Double) -> Unit,
    val onDelete: () -> Unit,
    val onSource: (String) -> Unit,
)

/** [isCooking] is true while the person has a place or a timer in the recipe. */
@Composable
fun RecipeScreen(state: Loaded<ShownRecipe>, picture: ImageBitmap?, isCooking: Boolean, actions: RecipeActions) {
    var deleting by rememberSaveable { mutableStateOf(false) }
    var weighing by rememberSaveable { mutableStateOf(false) }
    val recipe = state.value?.recipe
    LoadedPage(
        recipe?.title ?: stringResource(R.string.recipe),
        state,
        actions.onBack,
        actions.onRefresh,
        bottom = recipe?.let { { Next(it, isCooking, actions) } },
        trailing = { (shown) ->
            IconAction(
                if (shown.isFavorited) R.drawable.ic_pin_off else R.drawable.ic_pin,
                stringResource(if (shown.isFavorited) R.string.unpin else R.string.pin),
                actions.onPin,
            )
            if (shown.isPublic || shown.isOwner) {
                Options(shown, actions, onWeigh = { weighing = true }, onDelete = { deleting = true })
            }
        },
    ) { (shown, savedAsFood) ->
        item("about") { About(shown, picture, savedAsFood) }
        item("nutrition") { Nutrition(shown) }
        item("ingredients") { Ingredients(shown.ingredients) }
        if (shown.steps.isNotEmpty()) item("steps") { Steps(shown) }
        if (shown.notes.isNotEmpty()) item("notes") { Notes(shown.notes) }
        if (shown.sources.isNotEmpty()) item("sources") { Sources(shown.sources, actions.onSource) }
    }
    if (deleting) {
        RemoveDialog(
            stringResource(R.string.delete_recipe_title),
            stringResource(R.string.delete_recipe_body),
            onConfirm = {
                deleting = false
                actions.onDelete()
            },
            onDismiss = { deleting = false },
            confirm = stringResource(R.string.delete),
        )
    }
    if (weighing) {
        WeighDialog(
            onSave = {
                weighing = false
                actions.onSaveAsFood(it)
            },
            onDismiss = { weighing = false },
        )
    }
}

@Composable
private fun Next(recipe: RecipeDetails, isCooking: Boolean, actions: RecipeActions) {
    val log = stringResource(R.string.log_recipe)
    if (recipe.steps.isEmpty()) return PrimaryButton(log, { actions.onLog(recipe) }, Modifier.fillMaxWidth())
    Row(horizontalArrangement = Arrangement.spacedBy(12.dp)) {
        SecondaryButton(log, { actions.onLog(recipe) }, Modifier.weight(1f))
        PrimaryButton(
            stringResource(if (isCooking) R.string.keep_cooking else R.string.cook),
            { actions.onCook(recipe) },
            Modifier.weight(1f),
        )
    }
}

@Composable
private fun Options(recipe: RecipeDetails, actions: RecipeActions, onWeigh: () -> Unit, onDelete: () -> Unit) {
    var open by rememberSaveable { mutableStateOf(false) }
    @Composable
    fun Option(@StringRes name: Int, onClick: () -> Unit) = DropdownMenuItem({ Text(stringResource(name)) }, {
        open = false
        onClick()
    })
    Box {
        IconAction(R.drawable.ic_ellipsis_vertical, stringResource(R.string.more_for, recipe.title), { open = true })
        DropdownMenu(open, { open = false }) {
            // Nobody else can open the link of a recipe that is not public.
            if (recipe.isPublic) Option(R.string.share) { actions.onShare(recipe) }
            if (recipe.isOwner) {
                Option(R.string.edit) { actions.onEdit(recipe) }
                Option(R.string.use_as_ingredient, onWeigh)
                Option(R.string.delete, onDelete)
            }
        }
    }
}

@Composable
private fun About(recipe: RecipeDetails, picture: ImageBitmap?, savedAsFood: Boolean) {
    Column(verticalArrangement = Arrangement.spacedBy(12.dp)) {
        if (savedAsFood) Text(stringResource(R.string.saved_as_ingredient), color = MaterialTheme.colorScheme.primary)
        if (picture != null) {
            Image(
                picture,
                null,
                Modifier.fillMaxWidth().aspectRatio(16f / 9f).clip(MaterialTheme.shapes.small),
                contentScale = ContentScale.Crop,
            )
        }
        MutedText(
            listOfNotNull(
                pluralStringResource(R.plurals.serves, recipe.servings, recipe.servings),
                recipe.prepTimeMinutes?.takeIf { it > 0 }?.let { stringResource(R.string.prep_time, lengthText(it * 60)) },
                recipe.cookTimeMinutes?.takeIf { it > 0 }?.let { stringResource(R.string.cook_time, lengthText(it * 60)) },
            ).joinToString(" · "),
        )
        recipe.description?.takeIf { it.isNotBlank() }?.let { Text(it) }
    }
}

@Composable
private fun Nutrition(recipe: RecipeDetails) {
    val nutrition = recipe.nutrition
    Column {
        Rule(Modifier.padding(top = 20.dp))
        SectionHeader(stringResource(R.string.in_one_serving)) {
            nutrition?.caloriesPerServing?.let {
                Text(stringResource(R.string.kcal, figure(it)), style = MaterialTheme.typography.titleLarge)
            }
        }
        if (nutrition?.caloriesPerServing != null) {
            Figure(R.string.protein, nutrition.proteinGrams)
            Figure(R.string.carbs, nutrition.carbsGrams)
            Figure(R.string.fat, nutrition.fatGrams)
            Figure(R.string.fiber, nutrition.fiberGrams)
            nutrition.proteinCalorieRatio?.let { Line(stringResource(R.string.protein_share), stringResource(R.string.percent, figure(it))) }
        }
        val remark = when {
            recipe.nutritionSource == "retained" -> stringResource(R.string.nutrition_from_source)
            recipe.unresolvedIngredients.isNotEmpty() ->
                stringResource(R.string.nutrition_missing, recipe.unresolvedIngredients.joinToString(", "))
            recipe.unmeasuredIngredients.isNotEmpty() -> stringResource(R.string.seasonings_not_counted)
            else -> null
        }
        remark?.let { MutedText(it, Modifier.padding(top = 4.dp)) }
    }
}

@Composable
private fun Figure(@StringRes name: Int, grams: Double?) {
    if (grams != null) Line(stringResource(name), stringResource(R.string.grams, measured(grams)))
}

@Composable
private fun Line(name: String, value: String) {
    HairRule()
    Row(Modifier.padding(vertical = 10.dp).semantics(mergeDescendants = true) {}, horizontalArrangement = Arrangement.spacedBy(12.dp)) {
        Text(name, Modifier.weight(1f), style = MaterialTheme.typography.bodyMedium)
        Text(value, style = MaterialTheme.typography.labelLarge)
    }
}

/** Lines of one part stand together, in the order that the parts first appear; those without one come first. */
internal fun parts(ingredients: List<RecipeIngredient>): List<Pair<String?, List<RecipeIngredient>>> =
    ingredients.groupBy { it.section }.toList().sortedBy { it.first != null }

@Composable
internal fun Ingredients(ingredients: List<RecipeIngredient>, modifier: Modifier = Modifier) {
    Column(modifier) {
        Rule(Modifier.padding(top = 20.dp))
        SectionHeader(stringResource(R.string.ingredients))
        parts(ingredients).forEach { (part, lines) ->
            part?.let { PartName(it) }
            lines.forEach { Ingredient(it) }
        }
    }
}

@Composable
private fun Ingredient(line: RecipeIngredient) {
    val amount = line.amount?.let { stringResource(R.string.named_value, measured(it), line.unit.orEmpty()).trim() } ?: line.note.orEmpty()
    HairRule()
    Row(Modifier.padding(vertical = 10.dp).semantics(mergeDescendants = true) {}, horizontalArrangement = Arrangement.spacedBy(12.dp)) {
        Column(Modifier.weight(1f)) {
            Text(line.name.ifEmpty { line.ingredientText.orEmpty() }, style = MaterialTheme.typography.bodyMedium)
            line.detail?.let { MutedText(it) }
        }
        Text(amount, Modifier.widthIn(max = 160.dp), textAlign = TextAlign.End, style = MaterialTheme.typography.labelLarge)
    }
}

@Composable
internal fun PartName(name: String) =
    Text(name, Modifier.padding(top = 16.dp, bottom = 8.dp), style = MaterialTheme.typography.labelLarge)

@Composable
private fun Steps(recipe: RecipeDetails) {
    val allEstimated = recipe.steps.all { it.estimated }
    Column {
        Rule(Modifier.padding(top = 20.dp))
        SectionHeader(stringResource(R.string.steps))
        if (allEstimated) MutedText(stringResource(R.string.steps_estimated), Modifier.padding(bottom = 8.dp))
        recipe.steps.forEachIndexed { index, step ->
            if (step.section != null && step.section != recipe.steps.getOrNull(index - 1)?.section) PartName(step.section)
            HairRule()
            Row(
                Modifier.padding(vertical = 12.dp).semantics(mergeDescendants = true) {},
                horizontalArrangement = Arrangement.spacedBy(12.dp),
            ) {
                Text(figure(index + 1), Modifier.widthIn(min = 24.dp), style = MaterialTheme.typography.titleLarge)
                Column(Modifier.weight(1f)) {
                    Text(step.text)
                    if (step.estimated && !allEstimated) MutedText(stringResource(R.string.step_estimated))
                }
            }
        }
    }
}

@Composable
internal fun Notes(notes: List<String>, modifier: Modifier = Modifier) {
    Column(modifier) {
        Rule(Modifier.padding(top = 20.dp))
        SectionHeader(stringResource(R.string.notes))
        notes.forEach { Text(it, Modifier.padding(bottom = 8.dp)) }
    }
}

@Composable
private fun Sources(sources: List<RecipeSource>, onOpen: (String) -> Unit) {
    Column {
        Rule(Modifier.padding(top = 20.dp))
        SectionHeader(stringResource(R.string.sources))
        sources.forEach {
            val site = it.siteName ?: it.site
            LinkRow(it.label ?: site ?: it.url, if (it.label != null) site.orEmpty() else "", { onOpen(it.url) })
        }
    }
}

@Composable
private fun WeighDialog(onSave: (Double) -> Unit, onDismiss: () -> Unit) {
    var grams by rememberSaveable { mutableStateOf("") }
    val weight = typedAmount(grams)
    AlertDialog(
        onDismissRequest = onDismiss,
        title = { Text(stringResource(R.string.use_as_ingredient), style = MaterialTheme.typography.titleLarge) },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(12.dp)) {
                Text(stringResource(R.string.batch_lead))
                NumberField(grams, { grams = it }, stringResource(R.string.batch_weight), Modifier.fillMaxWidth())
            }
        },
        confirmButton = {
            // Nothing happens until there is a weight.
            QuietButton(stringResource(R.string.save_ingredient), { weight?.let(onSave) })
        },
        dismissButton = { QuietButton(stringResource(R.string.cancel), onDismiss) },
        shape = MaterialTheme.shapes.small,
    )
}

/** "1 h 30 min", "40 min" or "30 s". */
@Composable
internal fun lengthText(seconds: Int): String = listOfNotNull(
    (seconds / 3600).takeIf { it > 0 }?.let { stringResource(R.string.hours, it) },
    (seconds % 3600 / 60).takeIf { it > 0 }?.let { stringResource(R.string.minutes, it) },
    (seconds % 60).takeIf { it > 0 }?.let { stringResource(R.string.seconds, it) },
).joinToString(" ")
