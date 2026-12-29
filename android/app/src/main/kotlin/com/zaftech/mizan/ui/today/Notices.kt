package com.zaftech.mizan.ui.today

import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.padding
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.Rule
import com.zaftech.mizan.ui.SecondaryButton
import com.zaftech.mizan.ui.SectionHeader
import com.zaftech.mizan.update.AppUpdate

/** What the phone itself has to say on Today: a new version, and notifications it does not let through. */
data class Notices(
    val update: AppUpdate = AppUpdate.None,
    val notificationsOff: Boolean = false,
    val onUpdate: () -> Unit = {},
    val onNotifications: () -> Unit = {},
)

@Composable
fun UpdateNotice(update: AppUpdate, onUpdate: () -> Unit) {
    val (text, action) = when (update) {
        AppUpdate.None -> return
        AppUpdate.Available -> R.string.update_available to R.string.update_now
        AppUpdate.Downloading -> R.string.update_downloading to null
        AppUpdate.Ready -> R.string.update_ready to R.string.update_restart
    }
    Column(Modifier.padding(vertical = 8.dp)) {
        MutedText(stringResource(text))
        if (action != null) SecondaryButton(stringResource(action), onUpdate, Modifier.padding(top = 8.dp))
    }
}

@Composable
fun NotificationsNotice(onTurnOn: () -> Unit) {
    Column {
        Rule(Modifier.padding(top = 24.dp))
        SectionHeader(stringResource(R.string.notifications))
        MutedText(stringResource(R.string.notifications_off))
        SecondaryButton(stringResource(R.string.notifications_turn_on), onTurnOn, Modifier.padding(top = 12.dp))
    }
}
