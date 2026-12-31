package com.zaftech.mizan.api

import kotlinx.serialization.Serializable

/** One page of what Mizan told the person, newest first. [unreadCount] counts all of them. */
@Serializable
data class NoticePage(val items: List<Notice>, val unreadCount: Int, val totalCount: Int)

/** [linkUrl] and the paths of the [actions] are addresses of the website. */
@Serializable
data class Notice(
    val id: String,
    val title: String,
    val createdAt: String,
    val kind: String,
    val body: String? = null,
    val linkUrl: String? = null,
    val readAt: String? = null,
    val imageUrl: String? = null,
    val actions: List<NoticeAction> = emptyList(),
    val facts: List<NoticeFact> = emptyList(),
    val type: String? = null,
)

@Serializable
data class NoticeAction(val label: String, val path: String)

@Serializable
data class NoticeFact(val label: String, val value: String)

@Serializable
data class UnreadNotices(val unreadCount: Int)

/** What reaches the person and where. The quiet hours are `HH:mm` in [timeZoneId], and missing when there are none. */
@Serializable
data class NoticeChoices(
    val kinds: List<NoticeKind>,
    val quietHoursStart: String? = null,
    val quietHoursEnd: String? = null,
    val timeZoneId: String,
    val telegramLinked: Boolean = false,
    val telegramEnabled: Boolean = false,
)

@Serializable
data class NoticeKind(
    val kind: String,
    val label: String,
    val description: String,
    val inApp: Boolean,
    val telegram: Boolean,
    val push: Boolean,
    val email: Boolean,
)

/** Only what is not null changes. */
@Serializable
data class ChangeNoticeChoices(
    val kinds: List<ChangeNoticeKind>? = null,
    val quietHoursStart: String? = null,
    val quietHoursEnd: String? = null,
    val clearQuietHours: Boolean = false,
)

@Serializable
data class ChangeNoticeKind(
    val kind: String,
    val inApp: Boolean? = null,
    val telegram: Boolean? = null,
    val push: Boolean? = null,
    val email: Boolean? = null,
)

/** At most [activeLimit] reminders can be on at once. */
@Serializable
data class ReminderPage(val items: List<Reminder>, val activeCount: Int, val activeLimit: Int, val isPro: Boolean = false)

/** [summary] and [nextRunText] are sentences by the API. The fields of a [ReminderSchedule] say the same for a form. */
@Serializable
data class Reminder(
    val id: String,
    val kind: String,
    val title: String,
    val summary: String,
    val enabled: Boolean,
    val note: String? = null,
    val nextRunText: String? = null,
    val channels: List<String> = emptyList(),
    val repeat: String? = null,
    val time: String? = null,
    val days: List<String> = emptyList(),
    val date: String? = null,
    val everyMinutes: Int? = null,
    val dayOfMonth: Int? = null,
    val week: String? = null,
    val prepTime: String? = null,
    val leadMinutes: Int? = null,
)

/**
 * [repeat] is once, daily, days, every or monthly; [time] is `HH:mm` on the person's clock. A month's day is a date,
 * of which 31 is always the last day, or the one of [days] in its first to last [week].
 */
@Serializable
data class ReminderSchedule(
    val repeat: String,
    val time: String? = null,
    val days: List<String>? = null,
    val date: String? = null,
    val everyMinutes: Int? = null,
    val dayOfMonth: Int? = null,
    val week: String? = null,
)

/** One for a cooking session names its plan and has no [schedule] of its own. */
@Serializable
data class NewReminder(
    val kind: String,
    val title: String? = null,
    val note: String? = null,
    val schedule: ReminderSchedule? = null,
    val channels: List<String>,
    val mealPlanId: String? = null,
    val prepSessionId: String? = null,
    val prepTime: String? = null,
    val leadMinutes: Int? = null,
)

/** Only what is not null changes. An empty [note] removes it. */
@Serializable
data class ChangeReminder(
    val title: String? = null,
    val note: String? = null,
    val schedule: ReminderSchedule? = null,
    val channels: List<String>? = null,
    val enabled: Boolean? = null,
    val prepTime: String? = null,
    val leadMinutes: Int? = null,
)
