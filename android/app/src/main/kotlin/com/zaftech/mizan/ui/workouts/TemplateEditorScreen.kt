package com.zaftech.mizan.ui.workouts

import androidx.activity.compose.BackHandler
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.offset
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.foundation.lazy.itemsIndexed
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.input.KeyboardCapitalization
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.ui.ErrorNote
import com.zaftech.mizan.ui.IconAction
import com.zaftech.mizan.ui.ListPage
import com.zaftech.mizan.ui.LoadingRows
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.NamedNumber
import com.zaftech.mizan.ui.PrimaryButton
import com.zaftech.mizan.ui.QuietButton
import com.zaftech.mizan.ui.RemoveDialog
import com.zaftech.mizan.ui.Rule
import com.zaftech.mizan.ui.SecondaryButton
import com.zaftech.mizan.ui.SectionHeader
import com.zaftech.mizan.ui.atEdge
import com.zaftech.mizan.workouts.Tracking
import kotlin.math.roundToInt

@Composable
fun TemplateEditorScreen(
    state: TemplateEditorState,
    isNew: Boolean,
    onBack: () -> Unit,
    onRetry: () -> Unit,
    onChange: ((TemplateForm) -> TemplateForm) -> Unit,
    onAddExercise: () -> Unit,
    onSave: () -> Unit,
) {
    var leaving by remember { mutableStateOf(false) }
    val leave = { if (state.changed) leaving = true else onBack() }
    BackHandler(enabled = state.changed, onBack = leave)
    val form = state.form

    ListPage(
        stringResource(if (isNew) R.string.new_template else R.string.edit_template),
        leave,
        bottom = {
            PrimaryButton(stringResource(R.string.save_template), onSave, Modifier.fillMaxWidth(), enabled = state.canSave)
        },
    ) {
        state.error?.let { error -> item("error") { ErrorNote(error, onRetry = onRetry.takeIf { form == null }) } }
        if (form == null) {
            if (state.busy) item("loading") { LoadingRows() }
            return@ListPage
        }
        item("about") { About(form, onChange) }
        itemsIndexed(form.rows, key = { _, row -> row.uid }) { index, row ->
            RowBlock(row, index, form.rows.lastIndex, onChange)
        }
        item("add") {
            Rule(Modifier.padding(top = 20.dp))
            if (form.rows.isEmpty()) MutedText(stringResource(R.string.no_exercises_yet), Modifier.padding(top = 12.dp))
            SecondaryButton(
                stringResource(R.string.add_exercise), onAddExercise, Modifier.padding(top = 20.dp), enabled = form.rows.size < 30,
            )
        }
    }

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

@Composable
private fun About(form: TemplateForm, onChange: ((TemplateForm) -> TemplateForm) -> Unit) {
    val sentences = KeyboardOptions(KeyboardCapitalization.Sentences)
    Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
        OutlinedTextField(
            form.name,
            { text -> onChange { it.copy(name = text.take(100)) } },
            Modifier.fillMaxWidth(),
            label = { Text(stringResource(R.string.name)) },
            singleLine = true,
            keyboardOptions = sentences,
        )
        OutlinedTextField(
            form.program,
            { text -> onChange { it.copy(program = text.take(100)) } },
            Modifier.fillMaxWidth(),
            label = { Text(stringResource(R.string.program)) },
            supportingText = { Text(stringResource(R.string.program_hint)) },
            singleLine = true,
            keyboardOptions = sentences,
        )
        if (form.program.isNotBlank()) {
            Number(R.string.session_order, form.order?.toDouble(), null, whole = true, max = 100.0) { value ->
                onChange { it.copy(order = value?.roundToInt()) }
            }
        }
        OutlinedTextField(
            form.notes,
            { text -> onChange { it.copy(notes = text.take(500)) } },
            Modifier.fillMaxWidth(),
            label = { Text(stringResource(R.string.notes)) },
            keyboardOptions = sentences,
        )
    }
}

