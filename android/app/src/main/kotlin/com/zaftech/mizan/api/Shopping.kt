package com.zaftech.mizan.api

import kotlinx.serialization.Serializable

@Serializable
data class ShoppingListPage(val items: List<ShoppingListSummary>)

@Serializable
data class ShoppingListSummary(
    val id: String,
    val name: String? = null,
    val householdId: String? = null,
    val mealPlanId: String? = null,
    val totalItems: Int = 0,
    val checkedItems: Int = 0,
    val createdAt: String = "",
)

/** One list. Every amount of money is the API's. */
@Serializable
data class ShoppingList(
    val id: String,
    val name: String? = null,
    val mealPlanId: String? = null,
    val items: List<ShoppingItem> = emptyList(),
    val canEdit: Boolean = false,
    val currency: String = "",
    val totalCost: Double? = null,
    val costConfidence: String? = null,
    val unpricedCount: Int = 0,
    val remainingCost: Double? = null,
    val remainingCostToBuy: Double? = null,
    val budget: Double? = null,
    val budgetCurrency: String? = null,
    val budgetFromPlan: Boolean = false,
    val paidTotal: Double = 0.0,
    val expectedTotal: Double? = null,
    val budgetLeft: Double? = null,
    val budgetShare: Double? = null,
    val overBudget: Boolean = false,
    val planChangedSince: Boolean = false,
)

@Serializable
data class ShoppingItem(
    val id: String,
    val itemName: String,
    val amount: Double? = null,
    val unit: String? = null,
    val grams: Double? = null,
    val category: String? = null,
    val prepSessionId: String? = null,
    val prepSessionTitle: String? = null,
    val sortOrder: Int = 0,
    val isChecked: Boolean = false,
    val haveAtHome: Boolean = false,
    val paidPrice: Double? = null,
    val paidCurrency: String? = null,
    val cost: Double? = null,
    val unpricedReason: String? = null,
    val costToBuy: Double? = null,
    val packs: Int? = null,
    val costBasis: String? = null,
    val amountText: String? = null,
    val reviewReason: String? = null,
)

@Serializable
data class NewShoppingList(val name: String)

/** Only what is set changes. */
@Serializable
data class ChangeShoppingList(val name: String? = null, val budget: ShoppingBudget? = null)

/** Without an [amount] the list has no budget of its own; [fromPlan] gives it the plan's again. */
@Serializable
data class ShoppingBudget(val amount: Double? = null, val currency: String? = null, val fromPlan: Boolean = false)

@Serializable
data class NewShoppingItem(val itemName: String, val amount: Double? = null, val unit: String? = null)

/** Only what is set changes. An empty [unit] takes the unit off. */
@Serializable
data class ChangeShoppingItem(
    val itemName: String? = null,
    val amount: Double? = null,
    val unit: String? = null,
    val isChecked: Boolean? = null,
    val haveAtHome: Boolean? = null,
    val needsReview: Boolean? = null,
)

/** [quantity] and [unit] only when the person bought another amount than the list says. */
@Serializable
data class PaidForItem(val price: Double, val quantity: Double? = null, val unit: String? = null)

@Serializable
data class ReplaceShoppingList(val replaceListId: String)
