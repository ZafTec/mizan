package com.zaftech.mizan.ui.plans

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.selection.selectable
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.RadioButton
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.pluralStringResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.unit.dp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import com.zaftech.mizan.R
import com.zaftech.mizan.api.PlanTemplate
import com.zaftech.mizan.ui.Choices
import com.zaftech.mizan.ui.ErrorNote
import com.zaftech.mizan.ui.HairRule
import com.zaftech.mizan.ui.Heading
import com.zaftech.mizan.ui.Loaded
import com.zaftech.mizan.ui.LoadingRows
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.NumberField
import com.zaftech.mizan.ui.Options
import com.zaftech.mizan.ui.RemoveDialog
import com.zaftech.mizan.ui.SecondaryButton
import com.zaftech.mizan.ui.SwitchLine
import com.zaftech.mizan.ui.Words
import com.zaftech.mizan.ui.atEdge
import com.zaftech.mizan.ui.dateText
import com.zaftech.mizan.ui.mealName
import com.zaftech.mizan.ui.money
import com.zaftech.mizan.ui.optional
import java.time.LocalDate

private const val LONGEST_WISH = 1000
private const val LONGEST_TEXT = 255
private const val LONGEST_ENTRY_NOTE = 1000
private const val LONGEST_SESSION_NOTE = 2000

@Composable
fun NewPlanScreen(
    model: NewPlanViewModel,
    templates: Loaded<PlanTemplates>,
    onDeleteTemplate: (PlanTemplate) -> Unit,
    onBack: () -> Unit,
    /** The name of the client that the plan is for. */
    client: String? = null,
) {
    val state by model.state.collectAsStateWithLifecycle()
    val check by model.budget.check.collectAsStateWithLifecycle()
    val household by model.household.collectAsStateWithLifecycle()
    val form = state.form
    val change: ChangePlan = { edit -> model.change { it.copy(plan = edit(it.plan)) } }
    var allowing by rememberSaveable { mutableStateOf<Boolean?>(null) }
    var everyRule by rememberSaveable { mutableStateOf(false) }
    allowing?.let { allow ->
        return FoodPicker(model.finder, { allowing = null }, onRecipe = null) { food -> change { it.with(PickedFood(food.id, food.name), allow) } }
    }
    val drafts = form.from == PlanFrom.Assistant
    EditPage(
        if (client == null) stringResource(R.string.new_plan) else stringResource(R.string.plan_for, client),
        state,
        form.missing,
        stringResource(if (drafts) R.string.draft_plan else R.string.create_plan),
        onBack,
        model::save,
        busy = stringResource(if (drafts) R.string.assistant_writing else R.string.saving_food),
    ) {
        if (client != null) MutedText(stringResource(R.string.client_plan_lead, client), Modifier.padding(bottom = 12.dp))
        Choices(
            // The assistant drafts from the person's own records, not a client's.
            if (client == null) PlanFrom.entries else PlanFrom.entries - PlanFrom.Assistant,
            form.from,
            { stringResource(it.label) },
            { from -> model.change { it.copy(from = from) } },
            Modifier.padding(bottom = 16.dp),
        )
        if (form.from == PlanFrom.Template) {
            Templates(templates, form.template, onDeleteTemplate) { template ->
                model.change { it.copy(template = template, plan = it.plan.copy(people = template.people.toString())) }
            }
        }
        if (drafts) {
            Words(
                form.wishes,
                { text -> model.change { it.copy(wishes = text.take(LONGEST_WISH)) } },
                optional(R.string.plan_wishes),
                Modifier.padding(bottom = 8.dp),
                hint = stringResource(R.string.plan_wishes_hint),
            )
        }
        PlanBasics(form.plan, change, days = form.from != PlanFrom.Template)
        PlanBudgetFields(form.plan, change, check.takeIf { client == null && form.from != PlanFrom.Template })
        val kept = form.template?.rules?.weeklyBudget?.takeIf { form.from == PlanFrom.Template && form.plan.weekly.isBlank() && form.plan.daily.isBlank() }
        if (kept != null) {
            val amount = form.template.rules.currency?.let { money(kept, it) } ?: kept.toString()
            MutedText(stringResource(R.string.template_budget_kept, amount), Modifier.padding(top = 8.dp))
        }
        // A draft of the assistant is for its reader to accept first.
        household?.takeUnless { drafts }?.let { home ->
            SwitchLine(
                stringResource(R.string.share_with, home.name),
                stringResource(R.string.share_with_detail),
                form.shared,
                { shared -> model.change { it.copy(shared = shared) } },
                Modifier.padding(top = 16.dp),
            )
        }
        when (form.from) {
            PlanFrom.Template -> Unit
            PlanFrom.Assistant -> PlanTargetFields(form.plan, change)
            PlanFrom.Empty -> if (everyRule) {
                PlanTargetFields(form.plan, change)
                PlanHabitFields(form.plan, change, emptyMap()) { allowing = it }
            } else {
                MoreRules { everyRule = true }
            }
        }
    }
}

