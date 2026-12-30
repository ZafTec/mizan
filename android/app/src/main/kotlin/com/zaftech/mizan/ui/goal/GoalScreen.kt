package com.zaftech.mizan.ui.goal

import androidx.compose.animation.AnimatedVisibility
import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.RowScope
import androidx.compose.foundation.layout.WindowInsets
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.offset
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.safeDrawing
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.DatePicker
import androidx.compose.material3.DatePickerDialog
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.material3.rememberDatePickerState
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.Color
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.api.CheckIn
import com.zaftech.mizan.api.MacroSplit
import com.zaftech.mizan.ui.ArrowButton
import com.zaftech.mizan.ui.Choices
import com.zaftech.mizan.ui.ErrorNote
import com.zaftech.mizan.ui.HairRule
import com.zaftech.mizan.ui.LinkRow
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.PrimaryButton
import com.zaftech.mizan.ui.QuietButton
import com.zaftech.mizan.ui.RemoveDialog
import com.zaftech.mizan.ui.Rule
import com.zaftech.mizan.ui.ScreenPadding
import com.zaftech.mizan.ui.SecondaryButton
import com.zaftech.mizan.ui.SectionHeader
import com.zaftech.mizan.ui.dateText
import com.zaftech.mizan.ui.figure
import com.zaftech.mizan.ui.measured
import com.zaftech.mizan.ui.theme.ledger
import java.time.Instant
import java.time.LocalDate
import java.time.ZoneOffset

@Composable
fun GoalScreen(state: GoalState, model: GoalViewModel, onBack: () -> Unit) {
    Scaffold(contentWindowInsets = WindowInsets.safeDrawing) { insets ->
        Column(Modifier.fillMaxSize().padding(insets), horizontalAlignment = Alignment.CenterHorizontally) {
            Row(Modifier.padding(start = 8.dp, end = ScreenPadding), verticalAlignment = Alignment.CenterVertically) {
                ArrowButton("‹", stringResource(R.string.back), onBack)
                SectionHeader(stringResource(R.string.goal), Modifier.weight(1f))
            }
            if (state.ready) {
                Form(state, model, Modifier.weight(1f).widthIn(max = 640.dp))
                // Outside the scroll, so the button stays above the keyboard.
                Rule()
                Save(state, model, Modifier.widthIn(max = 640.dp).padding(horizontal = ScreenPadding, vertical = 12.dp))
            } else {
                Column(Modifier.fillMaxWidth().padding(ScreenPadding)) {
                    state.error?.let { ErrorNote(it, onRetry = model::load) }
                    if (state.busy) MutedText(stringResource(R.string.loading))
                }
            }
        }
    }
}

@Composable
private fun Save(state: GoalState, model: GoalViewModel, modifier: Modifier) {
    Column(modifier) {
        state.error?.let { ErrorNote(it) }
        if (state.warnings.isEmpty()) {
            PrimaryButton(
                stringResource(if (state.busy) R.string.saving_goal else R.string.save_goal),
                model::save,
                Modifier.fillMaxWidth(),
                enabled = state.form.isValid && !state.busy,
            )
        } else {
            Column(
                Modifier.padding(bottom = 12.dp).semantics { liveRegion = LiveRegionMode.Polite },
                verticalArrangement = Arrangement.spacedBy(4.dp),
            ) {
                Text(stringResource(R.string.goal_saved_warnings), style = MaterialTheme.typography.labelLarge)
                state.warnings.forEach { MutedText(it) }
            }
            PrimaryButton(stringResource(R.string.done), model::finish, Modifier.fillMaxWidth())
        }
    }
}

