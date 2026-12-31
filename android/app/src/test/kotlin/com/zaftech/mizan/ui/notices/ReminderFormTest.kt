package com.zaftech.mizan.ui.notices

import com.zaftech.mizan.api.Reminder
import com.zaftech.mizan.api.ReminderSchedule
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Test
import java.time.LocalDate

class ReminderFormTest {
    private val today = LocalDate.parse("2026-12-31")
    private val new = ReminderForm.new(null, null, today)

    @Test fun `each way to repeat sends only what it needs`() {
        val cases = mapOf(
            new to ReminderSchedule("daily", "07:00"),
            new.copy(repeat = Repeat.Days, days = setOf("sun", "mon")) to ReminderSchedule("days", "07:00", listOf("mon", "sun")),
            new.copy(repeat = Repeat.Once) to ReminderSchedule("once", "07:00", date = "2027-01-01"),
            new.copy(repeat = Repeat.Every, everyMinutes = 180) to ReminderSchedule("every", everyMinutes = 180),
            new.copy(repeat = Repeat.Every, everyMinutes = 2880) to ReminderSchedule("every", "07:00", everyMinutes = 2880),
            new.copy(repeat = Repeat.Monthly, monthDay = 31) to ReminderSchedule("monthly", "07:00", dayOfMonth = 31),
            new.copy(repeat = Repeat.Monthly, week = "last", weekday = "fri") to
                ReminderSchedule("monthly", "07:00", listOf("fri"), week = "last"),
            new.copy(about = About.Cooking, cooking = CookingSession("week", "batch", "Stew")) to null,
        )
        cases.forEach { (form, schedule) -> assertEquals(schedule, form.create().schedule) }
    }

    @Test fun `a reminder opens as it was set, so saving it changes no schedule`() {
        val reminder = Reminder("r", "workout", "Train", "", enabled = true, channels = listOf("push"))
        val cases = listOf(
            reminder.copy(repeat = "daily", time = "06:30"),
            reminder.copy(repeat = "days", time = "06:30", days = listOf("tue", "thu")),
            reminder.copy(repeat = "once", time = "06:30", date = "2027-02-03"),
            reminder.copy(repeat = "every", everyMinutes = 95),
            reminder.copy(repeat = "monthly", time = "06:30", dayOfMonth = 15),
            reminder.copy(repeat = "monthly", time = "06:30", days = listOf("wed"), week = "second"),
        )
        cases.forEach { saved ->
            val form = ReminderForm.of(saved, today)
            val schedule = form.create().schedule!!
            assertEquals(
                listOf(saved.repeat, saved.time, saved.days, saved.date, saved.everyMinutes, saved.dayOfMonth, saved.week),
                with(schedule) { listOf(repeat, time, days.orEmpty(), date, everyMinutes, dayOfMonth, week) },
            )
            assertNull(form.copy(title = "Train hard").changeFrom(form).schedule)
        }
    }

    @Test fun `a form says what it lacks`() {
        val cases = mapOf(
            new to null,
            new.copy(about = About.Other) to ReminderMissing.Title,
            new.copy(id = "r") to ReminderMissing.Title,
            new.copy(repeat = Repeat.Days, days = emptySet()) to ReminderMissing.Days,
            new.copy(channels = emptySet()) to ReminderMissing.Channels,
        )
        cases.forEach { (form, missing) -> assertEquals(missing, form.missing) }
    }
}
