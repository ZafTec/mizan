package com.zaftech.mizan

import com.zaftech.mizan.api.ChangeNoticeChoices
import com.zaftech.mizan.api.ChangeReminder
import com.zaftech.mizan.api.MizanJson
import com.zaftech.mizan.api.NewReminder
import com.zaftech.mizan.api.Notice
import com.zaftech.mizan.api.NoticeChoices
import com.zaftech.mizan.api.NoticeFact
import com.zaftech.mizan.api.NoticeKind
import com.zaftech.mizan.api.NoticePage
import com.zaftech.mizan.api.Reminder
import com.zaftech.mizan.api.ReminderPage
import com.zaftech.mizan.api.UnreadNotices
import okhttp3.HttpUrl

/** What Mizan told the person, and what they asked to be reminded of. Its sentences about time are fixed. */
class FakeNotices {
    private var notices = listOf(
        Notice("goal", "Goal reached", SENT, "goals", "You hit your protein.", "/goal", facts = listOf(NoticeFact("Protein", "150 g"))),
        Notice("offer", "A year for the price of ten months", SENT, "marketing", "Until Sunday.", "/pricing"),
        Notice("old", "Welcome to Mizan", SENT, "account", readAt = SENT),
    )
    /** The badges are earned a day apart from the other notices; each [slugs] comes above the one before it. */
    fun earns(at: String, vararg slugs: Pair<String, String>) = synchronized(this) {
        for ((slug, name) in slugs) {
            notices = listOf(
                Notice(
                    slug, "Achievement unlocked: $name", at, "achievements", "Do what $name asks.", "/achievements?badge=$slug",
                    facts = listOf(NoticeFact("Points", "+10"), NoticeFact("Category", "Nutrition")), type = "achievement_unlocked",
                ),
            ) + notices
        }
    }

    private var choices = NoticeChoices(
        listOf(
            NoticeKind("reminders", "Reminders", "The ones you set.", inApp = true, telegram = true, push = true, email = false),
            NoticeKind("marketing", "News and offers", "New features and prices.", inApp = true, telegram = true, push = true, email = true),
        ),
        timeZoneId = "Africa/Nairobi",
    )

    /** At first one for lunch. */
    private var reminders = listOf(
        Reminder(
            "lunch", "meal", "Log lunch", "Every day at 13:00", enabled = true, nextRunText = "today at 13:00",
            channels = listOf("inApp", "push"), repeat = "daily", time = "13:00",
        ),
    )

    @Synchronized
    fun answer(method: String, url: HttpUrl, body: String): Pair<Int, String>? {
        val parts = url.pathSegments.drop(1)
        return when (parts.firstOrNull()) {
            "Notifications" -> notices(method, parts.drop(1), body)
            "Reminders" -> reminders(method, parts.getOrNull(1), body)
            else -> null
        }
    }

    private fun notices(method: String, path: List<String>, body: String): Pair<Int, String>? {
        val unread = notices.count { it.readAt == null }
        return when {
            path.isEmpty() -> 200 to MizanJson.encodeToString(NoticePage(notices, unread, notices.size))
            path[0] == "unread-count" -> 200 to MizanJson.encodeToString(UnreadNotices(unread))
            path[0] == "read-all" -> read { true }
            path[0] == "preferences" -> {
                if (method == "PUT") change(MizanJson.decodeFromString(body))
                200 to MizanJson.encodeToString(choices)
            }
            path.getOrNull(1) == "read" -> read { it.id == path[0] }
            else -> null
        }
    }

    private fun read(which: (Notice) -> Boolean): Pair<Int, String> {
        notices = notices.map { if (which(it)) it.copy(readAt = SENT) else it }
        return 200 to "{}"
    }

    private fun change(change: ChangeNoticeChoices) {
        val kinds = change.kinds.orEmpty().associateBy { it.kind }
        choices = choices.copy(
            kinds = choices.kinds.map { kind ->
                val new = kinds[kind.kind] ?: return@map kind
                kind.copy(
                    inApp = new.inApp ?: kind.inApp,
                    telegram = new.telegram ?: kind.telegram,
                    push = new.push ?: kind.push,
                    email = new.email ?: kind.email,
                )
            },
            quietHoursStart = if (change.clearQuietHours) null else change.quietHoursStart ?: choices.quietHoursStart,
            quietHoursEnd = if (change.clearQuietHours) null else change.quietHoursEnd ?: choices.quietHoursEnd,
        )
    }

    private fun reminders(method: String, id: String?, body: String): Pair<Int, String>? = when (method) {
        "GET" -> 200 to MizanJson.encodeToString(ReminderPage(reminders, reminders.count { it.enabled }, 3))
        "POST" -> {
            val new = MizanJson.decodeFromString<NewReminder>(body)
            val made = Reminder(
                "new", new.kind, new.title ?: "Time to train", "As you asked", enabled = true, note = new.note,
                nextRunText = "tomorrow", channels = new.channels, repeat = new.schedule?.repeat, time = new.schedule?.time,
            )
            reminders = reminders + made
            200 to MizanJson.encodeToString(made)
        }
        "PUT" -> {
            val change = MizanJson.decodeFromString<ChangeReminder>(body)
            reminders = reminders.map {
                if (it.id == id) it.copy(title = change.title ?: it.title, enabled = change.enabled ?: it.enabled) else it
            }
            200 to "{}"
        }
        "DELETE" -> {
            reminders = reminders.filter { it.id != id }
            200 to "{}"
        }
        else -> null
    }

    private companion object {
        const val SENT = "2026-12-01T10:00:00Z"
    }
}
