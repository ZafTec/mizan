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
data class LogDrink(val volumeMl: Int, val date: String, val name: String? = null)

@Serializable
data class LoggedDrink(val day: Hydration)

@Serializable
data class FoodPage(val items: List<Food>, val totalCount: Int = 0)

@Serializable
data class Food(
    val id: String,
    val name: String,
    val brand: String? = null,
    val servingSize: Double,
    val servingUnit: String,
    val caloriesPer100g: Double,
    val proteinPer100g: Double = 0.0,
    val carbsPer100g: Double = 0.0,
    val fatPer100g: Double = 0.0,
    val fiberPer100g: Double? = null,
    val sugarPer100g: Double? = null,
    /** In milligrams. */
    val sodiumPer100g: Double? = null,
    /** The protein's share of the calories, in percent. */
    val proteinCalorieRatio: Double = 0.0,
    val barcode: String? = null,
    /** The person's own food: only they see it, and they may change and delete it. */
    val isMine: Boolean = false,
)

@Serializable
data class SaveFood(
    val name: String,
    val brand: String?,
    val barcode: String?,
    val caloriesPer100g: Double,
    val proteinPer100g: Double,
    val carbsPer100g: Double,
    val fatPer100g: Double,
    val fiberPer100g: Double?,
    val sugarPer100g: Double?,
    val sodiumPer100g: Double?,
    val servingSize: Double,
    val servingUnit: String,
)

/** What a food costs where the person shops: [price] for [quantity] [unit], unless it is not [priced]. */
@Serializable
data class FoodPrice(
    val currency: String,
    val priced: Boolean,
    val unpricedReason: String? = null,
    val pricePerKg: Double? = null,
    val price: Double? = null,
    val quantity: Double? = null,
    val unit: String? = null,
    val confidence: String? = null,
    val observedAt: String? = null,
    val outOfDate: Boolean = false,
    val sourceName: String? = null,
)

@Serializable
data class PriceReport(val suggestedPrice: Double, val quantity: Double, val unit: String, val note: String?)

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
    val per100g: Per100g? = null,
)

@Serializable
data class PreviewedLine(val key: String, val calories: Double? = null)

@Serializable
data class Preview(
    val lines: List<PreviewedLine> = emptyList(),
    val calories: Double,
    val proteinGrams: Double,
    val carbsGrams: Double,
    val fatGrams: Double,
    val complete: Boolean,
)

/** What the assistant makes of a meal in words or on a photo. Nothing is logged until the person confirms it. */
@Serializable
data class Estimate(
    val foods: List<EstimatedFood> = emptyList(),
    /** From 0 to 1. */
    val confidence: Double = 0.0,
    val note: String? = null,
    /** The photo that was sent, kept for 30 days unless the person deletes it. */
    val imageUrl: String? = null,
)

@Serializable
data class EstimatedFood(
    val name: String,
    /** One of the person's recipes, eaten in [servings]. */
    val recipeId: String? = null,
    val servings: Double? = null,
    /** "estimate", "catalogue" or "recipe". */
    val source: String = "estimate",
    val portionGrams: Double = 0.0,
    val isDrink: Boolean = false,
    /** Null for a drink whose size nobody said. */
    val volumeMl: Int? = null,
    /** Water, or a drink without nutrition: it counts in hydration alone. */
    val hydrationOnly: Boolean = false,
    val per100g: Per100g? = null,
)

@Serializable
data class Per100g(
    val calories: Double,
    val proteinGrams: Double,
    val carbsGrams: Double,
    val fatGrams: Double,
    val fiberGrams: Double? = null,
)

@Serializable
data class DescribeMeal(val description: String)

/** A food by its nutrition in 100 g, from which Mizan works out what was eaten. */
@Serializable
data class LogMeal(
    val name: String,
    val entryDate: String,
    val mealType: String,
    val amountGrams: Double,
    val volumeMl: Int?,
    val per100g: Per100g,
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

/** What a person aims for: the targets of a day, and those of the body. */
@Serializable
data class Goal(
    /** Null while it is being set. */
    val id: String? = null,
    val goalType: String? = null,
    val targetCalories: Double? = null,
    val targetProteinGrams: Double? = null,
    val targetCarbsGrams: Double? = null,
    val targetFatGrams: Double? = null,
    val targetFiberGrams: Double? = null,
    val targetProteinCalorieRatio: Double? = null,
    val targetWeight: Double? = null,
    val weightUnit: String? = null,
    val targetBodyFatPercentage: Double? = null,
    val targetMuscleMassKg: Double? = null,
    val targetDate: String? = null,
)

/** The same targets as they are sent: Mizan takes whole calories only. */
@Serializable
data class SetGoal(
    val goalType: String,
    val targetCalories: Int,
    val targetProteinGrams: Double? = null,
    val targetCarbsGrams: Double? = null,
    val targetFatGrams: Double? = null,
    val targetFiberGrams: Double? = null,
    val targetProteinCalorieRatio: Double? = null,
    val targetWeight: Double? = null,
    val weightUnit: String? = null,
    val targetBodyFatPercentage: Double? = null,
    val targetMuscleMassKg: Double? = null,
    val targetDate: String? = null,
)

/** The goal is saved whatever [warnings] say. */
@Serializable
data class GoalSaved(val warnings: List<String> = emptyList())

/** The share of the calories each target takes, in percent; null without that target. */
@Serializable
data class MacroSplit(
    val proteinPercent: Double? = null,
    val carbsPercent: Double? = null,
    val fatPercent: Double? = null,
    /** The targets hold more energy than the calories. */
    val over: Boolean = false,
)

@Serializable
data class EstimateInput(
    val sex: String,
    val age: Double,
    val weight: Double,
    val weightUnit: String,
    val heightCm: Double? = null,
    val heightFeet: Double? = null,
    val heightInches: Double? = null,
    val activity: String,
)

/** Null when Mizan cannot estimate from such numbers. */
@Serializable
data class CalorieEstimate(val caloriesPerDay: Int? = null)

@Serializable
data class GoalHistory(val progressEntries: List<CheckIn> = emptyList())

@Serializable
data class CheckIn(
    val id: String,
    val date: String,
    val actualCalories: Double,
    val actualWeight: Double? = null,
    val notes: String? = null,
) {
    val day: LocalDate get() = LocalDate.parse(date.take(10))
}
