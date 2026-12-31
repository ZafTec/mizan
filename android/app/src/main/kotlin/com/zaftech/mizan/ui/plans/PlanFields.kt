package com.zaftech.mizan.ui.plans

import android.text.format.DateFormat
import androidx.annotation.StringRes
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.MaterialTheme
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
import androidx.compose.ui.res.pluralStringResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.api.BudgetCheck
import com.zaftech.mizan.ui.Chips
import com.zaftech.mizan.ui.Choices
import com.zaftech.mizan.ui.DateDialog
import com.zaftech.mizan.ui.HairRule
import com.zaftech.mizan.ui.Heading
import com.zaftech.mizan.ui.IconAction
import com.zaftech.mizan.ui.LinkRow
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.NumberField
import com.zaftech.mizan.ui.QuietButton
import com.zaftech.mizan.ui.SecondaryButton
import com.zaftech.mizan.ui.SectionHeader
import com.zaftech.mizan.ui.Words
import com.zaftech.mizan.ui.atEdge
import com.zaftech.mizan.ui.atStart
import com.zaftech.mizan.ui.dateText
import com.zaftech.mizan.ui.money
import com.zaftech.mizan.ui.optional
import com.zaftech.mizan.ui.typed
import java.time.LocalDate
import java.time.LocalTime
import java.time.ZoneId
import java.util.Date

private const val LONGEST_PLAN_NAME = 120

internal typealias ChangePlan = ((PlanForm) -> PlanForm) -> Unit

/** Without [days] the plan's length is not the person's to choose, as with a template. */
@Composable
internal fun PlanBasics(form: PlanForm, onChange: ChangePlan, days: Boolean = true) =
    Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
        Words(
            form.name,
            { text -> onChange { it.copy(name = text.take(LONGEST_PLAN_NAME)) } },
            optional(R.string.name),
            singleLine = true,
        )
        var choosing by rememberSaveable { mutableStateOf(false) }
        LinkRow(
            stringResource(R.string.plan_start),
            form.start?.let { dateText(it, "EEEdMMMMyyyy") } ?: stringResource(R.string.not_set),
            { choosing = true },
            opens = false,
        )
        if (choosing) DateDialog(form.start ?: LocalDate.now(), { choosing = false }) { date -> onChange { it.copy(start = date) } }
        Row(horizontalArrangement = Arrangement.spacedBy(12.dp)) {
            if (days) {
                NumberField(form.days, { text -> onChange { it.copy(days = text) } }, stringResource(R.string.plan_days), Modifier.weight(1f))
            }
            NumberField(form.people, { text -> onChange { it.copy(people = text) } }, stringResource(R.string.plan_people), Modifier.weight(1f))
        }
    }

@Composable
internal fun PlanBudgetFields(form: PlanForm, onChange: ChangePlan, check: BudgetCheck?) {
    Heading(R.string.plan_budget)
    Row(horizontalArrangement = Arrangement.spacedBy(12.dp)) {
        NumberField(form.weekly, { text -> onChange { it.copy(weekly = text) } }, stringResource(R.string.budget_a_week), Modifier.weight(1f))
        NumberField(form.daily, { text -> onChange { it.copy(daily = text) } }, stringResource(R.string.budget_a_day), Modifier.weight(1f))
    }
    if (check == null) return
    Column(Modifier.padding(top = 8.dp).semantics { liveRegion = LiveRegionMode.Polite }) {
        val least = check.leastWeekly
        if (check.level != "short" || least == null) {
            MutedText(check.message)
        } else {
            val people = form.peopleCount ?: 1
            Text(stringResource(R.string.budget_short), style = MaterialTheme.typography.labelLarge)
            MutedText(pluralStringResource(R.plurals.budget_least, people, money(least, check.currency), people))
            Row(Modifier.atStart(), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                QuietButton(stringResource(R.string.budget_use, money(least, check.currency)), {
                    onChange { it.copy(weekly = typed(least), daily = "") }
                })
                QuietButton(stringResource(R.string.no_budget), { onChange { it.copy(weekly = "", daily = "") } })
            }
        }
    }
}

@Composable
internal fun PlanTargetFields(form: PlanForm, onChange: ChangePlan, all: Boolean = true) {
    Heading(R.string.daily_targets)
    Choices(MacroMode.entries, form.mode, { stringResource(it.label) }, { mode -> onChange { it.copy(mode = mode) } })
    MutedText(stringResource(form.mode.hint), Modifier.padding(vertical = 8.dp))
    Row(horizontalArrangement = Arrangement.spacedBy(12.dp)) {
        NumberField(form.calories, { text -> onChange { it.copy(calories = text) } }, stringResource(R.string.calories_field), Modifier.weight(1f))
        NumberField(form.protein, { text -> onChange { it.copy(protein = text) } }, stringResource(R.string.target_protein), Modifier.weight(1f))
    }
    if (!all) return
    Row(Modifier.padding(top = 8.dp), horizontalArrangement = Arrangement.spacedBy(12.dp)) {
        NumberField(form.carbs, { text -> onChange { it.copy(carbs = text) } }, stringResource(R.string.target_carbs), Modifier.weight(1f))
        NumberField(form.fat, { text -> onChange { it.copy(fat = text) } }, stringResource(R.string.target_fat), Modifier.weight(1f))
    }
}

