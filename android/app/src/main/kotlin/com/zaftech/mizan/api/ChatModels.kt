package com.zaftech.mizan.api

import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.JsonElement
import kotlinx.serialization.json.decodeFromJsonElement

/** The part of the account that says when its days begin. */
@Serializable
data class Account(val timeZoneId: String? = null, val id: String? = null)

/** Who is signed in, and as what: a person, a trainer or an administrator, or several of them. */
@Serializable
data class SignedIn(val id: String, val roles: List<String>? = null, val hasPassword: Boolean = true) {
    /** The API keeps templates for these alone. */
    val keepsTemplates get() = roles.orEmpty().any { it == "trainer" || it == "admin" }

    /** A trainer coaches other people. */
    val isTrainer get() = "trainer" in roles.orEmpty()
}

/** What the person lets the assistant see and do. Saved as a whole. */
@Serializable
data class AiConsent(
    val enabled: Boolean = false,
    val shareNutrition: Boolean = false,
    val shareTraining: Boolean = false,
    val shareBody: Boolean = false,
    val allowWrites: Boolean = false,
    val writeNutrition: Boolean = false,
    val writeTraining: Boolean = false,
    val writeBody: Boolean = false,
) {
    val allOff: Boolean get() = !enabled && !allowWrites

    fun allows(need: AiPermission): Boolean = allowing(need) == this

    /** This consent with the switch that [need] names, and the one above it, turned on. */
    fun allowing(need: AiPermission): AiConsent = if (need.isWrite) {
        when (need.axis) {
            "nutrition" -> copy(allowWrites = true, writeNutrition = true)
            "training" -> copy(allowWrites = true, writeTraining = true)
            "body" -> copy(allowWrites = true, writeBody = true)
            else -> this
        }
    } else {
        when (need.axis) {
            "nutrition" -> copy(enabled = true, shareNutrition = true)
            "training" -> copy(enabled = true, shareTraining = true)
            "body" -> copy(enabled = true, shareBody = true)
            else -> this
        }
    }
}

/** A permission that an answer went without. */
@Serializable
data class AiPermission(val axis: String, val access: String) {
    val isWrite: Boolean get() = access == "write"
}

@Serializable
data class ChatThread(val id: String, val title: String, val updatedAt: String)

@Serializable
data class ChatThreadPage(val id: String, val messages: List<ChatMessage>, val hasOlder: Boolean = false)

@Serializable
data class ChatMessage(
    val id: String,
    val fromUser: Boolean,
    val content: String,
    val createdAt: String,
    val imageUrl: String? = null,
)

/** The conversation that goes on, or null when the last one is long past. */
@Serializable
data class CurrentConversation(val threadId: String? = null)

@Serializable
data class AskChat(val threadId: String?, val message: String)

@Serializable
data class RenameThread(val title: String)

@Serializable
data class AnswerReport(val reason: String?)

@Serializable
data class ChatTurn(
    val threadId: String,
    val message: ChatMessage,
    val reply: ChatMessage,
    val performed: List<PerformedAction> = emptyList(),
    val cards: List<CardData> = emptyList(),
    val consentRequired: List<AiPermission> = emptyList(),
)

/** A turn of the guided setup. The question comes back only with the conversation. */
@Serializable
data class SetupTurn(val threadId: String, val reply: ChatMessage, val performed: List<PerformedAction> = emptyList())

@Serializable
data class PerformedAction(val summary: String, val succeeded: Boolean, val error: String? = null)

@Serializable
data class CardData(val type: String, val data: JsonElement) {
    /** Null for a kind that this version of the app does not know; the reply's words stand on their own. */
    fun card(): ChatCard? = try {
        when (type) {
            "plan_preview" -> MizanJson.decodeFromJsonElement<PlanPreviewCard>(data)
            "day_plan" -> MizanJson.decodeFromJsonElement<DayPlanCard>(data)
            "cost_table" -> MizanJson.decodeFromJsonElement<CostCard>(data)
            "shopping_list" -> MizanJson.decodeFromJsonElement<ShoppingListCard>(data)
            "week_report" -> MizanJson.decodeFromJsonElement<WeekReportCard>(data)
            else -> null
        }
    } catch (_: IllegalArgumentException) {
        null
    }
}

sealed interface ChatCard

@Serializable
data class PlanPreviewCard(
    val name: String? = null,
    val status: String,
    val startDate: String? = null,
    val durationDays: Int,
    val entryCount: Int,
    val unresolvedCount: Int = 0,
    val budgetCeiling: Double? = null,
    val weeklyCost: Double? = null,
    val currency: String? = null,
    val violations: List<PlanViolation> = emptyList(),
    val weeklyCostIsProjected: Boolean = false,
) : ChatCard

@Serializable
data class DayPlanCard(val planName: String? = null, val day: PlanDay) : ChatCard

@Serializable
data class CostCard(val cost: PlanCost) : ChatCard

@Serializable
data class PlanCost(
    val regionCode: String,
    val currency: String,
    val total: Double,
    val weeklyTotal: Double,
    val weeklyBudget: Double? = null,
    val pricedItems: Int,
    val totalItems: Int,
    val totalToBuy: Double? = null,
    val items: List<PlanCostItem> = emptyList(),
    val weeklyCostIsProjected: Boolean = false,
)

@Serializable
data class PlanCostItem(val name: String, val grams: Double? = null, val cost: Double? = null, val reason: String? = null)

@Serializable
data class ShoppingListCard(val itemCount: Int, val needsReviewCount: Int = 0) : ChatCard

/** The numbers are in the reply; the picture is fetched as the person. */
@Serializable
data class WeekReportCard(@SerialName("from") val start: String, @SerialName("to") val end: String) : ChatCard
