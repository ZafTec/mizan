package com.zaftech.mizan.api

import kotlinx.serialization.Serializable

/** The person's coach, and what they let the coach see and do. */
@Serializable
data class Coach(
    val relationshipId: String,
    val trainerId: String,
    val trainerSlug: String = "",
    val trainerName: String? = null,
    val trainerEmail: String? = null,
    val canViewNutrition: Boolean = false,
    val canViewWorkouts: Boolean = false,
    val canViewMeasurements: Boolean = false,
    val canMessage: Boolean = false,
    val canPlanMeals: Boolean = false,
    val startedAt: String,
) {
    val name: String get() = trainerName ?: trainerEmail.orEmpty()
}

/** A request that the coach has not answered yet. */
@Serializable
data class CoachRequest(
    val relationshipId: String,
    val trainerId: String,
    val trainerName: String? = null,
    val trainerEmail: String? = null,
    val requestedAt: String,
) {
    val name: String get() = trainerName ?: trainerEmail.orEmpty()
}

@Serializable
data class CoachRequests(val items: List<CoachRequest> = emptyList())

@Serializable
data class CoachOnMizan(val id: String, val name: String? = null, val clientCount: Int = 0)

@Serializable
data class CoachesOnMizan(val items: List<CoachOnMizan> = emptyList())

@Serializable
data class AskCoach(val trainerId: String)

/** What is null stays as it is. */
@Serializable
data class ChangeSharing(
    val canViewNutrition: Boolean? = null,
    val canViewWorkouts: Boolean? = null,
    val canViewMeasurements: Boolean? = null,
    val canMessage: Boolean? = null,
    val canPlanMeals: Boolean? = null,
    val end: Boolean = false,
)

/** Messages between a coach and a client, oldest first. */
@Serializable
data class Conversation(val id: String, val messages: List<Message> = emptyList(), val hasOlder: Boolean = false)

@Serializable
data class Message(val id: String, val senderId: String, val content: String, val sentAt: String)

@Serializable
data class SendMessage(val conversationId: String, val content: String)