@Composable
private fun Templates(
    state: Loaded<PlanTemplates>,
    chosen: PlanTemplate?,
    onDelete: (PlanTemplate) -> Unit,
    onChoose: (PlanTemplate) -> Unit,
) = Column(Modifier.padding(bottom = 16.dp)) {
    var deleting by rememberSaveable { mutableStateOf<String?>(null) }
    val templates = state.value
    state.error?.let { ErrorNote(it) }
    if (templates == null) {
        if (state.error == null) LoadingRows()
        return@Column
    }
    if (templates.items.isEmpty()) MutedText(stringResource(R.string.no_plan_templates))
    templates.items.forEach { template ->
        val name = template.name ?: stringResource(R.string.template)
        HairRule()
        Row(verticalAlignment = Alignment.CenterVertically) {
            Row(
                Modifier
                    .weight(1f)
                    .selectable(template.id == chosen?.id, role = Role.RadioButton) { onChoose(template) }
                    .padding(vertical = 12.dp),
                horizontalArrangement = Arrangement.spacedBy(12.dp),
                verticalAlignment = Alignment.CenterVertically,
            ) {
                RadioButton(template.id == chosen?.id, onClick = null)
                Column {
                    Text(name, style = MaterialTheme.typography.labelLarge)
                    MutedText(
                        listOf(
                            pluralStringResource(R.plurals.days, template.durationDays, template.durationDays),
                            pluralStringResource(R.plurals.entries, template.entryCount, template.entryCount),
                        ).joinToString(" · "),
                    )
                }
            }
            if (template.ownerId != null && template.ownerId == templates.viewer) {
                Options(name, Modifier.atEdge()) { option -> option(R.string.delete) { deleting = template.id } }
            }
        }
    }
    templates.items.find { it.id == deleting }?.let { template ->
        RemoveDialog(
            stringResource(R.string.delete_list_title, template.name ?: stringResource(R.string.template)),
            stringResource(R.string.delete_plan_template_body),
            onConfirm = {
                deleting = null
                onDelete(template)
            },
            onDismiss = { deleting = null },
            confirm = stringResource(R.string.delete),
        )
    }
}

@Composable
fun EditPlanScreen(model: EditPlanViewModel, onBack: () -> Unit) {
    val state by model.state.collectAsStateWithLifecycle()
    val check by model.budget.check.collectAsStateWithLifecycle()
    val names by model.names.collectAsStateWithLifecycle()
    var allowing by rememberSaveable { mutableStateOf<Boolean?>(null) }
    allowing?.let { allow ->
        return FoodPicker(model.finder, { allowing = null }, onRecipe = null) { food ->
            model.change { it.with(PickedFood(food.id, food.name), allow) }
        }
    }
    val form = state.form
    EditPage(stringResource(R.string.change_plan), state, form.missing, stringResource(R.string.save_changes), onBack, model::save) {
        PlanBasics(form, model::change)
        PlanBudgetFields(form, model::change, check)
        PlanTargetFields(form, model::change)
        PlanHabitFields(form, model::change, names) { allowing = it }
    }
}

