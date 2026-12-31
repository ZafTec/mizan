package com.zaftech.mizan.ui.recipes

import androidx.annotation.StringRes
import com.zaftech.mizan.R
import com.zaftech.mizan.api.RecipeDetails
import com.zaftech.mizan.api.RecipeIngredient
import com.zaftech.mizan.api.RecipeStep
import com.zaftech.mizan.api.SaveIngredient
import com.zaftech.mizan.api.SaveRecipe
import com.zaftech.mizan.api.SaveSource
import com.zaftech.mizan.api.SaveStep
import com.zaftech.mizan.api.StatedNutrition
import com.zaftech.mizan.ui.foods.Nutrient
import com.zaftech.mizan.ui.typed
import com.zaftech.mizan.ui.typedAmount
import com.zaftech.mizan.ui.typedFigure
import java.util.UUID

/** A line of the steps: a step, or the name of the part that the steps under it belong to. */
data class StepRow(val isPart: Boolean, val text: String, val estimated: Boolean = false, val key: String = newKey())

/**
 * A line of the ingredients: an amount of a food, or, without one, the words in [text]. [was] is the line
 * as the recipe had it, whose words stay while nothing about it changes.
 */
data class IngredientRow(
    val foodId: String?,
    val name: String = "",
    val amount: String = "",
    val unit: String = "g",
    val text: String = "",
    val was: RecipeIngredient? = null,
    val key: String = newKey(),
) {
    fun save(): SaveIngredient? {
        if (foodId == null) {
            val words = text.trim().ifEmpty { return null }
            val same = was?.takeIf { it.line == words }
            return SaveIngredient(null, words, same?.amount, same?.unit)
        }
        val value = typedAmount(amount)
        if (was != null && amount == typed(was.amount)) return SaveIngredient(foodId, was.line, was.amount, was.unit)
        val part = was?.section?.let { "$it: " }.orEmpty()
        val detail = was?.detail?.let { ", $it" }.orEmpty()
        return SaveIngredient(foodId, "$part${typed(value)} $unit $name$detail", value, unit)
    }
}

private val RecipeIngredient.line get() = ingredientText?.ifEmpty { null } ?: foodName ?: name

/** Why a recipe cannot be saved yet. */
enum class Missing(@param:StringRes val text: Int) {
    Name(R.string.recipe_needs_name),
    Servings(R.string.recipe_needs_servings),
    Time(R.string.recipe_wrong_time),
    Ingredient(R.string.recipe_needs_ingredient),
    Amount(R.string.recipe_needs_amounts),
    Source(R.string.recipe_wrong_source),
    Nutrition(R.string.recipe_part_nutrition),
}

/** What a source may state for one serving. */
val StatedNutrients = listOf(Nutrient.Calories, Nutrient.Protein, Nutrient.Carbs, Nutrient.Fat, Nutrient.Fiber)

data class RecipeForm(
    val title: String = "",
    val description: String = "",
    val servings: String = "4",
    val prep: String = "",
    val cook: String = "",
    val ingredients: List<IngredientRow> = emptyList(),
    val steps: List<StepRow> = emptyList(),
    /** One on each line, as are the [sources]. */
    val notes: String = "",
    val sources: String = "",
    val nutrition: Map<Nutrient, String> = emptyMap(),
) {
    private val links get() = lines(sources)
    private val stated get() = nutrition.filterValues { it.isNotBlank() }

    val missing: Missing?
        get() = when {
            title.isBlank() -> Missing.Name
            whole(servings) == null -> Missing.Servings
            listOf(prep, cook).any { it.isNotBlank() && minutes(it) == null } -> Missing.Time
            ingredients.none { it.save() != null } -> Missing.Ingredient
            ingredients.any { it.foodId != null && it.was?.amount == null && typedAmount(it.amount) == null } -> Missing.Amount
            ingredients.any { it.foodId != null && it.amount.isNotBlank() && typedAmount(it.amount) == null } -> Missing.Amount
            links.any { !Link.matches(it) } -> Missing.Source
            stated.isNotEmpty() && StatedNutrients.any {
                val text = nutrition[it].orEmpty()
                if (text.isBlank()) it.required else typedFigure(text) == null
            } -> Missing.Nutrition
            else -> null
        }

    /** Null while something is [missing]. [recipe] is what the form began with, which keeps what is not on the form. */
    fun save(recipe: RecipeDetails?): SaveRecipe? {
        if (missing != null) return null
        val before = recipe?.let { of(it).nutrition }.orEmpty()
        val labels = recipe?.sources.orEmpty().associate { it.url to it.label }
        return SaveRecipe(
            id = recipe?.id,
            title = title.trim(),
            description = description.trim().ifEmpty { null },
            servings = whole(servings)!!,
            prepTimeMinutes = minutes(prep),
            cookTimeMinutes = minutes(cook),
            imageUrl = recipe?.imageUrl,
            isPublic = recipe?.isPublic == true,
            ingredients = ingredients.mapNotNull { it.save() },
            steps = stepsFrom(steps),
            notes = lines(notes),
            sources = links.map { SaveSource(it, labels[it]) },
            statedNutritionPerServing = if (stated.isEmpty() || nutrition == before) null else {
                fun value(nutrient: Nutrient) = typedFigure(nutrition[nutrient].orEmpty())
                StatedNutrition(
                    value(Nutrient.Calories)!!,
                    value(Nutrient.Protein)!!,
                    value(Nutrient.Carbs)!!,
                    value(Nutrient.Fat)!!,
                    value(Nutrient.Fiber).takeIf { nutrition[Nutrient.Fiber].orEmpty().isNotBlank() },
                )
            },
            clearStatedNutrition = if (stated.isEmpty() && before.values.any { it.isNotBlank() }) true else null,
        )
    }

    companion object {
        fun of(recipe: RecipeDetails) = RecipeForm(
            title = recipe.title,
            description = recipe.description.orEmpty(),
            servings = recipe.servings.toString(),
            prep = recipe.prepTimeMinutes?.toString().orEmpty(),
            cook = recipe.cookTimeMinutes?.toString().orEmpty(),
            ingredients = recipe.ingredients.map {
                IngredientRow(it.foodId, it.foodName ?: it.name, typed(it.amount), it.unit ?: "g", it.line, it)
            },
            steps = rowsFrom(recipe.steps),
            notes = recipe.notes.joinToString("\n"),
            sources = recipe.sources.joinToString("\n") { it.url },
            nutrition = recipe.nutrition?.takeIf { recipe.nutritionSource == "retained" }?.let {
                mapOf(
                    Nutrient.Calories to typed(it.caloriesPerServing),
                    Nutrient.Protein to typed(it.proteinGrams),
                    Nutrient.Carbs to typed(it.carbsGrams),
                    Nutrient.Fat to typed(it.fatGrams),
                    Nutrient.Fiber to typed(it.fiberGrams),
                )
            }.orEmpty(),
        )
    }
}

