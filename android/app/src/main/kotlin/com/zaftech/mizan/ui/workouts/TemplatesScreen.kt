package com.zaftech.mizan.ui.workouts

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.lazy.itemsIndexed
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.api.WorkoutTemplate
import com.zaftech.mizan.ui.LinkRow
import com.zaftech.mizan.ui.Loaded
import com.zaftech.mizan.ui.LoadedPage
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.PrimaryButton
import com.zaftech.mizan.ui.RemoveDialog
import com.zaftech.mizan.ui.Rule
import com.zaftech.mizan.ui.SecondaryButton
import com.zaftech.mizan.ui.SectionHeader
import java.time.LocalDate

/** The person's programs, then their single templates, then Mizan's programs, each in its order. */
private fun List<WorkoutTemplate>.grouped(): Map<Pair<Boolean, String?>, List<WorkoutTemplate>> =
    sortedWith(
        compareBy<WorkoutTemplate> { it.isBuiltIn }
            .thenBy { it.programName == null }
            .thenBy { it.programName }
            .thenBy { it.sessionOrder }
            .thenBy { it.sortOrder }
            .thenBy { it.name },
    ).groupBy { it.isBuiltIn to it.programName }

@Composable
fun TemplatesScreen(
    state: Loaded<List<WorkoutTemplate>>,
    onBack: () -> Unit,
    onRefresh: () -> Unit,
    onNew: () -> Unit,
    onTemplate: (WorkoutTemplate) -> Unit,
) {
    LoadedPage(
        stringResource(R.string.templates),
        state,
        onBack,
        onRefresh,
        bottom = { PrimaryButton(stringResource(R.string.new_template), onNew, Modifier.fillMaxWidth()) },
    ) { templates ->
        if (templates.none { !it.isBuiltIn }) item("none") { MutedText(stringResource(R.string.no_templates)) }
        val groups = templates.grouped()
        val firstBuiltIn = groups.keys.firstOrNull { (builtIn, _) -> builtIn }
        groups.forEach { (group, members) ->
            val (builtIn, program) = group
            item("group-$builtIn-$program") {
                SectionHeader(
                    program ?: stringResource(if (builtIn) R.string.mizan_templates else R.string.your_templates),
                    Modifier.padding(top = 12.dp),
                )
                if (group == firstBuiltIn) MutedText(stringResource(R.string.built_in_hint), Modifier.padding(bottom = 8.dp))
            }
            items(members, key = { it.id }) { template ->
                LinkRow(
                    template.name,
                    namesText(template),
                    { onTemplate(template) },
                    trailing = if (template.isNext) stringResource(R.string.next_up) else null,
                )
            }
        }
    }
}

@OptIn(ExperimentalLayoutApi::class)
@Composable
fun TemplateScreen(
    state: Loaded<WorkoutTemplate?>,
    unfinished: Boolean,
    onBack: () -> Unit,
    onRefresh: () -> Unit,
    onStart: () -> Unit,
    onEdit: () -> Unit,
    onCopy: () -> Unit,
    onRemove: () -> Unit,
) {
    var removing by remember { mutableStateOf(false) }
    val start = askBeforeReplacing(unfinished)
    val template = state.value

    LoadedPage(
        template?.name ?: stringResource(R.string.template),
        state,
        onBack,
        onRefresh,
        bottom = {
            PrimaryButton(
                stringResource(R.string.start_workout),
                { start(onStart) },
                Modifier.fillMaxWidth(),
                enabled = template != null && !state.loading,
            )
        },
    ) { value ->
        val shown = checkNotNull(value)
        item("summary") {
            shown.lastLoggedOn?.let {
                MutedText(stringResource(R.string.last_done, shortDate(LocalDate.parse(it.take(10)))), Modifier.padding(bottom = 12.dp))
            }
            shown.notes?.let { MutedText(it, Modifier.padding(bottom = 12.dp)) }
        }
        itemsIndexed(shown.exercises) { _, exercise ->
            ExerciseLine(exercise.exerciseName, planText(exercise), exercise.notes, exercise.supersetWithNext)
        }
        item("actions") {
            Rule(Modifier.padding(top = 12.dp))
            FlowRow(Modifier.padding(top = 12.dp), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                if (!shown.isBuiltIn) SecondaryButton(stringResource(R.string.edit), onEdit, enabled = !state.loading)
                SecondaryButton(stringResource(R.string.copy), onCopy, enabled = !state.loading)
                if (!shown.isBuiltIn) SecondaryButton(stringResource(R.string.remove), { removing = true }, enabled = !state.loading)
            }
            if (shown.isBuiltIn) MutedText(stringResource(R.string.built_in_hint), Modifier.padding(top = 8.dp))
        }
    }

    if (removing) {
        RemoveDialog(
            stringResource(R.string.remove_template_title),
            stringResource(R.string.remove_template_body),
            onConfirm = {
                removing = false
                onRemove()
            },
            onDismiss = { removing = false },
        )
    }
}
