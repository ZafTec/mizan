package com.zaftech.mizan.api

import kotlinx.serialization.Serializable
import java.time.LocalDate

// The parts of the API's records this app reads. Every figure is the server's; none is worked out here.

@Serializable
data class Diary(
    val entries: List<DiaryEntry>,
    val meals: List<MealTotals> = emptyList(),
    val groups: List<GroupTotals> = emptyList(),
)

@Serializable
data class DiaryEntry(
    val id: String,
    val mealType: String,
    val name: String,
    val loggedAt: String,
    val groupId: String? = null,
    val groupName: String? = null,
    val amountGrams: Double? = null,
    val calories: Double? = null,
    val proteinGrams: Double? = null,
    val carbsGrams: Double? = null,
    val fatGrams: Double? = null,
)

@Serializable
data class Totals(
    val calories: Double = 0.0,
    val protein: Double = 0.0,
    val carbs: Double = 0.0,
    val fat: Double = 0.0,
)

@Serializable
data class MealTotals(val mealType: String, val totals: Totals)

@Serializable
data class GroupTotals(val groupId: String, val totals: Totals)

@Serializable
data class DailyNutrition(
    val totalCalories: Double,
    val totalProtein: Double,
    val totalCarbs: Double,
    val totalFat: Double,
    val targetCalories: Double? = null,
    val targetProtein: Double? = null,
    val targetCarbs: Double? = null,
    val targetFat: Double? = null,
)

@Serializable
data class Hydration(val totalMl: Int, val targetMl: Int, val percent: Double, val drinks: List<Drink> = emptyList())

@Serializable
data class Drink(val id: String, val name: String, val volumeMl: Int, val diaryEntryId: String? = null)

@Serializable
data class LogDrink(val volumeMl: Int, val date: String)

@Serializable
data class LoggedDrink(val day: Hydration)

@Serializable
data class FoodPage(val items: List<Food>)

@Serializable
data class Food(
    val id: String,
    val name: String,
    val brand: String? = null,
    val servingSize: Double,
    val servingUnit: String,
    val caloriesPer100g: Double,
)

@Serializable
data class RecipePage(val items: List<Recipe>)

@Serializable
data class Recipe(val id: String, val title: String, val nutrition: RecipeNutrition? = null)

@Serializable
data class RecipeNutrition(val caloriesPerServing: Double? = null)

@Serializable
data class Suggestions(val quick: List<Suggestion> = emptyList())

@Serializable
data class Suggestion(
    val name: String,
    val foodId: String? = null,
    val recipeId: String? = null,
    val grams: Double? = null,
    val servings: Double? = null,
    val calories: Double? = null,
)

@Serializable
data class LogFood(
    val entryDate: String,
    val mealType: String,
    val foodId: String? = null,
    val recipeId: String? = null,
    val amountGrams: Double? = null,
    val servings: Double? = null,
)

@Serializable
data class PreviewRequest(val lines: List<PreviewLine>, val date: String)

@Serializable
data class PreviewLine(
    val key: String,
    val foodId: String? = null,
    val recipeId: String? = null,
    val grams: Double? = null,
    val servings: Double? = null,
)

@Serializable
data class Preview(
    val calories: Double,
    val proteinGrams: Double,
    val carbsGrams: Double,
    val fatGrams: Double,
    val complete: Boolean,
)

/** One day's body measurement. A person has one a day: logging again that day changes what is sent and keeps the rest. */
@Serializable
data class Measurement(
    /** Null while it is being logged. */
    val id: String? = null,
    /** Mizan answers with a time of midnight after the day; [day] is the day alone. */
    val date: String,
    val weightKg: Double? = null,
    val bodyFatPercentage: Double? = null,
    val muscleMassKg: Double? = null,
    val waistCm: Double? = null,
    val hipsCm: Double? = null,
    val chestCm: Double? = null,
    val leftArmCm: Double? = null,
    val rightArmCm: Double? = null,
    val leftThighCm: Double? = null,
    val rightThighCm: Double? = null,
    val notes: String? = null,
) {
    val day: LocalDate get() = LocalDate.parse(date.take(10))
}

@Serializable
data class MeasurementPage(val items: List<Measurement>, val totalCount: Int)

@Serializable
data class RegisterDevice(val token: String, val platform: String, val deviceName: String)

@Serializable
data class Device(val id: String)
