package com.zaftech.mizan.ui.notices

import androidx.annotation.StringRes
import com.zaftech.mizan.R
import com.zaftech.mizan.api.ChangeReminder
import com.zaftech.mizan.api.NewReminder
import com.zaftech.mizan.api.Reminder
import com.zaftech.mizan.api.ReminderSchedule
import com.zaftech.mizan.ui.plans.Missing
import kotlinx.serialization.Serializable
import java.time.LocalDate

/** What a reminder is about, by the API's names. */
enum class About(val key: String, @param:StringRes val text: Int) {
    Workout("workout", R.string.about_workout),
    Meal("meal_log", R.string.about_meal),
    Measurements("measurement", R.string.measurements),
    Other("custom", R.string.about_other),

    /** Comes some time before a cooking session of a meal plan, from which only it is made. */
    Cooking("pre_cook", R.string.about_cooking),
}

enum class Repeat(@param:StringRes val text: Int) {
    Daily(R.string.repeat_daily),
    Days(R.string.repeat_days),
    Monthly(R.string.repeat_monthly),
    Once(R.string.repeat_once),
    Every(R.string.repeat_every),
}

enum class ReminderMissing(@param:StringRes override val text: Int) : Missing {
    Title(R.string.reminder_needs_title),
    Days(R.string.reminder_needs_days),
    Channels(R.string.reminder_needs_channels),
}

/** The cooking session a new reminder is for. */
@Serializable
data class CookingSession(val plan: String, val session: String, val title: String)

/** Without an [id] it is a new one. A [week] makes the monthly one fall on its [weekday], and else on the [monthDay]. */
data class ReminderForm(
    val id: String? = null,
    val about: About = About.Workout,
    val title: String = "",
    val note: String = "",
    val repeat: Repeat = Repeat.Daily,
    val time: String = "07:00",
    val days: Set<String> = WORKING_DAYS,
    val date: String,
    val everyMinutes: Int = 120,
    val monthDay: Int = 1,
    val week: String? = null,
    val weekday: String = "sun",
    val prepTime: String = "18:00",
    val leadMinutes: Int = 60,
    val channels: Set<Channel> = Channel.entries.toSet(),
    val cooking: CookingSession? = null,
) {
    val missing: ReminderMissing?
        get() = when {
            title.isBlank() && (about == About.Other || id != null) -> ReminderMissing.Title
            about != About.Cooking && repeat == Repeat.Days && days.isEmpty() -> ReminderMissing.Days
            channels.isEmpty() -> ReminderMissing.Channels
            else -> null
        }

    /** The API wants a time for what repeats in whole days. */
    val asksTime get() = repeat != Repeat.Every || everyMinutes % DAY == 0

    fun create() = NewReminder(
        kind = about.key,
        title = title.trim().ifEmpty { null },
        note = note.trim().ifEmpty { null },
        schedule = schedule(),
        channels = channelKeys(),
        mealPlanId = cooking?.plan,
        prepSessionId = cooking?.session,
        prepTime = prepTime.takeIf { about == About.Cooking },
        leadMinutes = leadMinutes.takeIf { about == About.Cooking },
    )

    /** The schedule only when it differs from [before]: sending it again would count an interval from now. */
    fun changeFrom(before: ReminderForm) = ChangeReminder(
        title = title.trim(),
        note = note.trim(),
        schedule = schedule().takeIf { it != before.schedule() },
        channels = channelKeys(),
        prepTime = prepTime.takeIf { it != before.prepTime },
        leadMinutes = leadMinutes.takeIf { it != before.leadMinutes },
    )

    private fun channelKeys() = Channel.entries.filter { it in channels }.map(Channel::key)

    private fun schedule(): ReminderSchedule? = when {
        about == About.Cooking -> null
        repeat == Repeat.Daily -> ReminderSchedule("daily", time)
        repeat == Repeat.Days -> ReminderSchedule("days", time, days = WEEK_DAYS.filter { it in days })
        repeat == Repeat.Once -> ReminderSchedule("once", time, date = date)
        repeat == Repeat.Every -> ReminderSchedule("every", time.takeIf { asksTime }, everyMinutes = everyMinutes)
        week != null -> ReminderSchedule("monthly", time, days = listOf(weekday), week = week)
        else -> ReminderSchedule("monthly", time, dayOfMonth = monthDay)
    }

    companion object {
        const val DAY = 24 * 60
        val WEEK_DAYS = listOf("mon", "tue", "wed", "thu", "fri", "sat", "sun")
        private val WORKING_DAYS = WEEK_DAYS.take(5).toSet()

        fun new(about: About?, cooking: CookingSession?, today: LocalDate) =
            ReminderForm(about = about ?: About.Workout, cooking = cooking, date = "${today.plusDays(1)}")

        fun of(reminder: Reminder, today: LocalDate): ReminderForm {
            val new = new(About.entries.find { it.key == reminder.kind } ?: About.Other, null, today)
            return new.copy(
                id = reminder.id,
                title = reminder.title,
                note = reminder.note.orEmpty(),
                repeat = when (reminder.repeat) {
                    "days" -> Repeat.Days
                    "monthly" -> Repeat.Monthly
                    "once" -> Repeat.Once
                    "every" -> Repeat.Every
                    else -> Repeat.Daily
                },
                time = reminder.time ?: new.time,
                days = if (reminder.repeat == "days") reminder.days.toSet() else new.days,
                date = reminder.date ?: new.date,
                everyMinutes = reminder.everyMinutes ?: new.everyMinutes,
                monthDay = reminder.dayOfMonth ?: new.monthDay,
                week = reminder.week,
                weekday = reminder.days.singleOrNull() ?: new.weekday,
                prepTime = reminder.prepTime ?: new.prepTime,
                leadMinutes = reminder.leadMinutes ?: new.leadMinutes,
                channels = Channel.entries.filter { it.key in reminder.channels }.toSet(),
            )
        }
    }
}
