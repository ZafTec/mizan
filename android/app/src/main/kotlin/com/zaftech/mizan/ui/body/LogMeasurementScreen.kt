package com.zaftech.mizan.ui.body

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.WindowInsets
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.safeDrawing
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.remember
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.focus.FocusRequester
import androidx.compose.ui.focus.focusRequester
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardCapitalization
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.ui.ErrorNote
import com.zaftech.mizan.ui.IconAction
import com.zaftech.mizan.ui.PrimaryButton
import com.zaftech.mizan.ui.Rule
import com.zaftech.mizan.ui.ScreenPadding
import com.zaftech.mizan.ui.SectionHeader
import com.zaftech.mizan.ui.dayName
import com.zaftech.mizan.ui.pageWidth
import java.time.LocalDate

@Composable
fun LogMeasurementScreen(
    state: LogMeasurementState,
    onBack: () -> Unit,
    onAmount: (Metric, String) -> Unit,
    onNotes: (String) -> Unit,
    onSave: () -> Unit,
) {
    val focus = remember { FocusRequester() }
    LaunchedEffect(Unit) { focus.requestFocus() }

    Scaffold(contentWindowInsets = WindowInsets.safeDrawing) { insets ->
        Column(Modifier.fillMaxSize().padding(insets).pageWidth()) {
            Row(Modifier.padding(horizontal = 8.dp), verticalAlignment = Alignment.CenterVertically) {
                IconAction(R.drawable.ic_chevron_left, stringResource(R.string.back), onBack)
                // The day it is written to, which is not always today.
                SectionHeader(dayName(state.date, LocalDate.now()), Modifier.weight(1f))
            }
            Column(
                Modifier.weight(1f).verticalScroll(rememberScrollState()).padding(horizontal = ScreenPadding, vertical = 8.dp),
                verticalArrangement = Arrangement.spacedBy(8.dp),
            ) {
                Metric.entries.forEach { metric ->
                    OutlinedTextField(
                        state.amounts[metric].orEmpty(),
                        { onAmount(metric, it) },
                        Modifier.fillMaxWidth().then(if (metric == Metric.Weight) Modifier.focusRequester(focus) else Modifier),
                        label = { Text(stringResource(metric.unit.field, stringResource(metric.label))) },
                        isError = state.isWrong(metric),
                        singleLine = true,
                        keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Decimal, imeAction = ImeAction.Next),
                    )
                }
                OutlinedTextField(
                    state.notes,
                    onNotes,
                    Modifier.fillMaxWidth(),
                    label = { Text(stringResource(R.string.notes)) },
                    keyboardOptions = KeyboardOptions(capitalization = KeyboardCapitalization.Sentences),
                )
            }
            // Outside the scroll, so the button stays above the keyboard.
            Rule()
            Column(Modifier.padding(horizontal = ScreenPadding, vertical = 12.dp)) {
                state.error?.let { ErrorNote(it) }
                PrimaryButton(
                    stringResource(if (state.saving) R.string.logging else R.string.log_measurement),
                    onSave,
                    Modifier.fillMaxWidth(),
                    enabled = state.canSave,
                )
            }
        }
    }
}
