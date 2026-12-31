package com.zaftech.mizan.api

import kotlinx.serialization.Serializable
import kotlinx.serialization.json.JsonObject

@Serializable
data class MealPlanPage(val items: List<MealPlanSummary>)

@Serializable
data class MealPlanSummary(
    val id: String,
    val name: String? = null,
    val status: String = "Active",
    val startDate: String? = null,
    val endDate: String? = null,
    val durationDays: Int = 0,
    val userId: String? = null,
    val householdId: String? = null,
    val authoredByUserId: String? = null,
    val authoredByName: String? = null,
    val entryCount: Int = 0,
    /** Set when the assistant drafted the plan. */
    val generatedFrom: JsonObject? = null,
)

/** One plan. Every total, target and amount of money is the API's. */
@Serializable
data class MealPlan(
    val id: String,
    val name: String? = null,
    val description: String? = null,
    val status: String = "Active",
    val startDate: String? = null,
    val endDate: String? = null,
    val durationDays: Int = 0,
    val people: Int = 1,
    val householdId: String? = null,
    val authoredByUserId: String? = null,
    val authoredByName: String? = null,
    val rules: PlanRules = PlanRules(),
    val effectiveTargets: PlanTargets = PlanTargets(),
    val days: List<PlanDay> = emptyList(),
    val prepSessions: List<PrepSession> = emptyList(),
    /** Those of a day are in the day as well. */
    val violations: List<PlanViolation> = emptyList(),
    val entryCount: Int = 0,
    val canEdit: Boolean = false,
    val currency: String = "",
    val totalCost: Double? = null,
    val totalCostToBuy: Double? = null,
    val weeklyCost: Double? = null,
    val weeklyCostIsProjected: Boolean = false,
    val budget: PlanBudget? = null,
    val costConfidence: String? = null,
    val unpricedItems: List<UnpricedItem> = emptyList(),
    val generatedFrom: JsonObject? = null,
    val shoppingListId: String? = null,
)

@Serializable
data class PlanRules(
    /** None, Keto, HighProtein or Custom. */
    val macroMode: String = "None",
    val targetCalories: Double? = null,
    val targetProtein: Double? = null,
    val maxCarbs: Double? = null,
    val targetFat: Double? = null,
    val eatingWindowStart: String? = null,
    val eatingWindowEnd: String? = null,
    val allowedFoodIds: List<String> = emptyList(),
    val forbiddenFoodIds: List<String> = emptyList(),
    val weeklyBudget: Double? = null,
    val dailyBudget: Double? = null,
    val currency: String? = null,
    /** Daily, or Batch on the [batchDays]. */
    val prepStyle: String = "Daily",
    val batchDays: List<Int> = emptyList(),
)

@Serializable
data class PlanTargets(
    val calories: PlanTarget = PlanTarget(),
    val protein: PlanTarget = PlanTarget(),
    val maxCarbs: PlanTarget = PlanTarget(),
    val fat: PlanTarget = PlanTarget(),
    /** The macro mode reads the person's goal, and there is none. */
    val goalMissing: Boolean = false,
)

@Serializable
data class PlanTarget(val value: Double? = null)

@Serializable
data class PlanBudget(
    val amount: Double,
    val currency: String,
    val spent: Double? = null,
    val left: Double? = null,
    val share: Double? = null,
    val over: Boolean = false,
    val otherCurrency: Boolean = false,
)

@Serializable
data class UnpricedItem(val name: String)

@Serializable
data class PrepSession(val id: String, val dayIndex: Int, val date: String? = null, val title: String, val notes: String? = null)

@Serializable
data class PlanViolation(val message: String, val rule: String = "", val dayIndex: Int? = null)

@Serializable
data class PlanDay(
    val dayIndex: Int,
    val date: String? = null,
    val slots: List<PlanSlot> = emptyList(),
    val totals: PlanTotals,
    val entryCount: Int = 0,
    val loggedCount: Int = 0,
    val violations: List<PlanViolation> = emptyList(),
    val cost: Double? = null,
    val overBudget: Boolean? = null,
)

@Serializable
data class PlanTotals(
    val calories: Double,
    val proteinGrams: Double = 0.0,
    val carbsGrams: Double = 0.0,
    val fatGrams: Double = 0.0,
)

@Serializable
data class PlanSlot(val slot: String, val entries: List<PlanEntry> = emptyList(), val totals: PlanTotals? = null)

