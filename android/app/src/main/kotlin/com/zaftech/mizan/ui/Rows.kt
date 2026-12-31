package com.zaftech.mizan.ui

import android.text.format.DateFormat
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.selection.toggleable
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Switch
import androidx.compose.material3.Text
import androidx.compose.material3.TimeInput
import androidx.compose.material3.rememberTimePickerState
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import java.time.LocalDate
import java.time.LocalTime
import java.time.ZoneId
import java.util.Date

/** Something that is on or off, with a line above it. */
@Composable
fun SwitchRow(name: String, detail: String, on: Boolean, onChange: (Boolean) -> Unit) = Column {
    HairRule()
    SwitchLine(name, detail, on, onChange)
}

@Composable
fun SwitchLine(name: String, detail: String, on: Boolean, onChange: (Boolean) -> Unit, modifier: Modifier = Modifier) {
    Row(
        modifier
            .fillMaxWidth()
            .toggleable(on, role = Role.Switch, onValueChange = onChange)
            .heightIn(min = 48.dp)
            .padding(vertical = 8.dp),
        horizontalArrangement = Arrangement.spacedBy(12.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Column(Modifier.weight(1f)) {
            Text(name)
            if (detail.isNotEmpty()) MutedText(detail)
        }
        Switch(on, onCheckedChange = null)
    }
}

/** The time as the person's phone writes it. */
@Composable
fun timeText(time: LocalTime): String =
    DateFormat.getTimeFormat(LocalContext.current)
        .format(Date.from(LocalDate.now().atTime(time).atZone(ZoneId.systemDefault()).toInstant()))

@Composable
fun TimeRow(name: String, time: LocalTime, onTime: (LocalTime) -> Unit) = TimeRow(name, time, onTime, onClear = null)

/** A time to pick. With [onClear] it may also be none. */
@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun TimeRow(name: String, time: LocalTime?, onTime: (LocalTime) -> Unit, onClear: (() -> Unit)?) {
    var choosing by rememberSaveable { mutableStateOf(false) }
    LinkRow(name, time?.let { timeText(it) } ?: stringResource(R.string.not_set), { choosing = true }, opens = false)
    if (!choosing) return
    val picker = rememberTimePickerState(time?.hour ?: 12, time?.minute ?: 0, DateFormat.is24HourFormat(LocalContext.current))
    AlertDialog(
        onDismissRequest = { choosing = false },
        title = { Text(name, style = MaterialTheme.typography.titleLarge) },
        text = { TimeInput(picker) },
        confirmButton = {
            QuietButton(stringResource(R.string.choose), {
                choosing = false
                onTime(LocalTime.of(picker.hour, picker.minute))
            })
        },
        dismissButton = {
            QuietButton(stringResource(if (time == null || onClear == null) R.string.cancel else R.string.clear), {
                choosing = false
                if (time != null) onClear?.invoke()
            })
        },
        shape = MaterialTheme.shapes.small,
    )
}
