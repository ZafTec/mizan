package com.zaftech.mizan.ui.notices

import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.items
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.api.ChangeReminder
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.api.Reminder
import com.zaftech.mizan.api.ReminderPage
import com.zaftech.mizan.ui.HairRule
import com.zaftech.mizan.ui.Loaded
import com.zaftech.mizan.ui.LoadedPage
import com.zaftech.mizan.ui.LoadingViewModel
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.Options
import com.zaftech.mizan.ui.PrimaryButton
import com.zaftech.mizan.ui.RemoveDialog
import com.zaftech.mizan.ui.SwitchLine
import com.zaftech.mizan.ui.atEdge

class RemindersViewModel(private val api: MizanApi) : LoadingViewModel<ReminderPage>() {
    override suspend fun load() = api.reminders()

    fun turn(reminder: Reminder, on: Boolean) = change { api.changeReminder(reminder.id, ChangeReminder(enabled = on)) }

    fun delete(reminder: Reminder) = change { api.deleteReminder(reminder.id) }
}

@Composable
fun RemindersScreen(
    state: Loaded<ReminderPage>,
    model: RemindersViewModel,
    onBack: () -> Unit,
    onAdd: () -> Unit,
    onEdit: (Reminder) -> Unit,
    tabs: @Composable () -> Unit,
) {
    var deleting by remember { mutableStateOf<Reminder?>(null) }
    LoadedPage(
        stringResource(R.string.notifications),
        state,
        onBack,
        model::refresh,
        tabs = tabs,
        bottom = { PrimaryButton(stringResource(R.string.add_reminder), onAdd, Modifier.fillMaxWidth()) },
    ) { page ->
        item("count") {
            val text = if (page.isPro) R.string.reminders_on else R.string.reminders_on_free
            MutedText(stringResource(text, page.activeCount, page.activeLimit), Modifier.padding(bottom = 8.dp))
        }
        if (page.items.isEmpty()) item("none") { MutedText(stringResource(R.string.no_reminders)) }
        items(page.items, key = Reminder::id) { reminder ->
            Column {
                HairRule()
                Row(verticalAlignment = Alignment.CenterVertically) {
                    SwitchLine(reminder.title, whenText(reminder), reminder.enabled, { model.turn(reminder, it) }, Modifier.weight(1f))
                    Options(reminder.title, Modifier.atEdge()) { option ->
                        option(R.string.edit) { onEdit(reminder) }
                        option(R.string.delete) { deleting = reminder }
                    }
                }
            }
        }
    }
    deleting?.let { reminder ->
        RemoveDialog(
            stringResource(R.string.delete_reminder_title),
            stringResource(R.string.delete_reminder_body, reminder.title),
            onConfirm = {
                deleting = null
                model.delete(reminder)
            },
            onDismiss = { deleting = null },
            confirm = stringResource(R.string.delete),
        )
    }
}

@Composable
private fun whenText(reminder: Reminder): String {
    val next = reminder.nextRunText
    return when {
        !reminder.enabled -> stringResource(R.string.reminder_off, reminder.summary)
        next != null -> stringResource(R.string.reminder_next, reminder.summary, next)
        else -> stringResource(R.string.reminder_over, reminder.summary)
    }
}