/** [kind] is Recipe, Food, Text or Note. Only the first two can be logged. */
@Serializable
data class PlanEntry(
    val id: String = "",
    val kind: String,
    val recipeId: String? = null,
    val recipeTitle: String? = null,
    val servings: Double? = null,
    val foodId: String? = null,
    val foodName: String? = null,
    val grams: Double? = null,
    val text: String? = null,
    val notes: String? = null,
    val sortOrder: Int = 0,
    val prepSessionId: String? = null,
    val nutrition: PlanTotals? = null,
    val logged: Boolean = false,
    val cost: Double? = null,
) {
    val canLog get() = !logged && (kind == "Recipe" || kind == "Food")
}

/** What the active plan holds for one date. */
@Serializable
data class PlanDayView(val planId: String, val planName: String? = null, val day: PlanDay, val rules: PlanRules = PlanRules())

@Serializable
data class ChangePlanStatus(val status: String)

@Serializable
data class LogPlanEntry(val date: String)

@Serializable
data class PlanShoppingList(val name: String)

@Serializable
data class MadeShoppingList(val listId: String)

/** What has no default here is always sent: the API's own default is another. */
@Serializable
data class NewMealPlan(
    /** With whom it is shared. */
    val householdId: String?,
    val name: String?,
    val startDate: String,
    val durationDays: Int,
    val people: Int,
    val rules: PlanRules,
    val makeShoppingList: Boolean,
)

/** The whole of a plan's basics and rules: what is left out is taken away. */
@Serializable
data class ChangeMealPlan(
    val name: String?,
    val description: String?,
    val startDate: String?,
    val durationDays: Int,
    val people: Int,
    val rules: PlanRules,
)

@Serializable
data class SavePlanEntry(
    val dayIndex: Int,
    val slot: String,
    val kind: String,
    val recipeId: String? = null,
    val servings: Double? = null,
    val foodId: String? = null,
    val grams: Double? = null,
    val text: String? = null,
    val notes: String? = null,
    val sortOrder: Int = 0,
    val prepSessionId: String? = null,
    /** In a new template, the place of its cooking session among those sent. */
    val prepSessionIndex: Int? = null,
)

@Serializable
data class SavePrepSession(val dayIndex: Int, val title: String, val notes: String? = null)

@Serializable
data class DraftMealPlan(
    val name: String?,
    val startDate: String,
    val durationDays: Int,
    val people: Int,
    val rules: PlanRules?,
    val preference: String?,
    val budgetCeilings: List<Double>,
    val dailyBudget: Double?,
)

@Serializable
data class MealPlanDrafts(val drafts: List<MealPlanDraft>, val skipped: List<SkippedDraft> = emptyList())

/** A draft that was not written, for a [reason] that the person can read. */
@Serializable
data class SkippedDraft(val reason: String)

@Serializable
data class MealPlanDraft(val plan: CreatedId)

@Serializable
data class BudgetCheck(val level: String, val message: String, val leastWeekly: Double? = null, val currency: String = "")

@Serializable
data class PlanSwaps(val currency: String, val swaps: List<PlanSwap>)

/** Something that costs less in place of [entryId]; saving [entry] over it makes the swap. */
@Serializable
data class PlanSwap(
    val entryId: String,
    val dayIndex: Int,
    val slot: String,
    val fromName: String,
    val toName: String,
    val saving: Double,
    val entry: SavePlanEntry,
)

@Serializable
data class PlanTemplate(
    val id: String,
    val name: String? = null,
    val description: String? = null,
    val durationDays: Int,
    val people: Int = 1,
    val ownerId: String? = null,
    val entryCount: Int = 0,
    val rules: PlanRules = PlanRules(),
)

@Serializable
data class NewPlanTemplate(
    val name: String,
    val description: String?,
    val durationDays: Int,
    val people: Int,
    val rules: PlanRules,
    val entries: List<SavePlanEntry>,
    val prepSessions: List<SavePrepSession>,
)

/** Without a [budget] the template's own is kept. */
@Serializable
data class ApplyPlanTemplate(
    val startDate: String,
    val name: String?,
    val people: Int,
    val budget: NewPlanBudget?,
    val makeShoppingList: Boolean,
    val householdId: String?,
)

@Serializable
data class NewPlanBudget(val weekly: Double?, val daily: Double?)
