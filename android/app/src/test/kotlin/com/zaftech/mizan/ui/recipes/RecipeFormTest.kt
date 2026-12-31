package com.zaftech.mizan.ui.recipes

import com.zaftech.mizan.api.RecipeDetails
import com.zaftech.mizan.api.RecipeIngredient
import com.zaftech.mizan.api.RecipeNutrition
import com.zaftech.mizan.api.RecipeSource
import com.zaftech.mizan.api.RecipeStep
import com.zaftech.mizan.ui.foods.Nutrient
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Test

class RecipeFormTest {
    private val rice = IngredientRow("rice", "Rice", "200")
    private val good = RecipeForm(title = "Soup", servings = "2", ingredients = listOf(rice))

    @Test fun `a form says what it still needs`() {
        mapOf(
            good to null,
            good.copy(title = " ") to Missing.Name,
            good.copy(servings = "0") to Missing.Servings,
            good.copy(servings = "2.5") to Missing.Servings,
            good.copy(cook = "soon") to Missing.Time,
            good.copy(ingredients = emptyList()) to Missing.Ingredient,
            good.copy(ingredients = listOf(IngredientRow(null, text = " "))) to Missing.Ingredient,
            good.copy(ingredients = listOf(IngredientRow(null, text = "Salt"))) to null,
            good.copy(ingredients = listOf(rice.copy(amount = ""))) to Missing.Amount,
            good.copy(sources = "food.example") to Missing.Source,
            good.copy(sources = "https://food.example/soup\n\nhttp://b.example") to null,
            good.copy(nutrition = mapOf(Nutrient.Calories to "300")) to Missing.Nutrition,
            good.copy(nutrition = StatedNutrients.associateWith { "1" }) to null,
            good.copy(nutrition = (StatedNutrients - Nutrient.Fiber).associateWith { "1" }) to null,
        ).forEach { (form, missing) -> assertEquals("$form", missing, form.missing) }
    }

    @Test fun `a recipe saved without a change stays as it is`() {
        val recipe = RecipeDetails(
            id = "r", slug = "r", title = "Soup", description = "Hot", servings = 2, prepTimeMinutes = 5, cookTimeMinutes = 20,
            imageUrl = "/uploads/soup.jpg", isPublic = true, isOwner = true, nutritionSource = "retained",
            nutrition = RecipeNutrition(300.0, 10.0, 40.0, 8.0),
            ingredients = listOf(
                RecipeIngredient(foodId = "rice", foodName = "Rice", name = "Rice", amount = 200.0, unit = "g", ingredientText = "200 g rice, rinsed"),
                RecipeIngredient(name = "Salt", ingredientText = "Salt to taste", note = "to taste"),
            ),
            steps = listOf(RecipeStep("Boil."), RecipeStep("Blend.", section = "To finish", estimated = true)),
            notes = listOf("Freezes well."),
            sources = listOf(RecipeSource("https://food.example/soup", "The book")),
        )
        val saved = RecipeForm.of(recipe).save(recipe)!!
        assertEquals(listOf("200 g rice, rinsed" to 200.0, "Salt to taste" to null), saved.ingredients.map { it.ingredientText to it.amount })
        assertEquals(recipe.steps.map { Triple(it.text, it.section, it.estimated) }, saved.steps?.map { Triple(it.text, it.section, it.estimated) })
        assertEquals(listOf("https://food.example/soup" to "The book"), saved.sources?.map { it.url to it.label })
        assertEquals(listOf("/uploads/soup.jpg", true, listOf("Freezes well.")), listOf(saved.imageUrl, saved.isPublic, saved.notes))
        assertNull(saved.statedNutritionPerServing)
        assertNull(saved.clearStatedNutrition)

        val calculated = RecipeForm.of(recipe).copy(nutrition = emptyMap()).save(recipe)!!
        assertNull(calculated.statedNutritionPerServing)
        assertEquals(true, calculated.clearStatedNutrition)
    }

    @Test fun `a pasted method becomes its parts and steps`() {
        val row = StepRow(isPart = false, "")
        val rows = listOf(row).changeText(row.key, "Boil the rice.\n\nFor the sauce:\n Fry the onions: slowly. \nStir.")
        assertEquals(
            listOf(false to "Boil the rice.", true to "For the sauce", false to "Fry the onions: slowly.", false to "Stir."),
            rows.map { it.isPart to it.text },
        )
        assertEquals(listOf(1, null, 2, 3), numbers(rows))
        assertEquals(listOf(null, "For the sauce", "For the sauce"), stepsFrom(rows).map { it.section })
    }

    @Test fun `Enter at the end of a step begins the next one`() {
        val row = StepRow(isPart = false, "Boil.")
        assertEquals(listOf("Boil.", ""), listOf(row).changeText(row.key, "Boil.\n").map { it.text })
    }

    @Test fun `steps keep their parts on the way to the form and back`() {
        val sections = listOf(null, "A", "B")
        for (a in sections) for (b in sections) for (c in sections) {
            val steps = listOf(a, b, c).mapIndexed { index, part -> RecipeStep("Step $index", section = part) }
            assertEquals(steps.map { it.text to it.section }, stepsFrom(rowsFrom(steps)).map { it.text to it.section })
        }
    }
}
