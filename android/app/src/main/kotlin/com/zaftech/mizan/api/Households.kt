package com.zaftech.mizan.api

import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable

/** The person's households, the active one first, and the invitations that wait for their answer. */
@Serializable
data class MyHouseholds(
    val households: List<HouseholdSummary> = emptyList(),
    val pendingInvitations: List<HouseholdInvitation> = emptyList(),
) {
    val active get() = households.firstOrNull { it.isActive }
}

@Serializable
data class HouseholdSummary(val id: String, val name: String, val myRole: HouseholdRole, val isActive: Boolean = false)

@Serializable
enum class HouseholdRole {
    @SerialName("owner") Owner,
    @SerialName("admin") Admin,
    @SerialName("member") Member,
}

@Serializable
data class HouseholdInvitation(val id: String, val householdName: String, val role: HouseholdRole, val invitedByName: String, val expiresAt: String)

@Serializable
data class Household(val id: String, val name: String, val members: List<HouseholdMember> = emptyList())

@Serializable
data class HouseholdMember(val userId: String, val name: String? = null, val email: String? = null, val role: HouseholdRole = HouseholdRole.Member)

/** Someone who was invited and has not answered. */
@Serializable
data class Invited(val id: String, val invitedEmail: String, val invitedName: String? = null, val role: HouseholdRole, val expiresAt: String)

@Serializable
data class NewHousehold(val name: String)

@Serializable
data class ActiveHousehold(val householdId: String)

@Serializable
data class InviteMember(val email: String, val role: HouseholdRole)

@Serializable
data class SentInvitation(val invitationId: String)

@Serializable
data class AnswerInvitation(val action: InvitationAnswer)

@Serializable
enum class InvitationAnswer {
    @SerialName("accept") Accept,
    @SerialName("decline") Decline,
    @SerialName("revoke") Revoke,
}

/** Whether the person may delete the household, and what goes with it. */
@Serializable
data class HouseholdDeletion(val status: String, val message: String? = null, val preview: HouseholdContents? = null)

@Serializable
data class HouseholdContents(
    val shoppingListCount: Int = 0,
    val mealPlanCount: Int = 0,
    val pendingInvitationCount: Int = 0,
    /** Changes with the household, so that nobody deletes what they have not seen. */
    val version: String,
)

@Serializable
data class DeleteHousehold(val version: String, val deletePlans: Boolean)