@Composable
private fun Form(state: GoalState, model: GoalViewModel, modifier: Modifier) {
    val form = state.form
    Column(modifier.verticalScroll(rememberScrollState()).padding(horizontal = ScreenPadding, vertical = 8.dp)) {
        Choices(GoalType.entries, form.type, { stringResource(it.label) }, model::setType)

        Rule(Modifier.padding(top = 16.dp))
        SectionHeader(stringResource(R.string.daily_targets))
        Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
            GoalNumber(form, GoalField.Calories, stringResource(R.string.calories_field), model)
            Estimator(state, model)
            GoalNumber(form, GoalField.Protein, stringResource(R.string.field_grams, stringResource(R.string.protein)), model)
            GoalNumber(form, GoalField.Carbs, stringResource(R.string.field_grams, stringResource(R.string.carbs)), model)
            GoalNumber(form, GoalField.Fat, stringResource(R.string.field_grams, stringResource(R.string.fat)), model)
            // Drawn before the shares arrive, so that the fields below do not move under a finger.
            if (form.hasSplit) Split(state.split ?: MacroSplit())
            GoalNumber(form, GoalField.Fiber, stringResource(R.string.field_grams, stringResource(R.string.fiber)), model)
            GoalNumber(
                form, GoalField.ProteinShare, stringResource(R.string.field_percent, stringResource(R.string.protein_share)), model,
            )
        }

        Rule(Modifier.padding(top = 24.dp))
        SectionHeader(stringResource(R.string.body_targets)) { UnitChoice(form.pounds, R.string.unit_kg, R.string.unit_lb, model::setPounds) }
        Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
            val weightUnit = if (form.pounds) R.string.field_lb else R.string.field_kg
            GoalNumber(form, GoalField.Weight, stringResource(weightUnit, stringResource(R.string.target_weight)), model)
            GoalNumber(form, GoalField.BodyFat, stringResource(R.string.field_percent, stringResource(R.string.body_fat)), model)
            GoalNumber(form, GoalField.MuscleMass, stringResource(R.string.field_kg, stringResource(R.string.muscle_mass)), model)
            TargetDate(form.date, model::setDate)
        }

        Saved(state, model)
    }
}

@Composable
private fun GoalNumber(form: GoalForm, field: GoalField, label: String, model: GoalViewModel) {
    val wrong = when {
        !form.isWrong(field) -> null
        field == GoalField.Calories -> stringResource(R.string.whole_kcal)
        field.bounds != null && form.amount(field) != null ->
            stringResource(R.string.between, figure(field.bounds.start), figure(field.bounds.endInclusive))
        else -> stringResource(R.string.not_a_number)
    }
    NumberField(form.amounts[field].orEmpty(), { model.setAmount(field, it) }, label, Modifier.fillMaxWidth(), wrong)
}

@Composable
private fun NumberField(text: String, onChange: (String) -> Unit, label: String, modifier: Modifier = Modifier, wrong: String? = null) {
    OutlinedTextField(
        text,
        onChange,
        modifier,
        label = { Text(label) },
        isError = wrong != null,
        supportingText = wrong?.let { { Text(it) } },
        singleLine = true,
        keyboardOptions = KeyboardOptions(keyboardType = KeyboardType.Decimal, imeAction = ImeAction.Next),
    )
}

/** Two units to choose between. */
@Composable
private fun UnitChoice(second: Boolean, first: Int, other: Int, onSelect: (Boolean) -> Unit) =
    Choices(listOf(false, true), second, { stringResource(if (it) other else first) }, onSelect)

