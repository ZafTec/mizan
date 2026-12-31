package com.zaftech.mizan.ui.notices

import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.padding
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalConfiguration
import androidx.compose.ui.res.pluralStringResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import com.zaftech.mizan.R
import com.zaftech.mizan.api.IdempotencyKey
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.api.NewReminder
import com.zaftech.mizan.ui.Chips
import com.zaftech.mizan.ui.Choices
import com.zaftech.mizan.ui.DateDialog
import com.zaftech.mizan.ui.EditViewModel
import com.zaftech.mizan.ui.Heading
import com.zaftech.mizan.ui.LinkRow
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.SwitchRow
import com.zaftech.mizan.ui.TimeRow
import com.zaftech.mizan.ui.Words
import com.zaftech.mizan.ui.dateText
import com.zaftech.mizan.ui.optional
import com.zaftech.mizan.ui.plans.EditPage
import java.time.DayOfWeek
import java.time.LocalDate
import java.time.LocalTime
import java.time.format.TextStyle

class EditReminderViewModel(private val api: MizanApi, private val before: ReminderForm) : EditViewModel<ReminderForm>(before) {
    private val key = IdempotencyKey<NewReminder>()

    fun save() {
        val form = state.value.form
        if (form.missing != null) return
        save {
            if (form.id == null) {
                val new = form.create()
                api.createReminder(new, key.of(new)).also { key.done() }
            } else {
                form.id.also { api.changeReminder(it, form.changeFrom(before)) }
            }
        }
    }
}

/** [choosesAbout] when the page it was opened from does not say what the reminder is about. */
@Composable
fun EditReminderScreen(model: EditReminderViewModel, choosesAbout: Boolean, onBack: () -> Unit) {
    val state by model.state.collectAsStateWithLifecycle()
    val form = state.form
    val new = form.id == null
    EditPage(
        stringResource(if (new) R.string.remind_me else R.string.edit_reminder),
        state,
        form.missing,
        stringResource(if (new) R.string.set_reminder else R.string.save_changes),
        onBack,
        model::save,
    ) {
        if (choosesAbout) {
            Choices(About.entries - About.Cooking, form.about, { stringResource(it.text) }, { about -> model.change { it.copy(about = about) } })
        } else if (new) {
            MutedText(form.cooking?.title ?: stringResource(form.about.text))
        }
        Words(
            form.title,
            { text -> model.change { it.copy(title = text.take(LONGEST_TITLE)) } },
            when {
                !new -> stringResource(R.string.session_title)
                form.about == About.Other -> stringResource(R.string.remind_about)
                else -> optional(R.string.session_title)
            },
            Modifier.padding(top = 8.dp),
            singleLine = true,
        )
        Words(form.note, { text -> model.change { it.copy(note = text.take(LONGEST_NOTE)) } }, optional(R.string.notes), Modifier.padding(top = 8.dp))
        if (form.about == About.Cooking) BeforeCooking(form, model::change) else HowOften(form, model::change)
        Heading(R.string.send_it_to)
        Channel.entries.forEach { channel ->
            SwitchRow(stringResource(channel.text), stringResource(channel.detail), channel in form.channels, { on ->
                model.change { it.copy(channels = if (on) it.channels + channel else it.channels - channel) }
            })
        }
    }
}

@Composable
private fun BeforeCooking(form: ReminderForm, onChange: ((ReminderForm) -> ReminderForm) -> Unit) = Column {
    Heading(R.string.when_to_remind)
    TimeRow(stringResource(R.string.cooking_starts), LocalTime.parse(form.prepTime)) { time -> onChange { it.copy(prepTime = "$time") } }
    val leads = (LEADS + form.leadMinutes).distinct().sorted()
    Choices(
        leads,
        form.leadMinutes,
        { if (it == 0) stringResource(R.string.when_it_starts) else stringResource(R.string.time_before, duration(it)) },
        { lead -> onChange { it.copy(leadMinutes = lead) } },
        Modifier.padding(vertical = 8.dp),
    )
}

@Composable
private fun HowOften(form: ReminderForm, onChange: ((ReminderForm) -> ReminderForm) -> Unit) = Column {
    val row = Modifier.padding(vertical = 4.dp)
    Heading(R.string.when_to_remind)
    Choices(Repeat.entries, form.repeat, { stringResource(it.text) }, { repeat -> onChange { it.copy(repeat = repeat) } }, row)
    when (form.repeat) {
        Repeat.Daily -> Unit
        Repeat.Days -> Chips(ReminderForm.WEEK_DAYS, { it in form.days }, { weekday(it) }, { day ->
            onChange { it.copy(days = if (day in it.days) it.days - day else it.days + day) }
        }, row)
        Repeat.Monthly -> {
            Choices(listOf(null) + WEEKS.keys, form.week, { stringResource(WEEKS[it] ?: R.string.on_a_date) }, { week ->
                onChange { it.copy(week = week) }
            }, row)
            if (form.week == null) {
                Choices((1..LAST_DAY).toList(), form.monthDay, { if (it == LAST_DAY) stringResource(R.string.last_day) else "$it" }, { day ->
                    onChange { it.copy(monthDay = day) }
                }, row)
            } else {
                Choices(ReminderForm.WEEK_DAYS, form.weekday, { weekday(it) }, { day -> onChange { it.copy(weekday = day) } }, row)
            }
        }
        Repeat.Once -> OnDate(LocalDate.parse(form.date)) { date -> onChange { it.copy(date = "$date") } }
        Repeat.Every -> {
            val intervals = (HOURS.map { it * 60 } + form.everyMinutes).distinct().sorted()
            Choices(intervals, form.everyMinutes, { duration(it) }, { every -> onChange { it.copy(everyMinutes = every) } }, row)
        }
    }
    if (form.asksTime) TimeRow(stringResource(R.string.at_time), LocalTime.parse(form.time)) { time -> onChange { it.copy(time = "$time") } }
}

@Composable
private fun OnDate(date: LocalDate, onDate: (LocalDate) -> Unit) {
    var choosing by rememberSaveable { mutableStateOf(false) }
    LinkRow(stringResource(R.string.on_day), dateText(date, "EEEdMMMMyyyy"), { choosing = true }, opens = false)
    if (choosing) DateDialog(date, { choosing = false }, onDate)
}

@Composable
private fun duration(minutes: Int): String = when {
    minutes % ReminderForm.DAY == 0 -> (minutes / ReminderForm.DAY).let { pluralStringResource(R.plurals.days_long, it, it) }
    minutes % 60 == 0 -> (minutes / 60).let { pluralStringResource(R.plurals.hours_long, it, it) }
    else -> pluralStringResource(R.plurals.minutes_long, minutes, minutes)
}

@Composable
private fun weekday(key: String): String =
    DayOfWeek.of(ReminderForm.WEEK_DAYS.indexOf(key) + 1).getDisplayName(TextStyle.SHORT, LocalConfiguration.current.locales[0])

private val WEEKS = mapOf(
    "first" to R.string.week_first,
    "second" to R.string.week_second,
    "third" to R.string.week_third,
    "fourth" to R.string.week_fourth,
    "last" to R.string.week_last,
)
private val LEADS = listOf(30, 60, 120, ReminderForm.DAY)
private val HOURS = listOf(1, 2, 3, 4, 6, 8, 12)

/** The API's name for the last day of any month. */
private const val LAST_DAY = 31
private const val LONGEST_TITLE = 120
private const val LONGEST_NOTE = 500
