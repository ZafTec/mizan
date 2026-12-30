package com.zaftech.mizan.ui.workouts

import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.input.KeyboardCapitalization
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.api.LoggedWorkout
import com.zaftech.mizan.ui.ErrorNote
import com.zaftech.mizan.ui.ListPage
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.PrimaryButton
import com.zaftech.mizan.ui.Rule
import com.zaftech.mizan.ui.SecondaryButton
import com.zaftech.mizan.ui.SectionHeader

@Composable
fun FinishedScreen(
    logged: LoggedWorkout,
    end: SessionEnd,
    onDone: () -> Unit,
    onShare: (caption: String) -> Unit,
    onSaveAsTemplate: () -> Unit,
) {
    var caption by rememberSaveable { mutableStateOf("") }
    ListPage(
        stringResource(R.string.workout_complete),
        onDone,
        bottom = { PrimaryButton(stringResource(R.string.done), onDone, Modifier.fillMaxWidth()) },
    ) {
        item("totals") { MutedText("${exercisesText(logged.totalExercises)} · ${setsText(logged.totalSets)}") }
        if (logged.personalRecords.isNotEmpty()) {
            item("records") {
                Rule(Modifier.padding(top = 20.dp))
                SectionHeader(stringResource(R.string.personal_records))
            }
            items(logged.personalRecords) { record ->
                val before = record.previousBest?.takeIf { it > 0 }
                ExerciseLine(
                    record.exerciseName,
                    "${measureText(record.measure, record.value)} · " +
                        if (before == null) stringResource(R.string.first_record) else stringResource(R.string.record_before, measureText(record.measure, before)),
                    notes = null,
                    supersetWithNext = false,
                )
            }
        }
        if (logged.unlockedAchievements.isNotEmpty()) {
            item("achievements") {
                Rule(Modifier.padding(top = 20.dp))
                SectionHeader(stringResource(R.string.achievements))
                MutedText(logged.unlockedAchievements.joinToString(" · ") { it.name })
            }
        }
        item("share") {
            Rule(Modifier.padding(top = 20.dp))
            SectionHeader(stringResource(R.string.share_title))
            end.error?.let { ErrorNote(it) }
            if (end.shared) {
                MutedText(stringResource(R.string.shared))
            } else {
                OutlinedTextField(
                    caption,
                    { caption = it.take(280) },
                    Modifier.fillMaxWidth(),
                    label = { Text(stringResource(R.string.caption)) },
                    keyboardOptions = KeyboardOptions(KeyboardCapitalization.Sentences),
                )
                SecondaryButton(stringResource(R.string.share), { onShare(caption) }, Modifier.padding(top = 12.dp), enabled = !end.busy)
            }
        }
        item("template") {
            Rule(Modifier.padding(top = 20.dp))
            SectionHeader(stringResource(R.string.template))
            SecondaryButton(stringResource(R.string.save_as_template), onSaveAsTemplate)
        }
    }
}