/** The three shares as one bar, and in words. */
@Composable
private fun Split(split: MacroSplit) {
    val parts = listOf(
        Triple(stringResource(R.string.protein), split.proteinPercent, MaterialTheme.ledger.teal),
        Triple(stringResource(R.string.carbs), split.carbsPercent, MaterialTheme.ledger.carbs),
        Triple(stringResource(R.string.fat), split.fatPercent, MaterialTheme.ledger.fat),
    )
    val drawn = parts.mapNotNull { (_, percent, color) -> percent?.takeIf { it > 0 }?.let { it.toFloat() to color } }
    val rest = 100f - drawn.map { it.first }.sum()
    Column(Modifier.padding(vertical = 8.dp).semantics(mergeDescendants = true) {}) {
        Row(Modifier.fillMaxWidth().height(8.dp).background(MaterialTheme.ledger.hair)) {
            drawn.forEach { (percent, color) -> Share(percent, color) }
            if (rest > 0) Share(rest, Color.Transparent)
        }
        MutedText(
            parts.mapNotNull { (name, percent, _) -> percent?.let { stringResource(R.string.split_part, name, figure(it)) } }
                .joinToString(" · "),
            Modifier.padding(top = 8.dp),
        )
        if (split.over) {
            Text(
                stringResource(R.string.split_over),
                color = MaterialTheme.colorScheme.error,
                style = MaterialTheme.typography.bodyMedium,
            )
        }
    }
}

@Composable
private fun RowScope.Share(percent: Float, color: Color) =
    Box(Modifier.weight(percent).fillMaxHeight().background(color))

