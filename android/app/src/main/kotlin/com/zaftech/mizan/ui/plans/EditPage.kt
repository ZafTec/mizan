package com.zaftech.mizan.ui.plans

import androidx.activity.compose.BackHandler
import androidx.compose.foundation.layout.ColumnScope
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.ui.Editing
import com.zaftech.mizan.ui.ErrorNote
import com.zaftech.mizan.ui.FormPage
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.PrimaryButton
import com.zaftech.mizan.ui.RemoveDialog

/** A form with its button below, that asks before it drops what was typed. */
@Composable
internal fun EditPage(
    title: String,
    state: Editing<*>,
    missing: PlanMissing?,
    save: String,
    onBack: () -> Unit,
    onSave: () -> Unit,
    busy: String = stringResource(R.string.saving_food),
    content: @Composable ColumnScope.() -> Unit,
) {
    var leaving by rememberSaveable { mutableStateOf(false) }
    val leave = { if (state.changed) leaving = true else onBack() }
    BackHandler(enabled = state.changed) { leaving = true }
    FormPage(
        title,
        leave,
        bottom = {
            state.error?.let { ErrorNote(it) }
            if (state.changed) missing?.let { MutedText(stringResource(it.text), Modifier.padding(bottom = 8.dp)) }
            PrimaryButton(if (state.busy) busy else save, onSave, Modifier.fillMaxWidth(), enabled = missing == null && !state.busy)
        },
        content,
    )
    if (leaving) {
        RemoveDialog(
            stringResource(R.string.discard_changes_title),
            stringResource(R.string.discard_changes_body),
            onConfirm = onBack,
            onDismiss = { leaving = false },
            confirm = stringResource(R.string.discard),
        )
    }
}