/** Text with line breaks, which a pasted list has, becomes one line of ingredients for each. */
fun RecipeForm.changeLine(key: String, text: String): RecipeForm = copy(
    ingredients = ingredients.flatMap { row ->
        when {
            row.key != key -> listOf(row)
            '\n' !in text -> listOf(row.copy(text = text))
            else -> rowsOf(text).mapIndexed { index, line -> if (index == 0) row.copy(text = line) else IngredientRow(null, text = line) }
        }
    },
)

fun rowsFrom(steps: List<RecipeStep>): List<StepRow> = steps.flatMapIndexed { index, step ->
    val before = steps.getOrNull(index - 1)
    // A step without a part after one that has a part starts a part without a name, or it would join the one above.
    val part = if (step.section != before?.section) listOf(StepRow(isPart = true, step.section.orEmpty())) else emptyList()
    part + StepRow(isPart = false, step.text, step.estimated)
}

/** A step belongs to the part named above it. Empty lines count for nothing. */
fun stepsFrom(rows: List<StepRow>): List<SaveStep> {
    var part: String? = null
    return rows.mapNotNull { row ->
        val text = row.text.trim()
        when {
            row.isPart -> null.also { part = text.ifEmpty { null } }
            text.isEmpty() -> null
            else -> SaveStep(text, part, row.estimated)
        }
    }
}

/**
 * The row with [key] now says [text]. At a line break the rest goes into rows of its own, so that Enter
 * begins the next step and a pasted method becomes its steps. A pasted line such as "For the sauce:" is a part.
 */
fun List<StepRow>.changeText(key: String, text: String): List<StepRow> = flatMap { row ->
    if (row.key != key) return@flatMap listOf(row)
    if ('\n' !in text) return@flatMap listOf(row.copy(text = text.take(row.limit)))
    rowsOf(text).mapIndexed { index, line ->
        val isPart = PartLine.matches(line) || (index == 0 && row.isPart)
        val words = (if (PartLine.matches(line)) line.dropLast(1) else line).take(if (isPart) PART_LIMIT else STEP_LIMIT)
        if (index == 0) row.copy(isPart = isPart, text = words) else StepRow(isPart, words, row.estimated && !isPart)
    }
}

/** The first and the last line stay although they are empty: that is where the person pressed Enter. */
private fun rowsOf(text: String): List<String> {
    val lines = text.lines().map(String::trim)
    return lines.filterIndexed { index, line -> line.isNotEmpty() || index == 0 || index == lines.lastIndex }
}

private val StepRow.limit get() = if (isPart) PART_LIMIT else STEP_LIMIT

/** The number that the step at each row has; a part has none. */
fun numbers(rows: List<StepRow>): List<Int?> {
    var count = 0
    return rows.map { if (it.isPart) null else ++count }
}

fun <T> List<T>.move(index: Int, places: Int): List<T> {
    val to = index + places
    if (index !in indices || to !in indices) return this
    return toMutableList().apply { add(to, removeAt(index)) }
}

private fun lines(text: String) = text.lines().map(String::trim).filter(String::isNotEmpty)
private fun whole(text: String) = text.trim().toIntOrNull()?.takeIf { it > 0 }
private fun minutes(text: String) = text.trim().toIntOrNull()?.takeIf { it >= 0 }
private fun newKey() = UUID.randomUUID().toString()

private val Link = Regex("""https?://\S+\.\S+""", RegexOption.IGNORE_CASE)
private val PartLine = Regex("""^\p{L}[^:.!?]{0,59}:$""")
private const val STEP_LIMIT = 1000
internal const val PART_LIMIT = 60