@Composable
private fun Estimator(state: GoalState, model: GoalViewModel) {
    val form = state.estimateForm
    val estimate = state.estimate
    Column {
        LinkRow(
            stringResource(R.string.estimate_calories),
            if (estimate is Estimate.Ready) {
                stringResource(R.string.estimate_about, figure(estimate.calories))
            } else {
                stringResource(R.string.estimate_from)
            },
            model::toggleEstimator,
        )
        AnimatedVisibility(state.estimating) {
            Column(Modifier.padding(bottom = 16.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
                MutedText(stringResource(R.string.biological_sex))
                Choices(Sex.entries, form.sex, { stringResource(it.label) }, { model.setEstimate(form.copy(sex = it)) })
                NumberField(form.age, { model.setEstimate(form.copy(age = it)) }, stringResource(R.string.age), Modifier.fillMaxWidth())
                Row(horizontalArrangement = Arrangement.spacedBy(12.dp), verticalAlignment = Alignment.CenterVertically) {
                    NumberField(
                        form.weight,
                        { model.setEstimate(form.copy(weight = it)) },
                        stringResource(if (form.pounds) R.string.field_lb else R.string.field_kg, stringResource(R.string.weight)),
                        Modifier.weight(1f),
                    )
                    UnitChoice(form.pounds, R.string.unit_kg, R.string.unit_lb) { model.setEstimate(form.copy(pounds = it)) }
                }
                Row(horizontalArrangement = Arrangement.spacedBy(12.dp), verticalAlignment = Alignment.CenterVertically) {
                    if (form.inFeet) {
                        NumberField(
                            form.feet, { model.setEstimate(form.copy(feet = it)) }, stringResource(R.string.height_feet), Modifier.weight(1f),
                        )
                        NumberField(
                            form.inches, { model.setEstimate(form.copy(inches = it)) }, stringResource(R.string.height_inches), Modifier.weight(1f),
                        )
                    } else {
                        NumberField(
                            form.centimetres,
                            { model.setEstimate(form.copy(centimetres = it)) },
                            stringResource(R.string.field_cm, stringResource(R.string.height)),
                            Modifier.weight(1f),
                        )
                    }
                    UnitChoice(form.inFeet, R.string.unit_cm, R.string.unit_ft) { model.setEstimate(form.copy(inFeet = it)) }
                }
                MutedText(stringResource(R.string.activity_level))
                Choices(Activity.entries, form.activity, { stringResource(it.label) }, { model.setEstimate(form.copy(activity = it)) })
                MutedText(stringResource(form.activity.detail))
                when (estimate) {
                    Estimate.Missing -> MutedText(stringResource(R.string.estimate_missing))
                    Estimate.Waiting -> MutedText(stringResource(R.string.estimate_waiting))
                    Estimate.Impossible -> MutedText(stringResource(R.string.estimate_impossible))
                    is Estimate.Failed -> ErrorNote(estimate.error)
                    is Estimate.Ready -> SecondaryButton(
                        stringResource(R.string.use_estimate, figure(estimate.calories)),
                        { model.useEstimate(estimate.calories) },
                    )
                }
            }
        }
        HairRule()
    }
}

@OptIn(ExperimentalMaterial3Api::class)
@Composable
private fun TargetDate(date: LocalDate?, onDate: (LocalDate?) -> Unit) {
    var choosing by rememberSaveable { mutableStateOf(false) }
    Row(verticalAlignment = Alignment.CenterVertically) {
        LinkRow(
            stringResource(R.string.target_date),
            date?.let { dateText(it, "dMMMy") } ?: stringResource(R.string.target_date_none),
            { choosing = true },
            Modifier.weight(1f),
        )
        if (date != null) QuietButton(stringResource(R.string.clear_date), { onDate(null) })
    }
    if (choosing) {
        // The picker counts in days of UTC, whatever the phone's time zone.
        val picker = rememberDatePickerState((date ?: LocalDate.now()).atStartOfDay(ZoneOffset.UTC).toInstant().toEpochMilli())
        DatePickerDialog(
            onDismissRequest = { choosing = false },
            confirmButton = {
                QuietButton(stringResource(R.string.choose), {
                    choosing = false
                    picker.selectedDateMillis?.let { onDate(Instant.ofEpochMilli(it).atZone(ZoneOffset.UTC).toLocalDate()) }
                })
            },
            dismissButton = { QuietButton(stringResource(R.string.cancel), { choosing = false }) },
        ) { DatePicker(picker) }
    }
}

/** What belongs to the goal that is saved: its check-ins, and the way to remove it. */
@Composable
private fun Saved(state: GoalState, model: GoalViewModel) {
    var removing by remember { mutableStateOf<CheckIn?>(null) }
    var deleting by rememberSaveable { mutableStateOf(false) }

    if (state.checkIns.isNotEmpty()) {
        Rule(Modifier.padding(top = 24.dp))
        SectionHeader(stringResource(R.string.check_ins))
        state.checkIns.forEach { checkIn -> CheckInLine(checkIn) { removing = checkIn } }
    }
    if (state.goalId != null) {
        Rule(Modifier.padding(top = 24.dp))
        // Lines its text up with the rest; the button keeps its padding.
        QuietButton(stringResource(R.string.delete_goal), { deleting = true }, Modifier.offset(x = (-12).dp))
    }

    removing?.let { checkIn ->
        RemoveDialog(
            stringResource(R.string.delete_check_in_title, dateText(checkIn.day, "dMMMy")),
            stringResource(R.string.delete_check_in_body),
            onConfirm = {
                removing = null
                model.delete(checkIn)
            },
            onDismiss = { removing = null },
            confirm = stringResource(R.string.delete),
        )
    }
    if (deleting) {
        RemoveDialog(
            stringResource(R.string.delete_goal_title),
            stringResource(R.string.delete_goal_body),
            onConfirm = {
                deleting = false
                model.delete()
            },
            onDismiss = { deleting = false },
            confirm = stringResource(R.string.delete),
        )
    }
}

@Composable
private fun CheckInLine(checkIn: CheckIn, onSelect: () -> Unit) {
    HairRule()
    Column(
        Modifier
            .fillMaxWidth()
            .clickable(onClickLabel = stringResource(R.string.delete), onClick = onSelect)
            .heightIn(min = 48.dp)
            .padding(vertical = 8.dp),
    ) {
        Text(dateText(checkIn.day, "dMMMy"), style = MaterialTheme.typography.labelLarge)
        val calories = figure(checkIn.actualCalories)
        MutedText(
            checkIn.actualWeight?.let { stringResource(R.string.check_in_weight, calories, measured(it)) }
                ?: stringResource(R.string.kcal, calories),
        )
        checkIn.notes?.takeIf { it.isNotBlank() }?.let { MutedText(it) }
    }
}
