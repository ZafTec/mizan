package com.zaftech.mizan.api

import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable

/** An app that the person let work with their data. */
@Serializable
data class ConnectedApp(
    val id: String,
    val clientName: String,
    val source: String = "",
    /** The website that vouches for it. */
    val verifiedHost: String? = null,
    /** One of Mizan's own, such as this one. */
    val isFirstParty: Boolean = false,
    val scopes: List<String> = emptyList(),
    val householdMode: HouseholdAccess = HouseholdAccess.None,
    val households: List<SharedHousehold> = emptyList(),
    val lastUsedAt: String? = null,
    val calls30Days: Int = 0,
    val failed30Days: Int = 0,
) {
    /** It registered itself, and nobody checked who it is. */
    val isUnverified get() = source == "dynamic"
}

@Serializable
data class SharedHousehold(val id: String, val name: String)

/** From least to most. */
@Serializable
enum class HouseholdAccess {
    @SerialName("none") None,
    @SerialName("selected") Selected,
    @SerialName("all") All,
}

/** One area of the person's data, as the API names it. */
@Serializable
data class ScopeGroup(
    val group: String,
    val title: String,
    val description: String,
    val readScope: String,
    /** Null where access is either on or off. */
    val writeScope: String? = null,
)

@Serializable
data class ChangeAccess(val scopes: List<String>, val householdMode: HouseholdAccess, val householdIds: List<String>)

/** What the connected apps did in the last 30 days. */
@Serializable
data class AppUsage(
    val overview: UsageOverview = UsageOverview(),
    val toolUsage: List<ToolUse> = emptyList(),
    val dailyUsage: List<DayUse> = emptyList(),
)

@Serializable
data class UsageOverview(val totalCalls: Int = 0, val failedCalls: Int = 0, val averageExecutionTimeMs: Int = 0)

@Serializable
data class ToolUse(val toolName: String, val callCount: Int, val averageExecutionTimeMs: Int = 0)

@Serializable
data class DayUse(val date: String, val callCount: Int)

/** The person's chat with the bot, if they connected one. */
@Serializable
data class TelegramLink(
    val linked: Boolean = false,
    val telegramUsername: String? = null,
    /** False where the server has no bot. */
    val botConfigured: Boolean = false,
)

/** Where the bot takes the chat for this account. It works once, for a few minutes. */
@Serializable
data class TelegramInvite(val deepLink: String)