@Composable
fun PlanEntryScreen(plan: PlanOutline, model: PlanEntryViewModel, onBack: () -> Unit) {
    val state by model.state.collectAsStateWithLifecycle()
    val form = state.form
    var picking by rememberSaveable { mutableStateOf(false) }
    if (picking) {
        return FoodPicker(
            model.finder,
            { picking = false },
            onRecipe = { recipe -> model.change { it.copy(recipeId = recipe.id, foodId = null, name = recipe.title, amount = "1") } },
            onFood = { food -> model.change { it.copy(foodId = food.id, recipeId = null, name = food.name, amount = "100") } },
        )
    }
    val isNew = form.id == null
    EditPage(
        stringResource(if (isNew) R.string.add_entry else R.string.change_entry),
        state,
        form.missing,
        stringResource(if (isNew) R.string.add_to_plan else R.string.save_changes),
        onBack,
        model::save,
    ) {
        Choices(EntryKind.entries, form.kind, { stringResource(it.label) }, { kind -> model.change { it.copy(kind = kind) } })
        Column(Modifier.padding(vertical = 12.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
            when (form.kind) {
                EntryKind.Dish -> {
                    if (form.isPicked) Text(form.name, style = MaterialTheme.typography.titleLarge)
                    SecondaryButton(stringResource(if (form.isPicked) R.string.choose_another else R.string.pick_dish), { picking = true })
                    if (form.isPicked) {
                        NumberField(
                            form.amount,
                            { text -> model.change { it.copy(amount = text) } },
                            stringResource(if (form.recipeId != null) R.string.amount_servings else R.string.amount_grams),
                            Modifier.fillMaxWidth(),
                        )
                    }
                }
                EntryKind.Text -> Words(
                    form.text,
                    { text -> model.change { it.copy(text = text.take(LONGEST_TEXT)) } },
                    stringResource(R.string.entry_text_label),
                    hint = stringResource(R.string.entry_text_hint),
                )
                EntryKind.Note -> Words(
                    form.text,
                    { text -> model.change { it.copy(text = text.take(LONGEST_TEXT)) } },
                    stringResource(R.string.entry_note_label),
                    hint = stringResource(R.string.entry_note_hint),
                )
            }
        }
        Heading(R.string.meal)
        Choices(SLOTS, form.slot.uppercase(), { mealName(it) }, { slot -> model.change { it.copy(slot = slot) } })
        DayChoice(plan, form.day) { day -> model.change { it.copy(day = day) } }
        if (form.kind != EntryKind.Note) {
            if (plan.sessions.isNotEmpty()) {
                Heading(R.string.cooked_in)
                Choices(
                    listOf(null) + plan.sessions,
                    plan.sessions.find { it.id == form.session },
                    { it?.title ?: stringResource(R.string.no_session) },
                    { session -> model.change { it.copy(session = session?.id) } },
                )
            }
            Words(
                form.notes,
                { text -> model.change { it.copy(notes = text.take(LONGEST_ENTRY_NOTE)) } },
                optional(R.string.notes),
                Modifier.padding(top = 16.dp),
            )
        }
    }
}

@Composable
fun PrepSessionScreen(plan: PlanOutline, model: PrepSessionViewModel, onBack: () -> Unit) {
    val state by model.state.collectAsStateWithLifecycle()
    val form = state.form
    val isNew = form.id == null
    EditPage(
        stringResource(if (isNew) R.string.add_session else R.string.change_session),
        state,
        form.missing,
        stringResource(if (isNew) R.string.add_to_plan else R.string.save_changes),
        onBack,
        model::save,
    ) {
        Words(
            form.title,
            { text -> model.change { it.copy(title = text.take(LONGEST_TEXT)) } },
            stringResource(R.string.session_title),
            singleLine = true,
            hint = stringResource(R.string.session_title_hint),
        )
        DayChoice(plan, form.day) { day -> model.change { it.copy(day = day) } }
        Words(
            form.notes,
            { text -> model.change { it.copy(notes = text.take(LONGEST_SESSION_NOTE)) } },
            optional(R.string.notes),
            Modifier.padding(top = 16.dp),
        )
    }
}

@Composable
private fun DayChoice(plan: PlanOutline, day: Int, onDay: (Int) -> Unit) {
    Heading(R.string.plan_day)
    val start = plan.start?.let(LocalDate::parse)
    Choices(
        (0..<plan.days).toList(),
        day,
        { index -> start?.plusDays(index.toLong())?.let { dateText(it, "EEEd") } ?: stringResource(R.string.day_number, index + 1) },
        onDay,
    )
}