/** When to eat, when to cook, and which foods to keep to. [onPick] asks for a food to allow, or else to forbid. */
@Composable
internal fun PlanHabitFields(form: PlanForm, onChange: ChangePlan, names: Map<String, String>, onPick: (allowed: Boolean) -> Unit) {
    Heading(R.string.eating_window)
    TimeRow(R.string.eat_from, form.from) { time -> onChange { it.copy(from = time) } }
    TimeRow(R.string.eat_until, form.until) { time -> onChange { it.copy(until = time) } }

    Heading(R.string.plan_cooking)
    Choices(
        listOf(false, true),
        form.inBatches,
        { stringResource(if (it) R.string.cook_in_batches else R.string.cook_daily) },
        { batches -> onChange { it.copy(inBatches = batches) } },
    )
    if (form.inBatches) {
        MutedText(stringResource(R.string.cooking_days), Modifier.padding(top = 8.dp))
        Chips(
            (0..<(form.dayCount ?: 0)).toList(),
            { it in form.cookingDays },
            { stringResource(R.string.day_number, it + 1) },
            { day -> onChange { it.copy(cookingDays = if (day in it.cookingDays) it.cookingDays - day else it.cookingDays + day) } },
        )
    }

    Heading(R.string.plan_foods)
    Foods(R.string.allowed_foods, R.string.allowed_foods_hint, form.allowed, names, { onPick(true) }) { food ->
        onChange { it.copy(allowed = it.allowed - food) }
    }
    Foods(R.string.forbidden_foods, null, form.forbidden, names, { onPick(false) }) { food ->
        onChange { it.copy(forbidden = it.forbidden - food) }
    }
}

internal fun PlanForm.with(food: PickedFood, allow: Boolean): PlanForm = when {
    (if (allow) allowed else forbidden).any { it.id == food.id } -> this
    allow -> copy(allowed = allowed + food)
    else -> copy(forbidden = forbidden + food)
}

@Composable
private fun Foods(
    @StringRes title: Int,
    @StringRes hint: Int?,
    foods: List<PickedFood>,
    names: Map<String, String>,
    onAdd: () -> Unit,
    onRemove: (PickedFood) -> Unit,
) {
    val name = stringResource(title)
    SectionHeader(name) { IconAction(R.drawable.ic_plus, stringResource(R.string.add_to, name), onAdd, Modifier.atEdge()) }
    if (hint != null) MutedText(stringResource(hint), Modifier.padding(bottom = 8.dp))
    foods.forEach { food ->
        val called = food.name ?: names[food.id] ?: stringResource(R.string.food)
        HairRule()
        Row(Modifier.fillMaxWidth().heightIn(min = 48.dp), verticalAlignment = Alignment.CenterVertically) {
            Text(called, Modifier.weight(1f))
            IconAction(R.drawable.ic_x, stringResource(R.string.remove_named, called), { onRemove(food) }, Modifier.atEdge())
        }
    }
}

@OptIn(ExperimentalMaterial3Api::class)
@Composable
private fun TimeRow(@StringRes name: Int, time: LocalTime?, onTime: (LocalTime?) -> Unit) {
    var choosing by rememberSaveable { mutableStateOf(false) }
    val clock = DateFormat.getTimeFormat(LocalContext.current)
    LinkRow(
        stringResource(name),
        time?.let { clock.format(Date.from(LocalDate.now().atTime(it).atZone(ZoneId.systemDefault()).toInstant())) } ?: stringResource(R.string.not_set),
        { choosing = true },
        opens = false,
    )
    if (!choosing) return
    val picker = rememberTimePickerState(time?.hour ?: 12, time?.minute ?: 0, DateFormat.is24HourFormat(LocalContext.current))
    AlertDialog(
        onDismissRequest = { choosing = false },
        title = { Text(stringResource(name), style = MaterialTheme.typography.titleLarge) },
        text = { TimeInput(picker) },
        confirmButton = {
            QuietButton(stringResource(R.string.choose), {
                choosing = false
                onTime(LocalTime.of(picker.hour, picker.minute))
            })
        },
        dismissButton = {
            QuietButton(stringResource(if (time == null) R.string.cancel else R.string.clear), {
                choosing = false
                onTime(null)
            })
        },
        shape = MaterialTheme.shapes.small,
    )
}

/** Opens the rules that most plans do without. */
@Composable
internal fun MoreRules(onOpen: () -> Unit) =
    SecondaryButton(stringResource(R.string.more_rules), onOpen, Modifier.padding(top = 24.dp).fillMaxWidth())
