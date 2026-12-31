package com.zaftech.mizan.api

import kotlinx.serialization.Serializable

/** Someone whom the person coaches, coached, or was asked by, and what they share. */
@Serializable
data class Client(
    val relationshipId: String,
    val clientId: String,
    val clientSlug: String = "",
    val clientName: String? = null,
    val clientEmail: String? = null,
    val status: String = "active",
    val canViewNutrition: Boolean = false,
    val canViewWorkouts: Boolean = false,
    val canMessage: Boolean = false,
    val canPlanMeals: Boolean = false,
    val startedAt: String,
) {
    val name: String get() = clientName ?: clientEmail.orEmpty()
}

@Serializable
data class Clients(val items: List<Client> = emptyList())

/** Someone who asks the person to coach them. */
@Serializable
data class ClientRequest(
    val relationshipId: String,
    val clientId: String,
    val clientName: String? = null,
    val clientEmail: String? = null,
    val requestedAt: String,
) {
    val name: String get() = clientName ?: clientEmail.orEmpty()
}

@Serializable
data class ClientRequests(val items: List<ClientRequest> = emptyList())

@Serializable
data class AnswerClient(val relationshipId: String, val accept: Boolean)

/** What a client ate on one day. */
@Serializable
data class ClientFood(val foodLogs: List<ClientFoodLog> = emptyList(), val summary: ClientFoodTotals = ClientFoodTotals())

@Serializable
data class ClientFoodLog(
    val id: String,
    val foodName: String,
    /** How many of [servingUnit]. */
    val servingSize: Double = 0.0,
    val servingUnit: String? = null,
    val calories: Double = 0.0,
    val protein: Double = 0.0,
    val carbs: Double = 0.0,
    val fat: Double = 0.0,
)

@Serializable
data class ClientFoodTotals(
    val totalCalories: Double = 0.0,
    val totalProtein: Double = 0.0,
    val totalCarbs: Double = 0.0,
    val totalFat: Double = 0.0,
)

@Serializable
data class ApplyTemplateForClient(
    val templateId: String,
    val startDate: String,
    val name: String?,
    val people: Int,
    val budget: NewPlanBudget?,
)

/** An answer about a client, and which of their records it was made from. */
@Serializable
data class ClientAnswer(val threadId: String, val reply: ChatMessage, val axesSeen: List<String> = emptyList())
