package com.zaftech.mizan

import com.zaftech.mizan.api.ChangeAccess
import com.zaftech.mizan.api.ConnectedApp
import com.zaftech.mizan.api.HouseholdAccess
import com.zaftech.mizan.api.MizanJson
import com.zaftech.mizan.api.ScopeGroup
import com.zaftech.mizan.api.TelegramLink
import java.time.LocalDate
import java.time.ZoneOffset

/** The assistants and the Telegram chat of the person, who has none until a story connects them. */
class FakeConnections {
    @Volatile private var apps = emptyList<ConnectedApp>()
    @Volatile private var telegram = TelegramLink(botConfigured = true)
    private var invites = 0
    @Volatile var pro = true

    /** An assistant that changes food, reads training and sees every household, and this app. */
    fun assistant() {
        apps = listOf(
            ConnectedApp(
                "claude", "Claude", "metadata_document", "claude.ai",
                scopes = listOf("nutrition:read", "nutrition:write", "training:read"),
                householdMode = HouseholdAccess.All, lastUsedAt = "2026-12-30T09:00:00Z", calls30Days = 41, failed30Days = 2,
            ),
            ConnectedApp("phone", "Mizan for Android", isFirstParty = true, scopes = listOf("nutrition:read")),
        )
    }

    /** The person presses Start in the chat. */
    fun pressStart() {
        telegram = telegram.copy(linked = true, telegramUsername = "sara")
    }

    @Synchronized
    fun answer(line: String, body: String): Pair<Int, String>? = when (line) {
        "GET /api/McpConnections" -> 200 to MizanJson.encodeToString(apps)
        "GET /api/McpConnections/scopes" -> 200 to MizanJson.encodeToString(
            listOf(
                ScopeGroup("nutrition", "Food and nutrition", "Food diary, foods and recipes.", "nutrition:read", "nutrition:write"),
                ScopeGroup("training", "Training", "Workouts and exercises.", "training:read", "training:write"),
                ScopeGroup("body", "Body measurements", "Weight and other measurements.", "body:read", "body:write"),
            ),
        )
        "PATCH /api/McpConnections/claude" -> {
            val change = MizanJson.decodeFromString<ChangeAccess>(body)
            apps = apps.map { if (it.id == "claude") it.copy(scopes = change.scopes, householdMode = change.householdMode) else it }
            DONE
        }
        "DELETE /api/McpConnections/claude" -> {
            apps = apps.filter { it.id != "claude" }
            DONE
        }
        "GET /api/McpConnections/analytics" -> 200 to """{
            "overview":{"totalCalls":1041,"failedCalls":2,"averageExecutionTimeMs":118},
            "toolUsage":[{"toolName":"log_food","callCount":1040},{"toolName":"set_goal","callCount":1}],
            "dailyUsage":[{"date":"${LocalDate.now(ZoneOffset.UTC)}","callCount":1041}]}"""
        "GET /api/Telegram/link" -> 200 to MizanJson.encodeToString(telegram)
        "POST /api/Telegram/link" ->
            if (pro) 200 to """{"code":"c${++invites}","deepLink":"https://t.me/mizan_bot?start=c$invites","expiresAt":"2026-12-31T09:05:00Z"}"""
            else 402 to """{"error":"The Telegram bot is part of Pro. Upgrade to connect a chat.","errorCode":"upgrade_required"}"""
        "DELETE /api/Telegram/link" -> {
            telegram = TelegramLink(botConfigured = true)
            DONE
        }
        else -> null
    }

    private companion object {
        val DONE = 204 to ""
    }
}