@OptIn(ExperimentalLayoutApi::class)
@Composable
private fun RowBlock(row: TemplateRow, index: Int, last: Int, onChange: ((TemplateForm) -> TemplateForm) -> Unit) {
    val edit = { change: (TemplateRow) -> TemplateRow -> onChange { it.change(row.uid, change) } }
    Column {
        Rule(Modifier.padding(top = 20.dp))
        SectionHeader(row.name) {
            Row(Modifier.atEdge()) {
                if (index > 0) {
                    IconAction(R.drawable.ic_arrow_up, stringResource(R.string.move_up, row.name), { onChange { it.move(row.uid, -1) } })
                }
                if (index < last) {
                    IconAction(R.drawable.ic_arrow_down, stringResource(R.string.move_down, row.name), { onChange { it.move(row.uid, 1) } })
                }
                IconAction(
                    R.drawable.ic_trash,
                    stringResource(R.string.remove_named, row.name),
                    { onChange { form -> form.copy(rows = form.rows.filter { it.uid != row.uid }) } },
                )
            }
        }
        Choice(stringResource(R.string.target), Target.entries, row.target, { targetName(it) }) { target -> edit { it.copy(target = target) } }
        FlowRow(
            Modifier.padding(top = 8.dp),
            horizontalArrangement = Arrangement.spacedBy(8.dp),
            verticalArrangement = Arrangement.spacedBy(8.dp),
        ) {
            Number(R.string.set_count, row.sets?.toDouble(), row, whole = true, max = 50.0) { value -> edit { it.copy(sets = value?.roundToInt()) } }
            when (row.target) {
                Target.Reps -> Number(R.string.repetitions, row.reps?.toDouble(), row, whole = true) { value -> edit { it.copy(reps = value?.roundToInt()) } }
                Target.Time -> Number(R.string.time_seconds, row.seconds?.toDouble(), row, whole = true, max = 86_400.0) { value ->
                    edit { it.copy(seconds = value?.roundToInt()) }
                }
                Target.Distance -> Number(R.string.distance_km, row.meters?.div(1000), row) { value ->
                    edit { it.copy(meters = value?.times(1000)?.roundToInt()?.toDouble()) }
                }
            }
            if (row.tracking == Tracking.WeightReps) {
                Number(R.string.start_kg, row.weightKg, row) { value -> edit { it.copy(weightKg = value) } }
            }
            Number(R.string.rest_seconds, row.restMax?.toDouble(), row, whole = true, max = 3600.0) { value ->
                edit { it.copy(restMax = value?.roundToInt()) }
            }
        }
        if (row.canProgress) {
            Choice(stringResource(R.string.progression), Progression.entries, row.progression, { progressionName(it) }) { progression ->
                edit { it.copy(progression = progression) }
            }
            if (row.progression != Progression.None) {
                Number(R.string.step_kg, row.stepKg ?: DEFAULT_STEP_KG, row, max = 100.0) { value -> edit { it.copy(stepKg = value ?: 0.0) } }
            }
        }
        OutlinedTextField(
            row.notes,
            { text -> edit { it.copy(notes = text.take(500)) } },
            Modifier.fillMaxWidth().padding(top = 8.dp),
            label = { Text(stringResource(R.string.notes)) },
            keyboardOptions = KeyboardOptions(KeyboardCapitalization.Sentences),
        )
        if (index < last) {
            QuietButton(
                stringResource(if (row.supersetWithNext) R.string.end_superset else R.string.make_superset),
                { edit { it.copy(supersetWithNext = !it.supersetWithNext) } },
                // Lines its text up with the rest; the button keeps its padding.
                Modifier.offset(x = (-12).dp),
            )
        }
    }
}

@Composable
private fun Number(
    name: Int,
    value: Double?,
    row: TemplateRow?,
    whole: Boolean = false,
    max: Double = 1000.0,
    onChange: (Double?) -> Unit,
) {
    val label = stringResource(name)
    val description = if (row == null) label else stringResource(R.string.value_of, label, row.name)
    NamedNumber(label, value, onChange, description, Modifier.width(100.dp), whole = whole, max = max)
}

@Composable
private fun targetName(target: Target) = stringResource(
    when (target) {
        Target.Reps -> R.string.repetitions
        Target.Time -> R.string.tracking_time
        Target.Distance -> R.string.tracking_distance
    },
)

@Composable
private fun progressionName(progression: Progression) = stringResource(
    when (progression) {
        Progression.None -> R.string.progression_none
        Progression.IncreaseAllEvenly -> R.string.progression_all
        Progression.IncreaseLowestSet -> R.string.progression_lowest
    },
)
