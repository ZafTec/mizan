package com.zaftech.mizan.ui.today

import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ExperimentalLayoutApi
import androidx.compose.foundation.layout.FlowRow
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.WindowInsets
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.safeDrawing
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.LazyListScope
import androidx.compose.foundation.lazy.items
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.material3.pulltorefresh.PullToRefreshBox
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.pluralStringResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.api.DailyNutrition
import com.zaftech.mizan.api.Hydration
import com.zaftech.mizan.api.Measurement
import com.zaftech.mizan.api.PlanEntry
import com.zaftech.mizan.api.Totals
import com.zaftech.mizan.api.Workout
import com.zaftech.mizan.ui.Bar
import com.zaftech.mizan.ui.ErrorNote
import com.zaftech.mizan.ui.HairRule
import com.zaftech.mizan.ui.IconAction
import com.zaftech.mizan.ui.LinkRow
import com.zaftech.mizan.ui.LoadingRows
import com.zaftech.mizan.ui.Macro
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.PageBar
import com.zaftech.mizan.ui.PrimaryButton
import com.zaftech.mizan.ui.QuietButton
import com.zaftech.mizan.ui.RemoveDialog
import com.zaftech.mizan.ui.Rule
import com.zaftech.mizan.ui.ScreenPadding
import com.zaftech.mizan.ui.SecondaryButton
import com.zaftech.mizan.ui.SectionHeader
import com.zaftech.mizan.ui.atEdge
import com.zaftech.mizan.ui.body.MeasurementDetails
import com.zaftech.mizan.ui.dayName
import com.zaftech.mizan.ui.figure
import com.zaftech.mizan.ui.mealName
import com.zaftech.mizan.ui.measured
import com.zaftech.mizan.ui.notices.UnreadDot
import com.zaftech.mizan.ui.pageWidth
import com.zaftech.mizan.ui.plans.Logging
import com.zaftech.mizan.ui.theme.ledger
import com.zaftech.mizan.ui.workouts.progressText
import com.zaftech.mizan.ui.workouts.summaryText
import com.zaftech.mizan.ui.workouts.workoutName
import com.zaftech.mizan.update.AppUpdate
import com.zaftech.mizan.workouts.WorkoutDraft
import java.time.LocalDate

private val WaterSteps = listOf(250, 500)

@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun TodayScreen(
    state: TodayState,
    notices: Notices,
    onMove: (Long) -> Unit,
    onRefresh: () -> Unit,
    onLog: (mealType: String?) -> Unit,
    onGoal: () -> Unit,
    onSetup: () -> Unit,
    onIdeas: () -> Unit,
    onAddWater: (Int) -> Unit,
    onRemove: (MealLine) -> Unit,
    onAddMeasurement: () -> Unit,
    onMeasurements: () -> Unit,
    unfinished: WorkoutDraft?,
    onWorkout: (Workout) -> Unit,
    onResumeWorkout: () -> Unit,
    onWorkouts: () -> Unit,
    logging: Logging,
    onPlan: (String) -> Unit,
    onLogPlanned: (List<PlanEntry>) -> Unit,
    onAsk: () -> Unit,
    onMore: () -> Unit,
    unread: Int,
    onNotices: () -> Unit,
    /** For a day opened from the history. */
    onBack: (() -> Unit)? = null,
) {
    var removing by remember { mutableStateOf<MealLine?>(null) }

    Scaffold(
        contentWindowInsets = WindowInsets.safeDrawing,
        topBar = { if (onBack != null) PageBar(stringResource(R.string.history), onBack) },
        bottomBar = {
            Column(Modifier.background(MaterialTheme.colorScheme.background).pageWidth()) {
                Rule()
                Row(
                    Modifier.navigationBarsPadding().padding(horizontal = ScreenPadding, vertical = 12.dp),
                    horizontalArrangement = Arrangement.spacedBy(8.dp),
                ) {
                    PrimaryButton(stringResource(R.string.log_entry), { onLog(null) }, Modifier.weight(1f))
                    IconAction(R.drawable.ic_message_circle, stringResource(R.string.ask), onAsk)
                    IconAction(R.drawable.ic_menu, stringResource(R.string.more), onMore, Modifier.atEdge())
                }
            }
        },
    ) { insets ->
        PullToRefreshBox(
            isRefreshing = state.loading && state.day != null,
            onRefresh = onRefresh,
            modifier = Modifier.fillMaxSize().padding(insets),
        ) {
            LazyColumn(
                Modifier.fillMaxSize().pageWidth(),
                contentPadding = PaddingValues(horizontal = ScreenPadding, vertical = 12.dp),
            ) {
                item("date") { DateHeader(state.date, state.today, unread, onNotices, onMove) }
                if (notices.update != AppUpdate.None) {
                    item("update") { UpdateNotice(notices.update, notices.onUpdate) }
                }
                state.error?.let { error ->
                    item("error") { ErrorNote(error, onRetry = onRefresh) }
                }
                val day = state.day
                if (day != null) {
                    item("nutrition") { NutritionSummary(day.nutrition, onGoal, onSetup, onIdeas.takeIf { state.date == state.today }) }
                    day.plan?.takeIf { it.day.entryCount > 0 }?.let { plan -> dayPlan(plan, logging, { onPlan(plan.planId) }, onLogPlanned) }
                    day.meals.forEach { meal -> meal(meal, onAdd = { onLog(meal.type) }, onSelect = { removing = it }) }
                    item("water") { Water(day.hydration, enabled = !state.busy, onAddWater) }
                    item("workouts") { DayWorkouts(day.workouts, unfinished, onWorkout, onResumeWorkout, onWorkouts) }
                    item("measurement") {
                        DayMeasurement(day.measurement, canAdd = !state.date.isAfter(state.today), onAddMeasurement, onMeasurements)
                    }
                } else {
                    if (state.loading) {
                        item("loading") { LoadingRows(Modifier.padding(vertical = 24.dp)) }
                    }
                    // Training goes on without a connection, also in an app that was closed meanwhile.
                    if (unfinished != null || !state.loading) {
                        item("workouts") { DayWorkouts(null, unfinished, onWorkout, onResumeWorkout, onWorkouts) }
                    }
                }
                if (notices.notificationsOff) {
                    item("notifications") { NotificationsNotice(notices.onNotifications) }
                }
            }
        }
    }

    removing?.let { line ->
        RemoveDialog(
            stringResource(R.string.remove_entry_title, line.name),
            stringResource(R.string.remove_entry_body),
            onConfirm = {
                removing = null
                onRemove(line)
            },
            onDismiss = { removing = null },
        )
    }
}

@Composable
private fun DateHeader(date: LocalDate, today: LocalDate, unread: Int, onNotices: () -> Unit, onMove: (Long) -> Unit) {
    Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
        Text(dayName(date, today), Modifier.weight(1f).semantics { heading() }, style = MaterialTheme.typography.headlineLarge)
        // A date is longer than "Today" and leaves no room for it.
        if (date == today) {
            Box {
                val name = if (unread == 0) stringResource(R.string.notifications) else pluralStringResource(R.plurals.notifications_unread, unread, unread)
                IconAction(R.drawable.ic_bell, name, onNotices)
                if (unread > 0) UnreadDot(Modifier.align(Alignment.TopEnd).padding(top = 10.dp, end = 10.dp))
            }
        }
        IconAction(R.drawable.ic_chevron_left, stringResource(R.string.previous_day), { onMove(-1) })
        IconAction(R.drawable.ic_chevron_right, stringResource(R.string.next_day), { onMove(1) }, Modifier.atEdge())
    }
}

@Composable
private fun NutritionSummary(day: DailyNutrition, onGoal: () -> Unit, onSetup: () -> Unit, onIdeas: (() -> Unit)?) {
    val target = day.targetCalories
    Column(Modifier.padding(top = 16.dp, bottom = 12.dp)) {
        // Beside both lines, so the button adds no height of its own.
        Row(verticalAlignment = Alignment.CenterVertically) {
            Column(Modifier.weight(1f)) {
                MutedText(stringResource(R.string.calories))
                Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                    Text(figure(day.totalCalories), Modifier.alignByBaseline(), style = MaterialTheme.typography.headlineLarge)
                    MutedText(
                        if (target != null) {
                            stringResource(R.string.kcal_of_target, figure(target))
                        } else {
                            stringResource(R.string.kcal, "").trim()
                        },
                        Modifier.alignByBaseline(),
                    )
                }
            }
            if (target != null && onIdeas != null) IconAction(R.drawable.ic_lightbulb, stringResource(R.string.meal_ideas), onIdeas)
            if (target != null) IconAction(R.drawable.ic_target, stringResource(R.string.goal), onGoal, Modifier.atEdge())
        }
        if (target != null) Bar(day.totalCalories, target, MaterialTheme.ledger.teal, Modifier.padding(top = 8.dp))
        Row(Modifier.padding(top = 20.dp), horizontalArrangement = Arrangement.spacedBy(16.dp)) {
            Macro(stringResource(R.string.protein), day.totalProtein, day.targetProtein, MaterialTheme.ledger.teal, Modifier.weight(1f))
            Macro(stringResource(R.string.carbs), day.totalCarbs, day.targetCarbs, MaterialTheme.ledger.carbs, Modifier.weight(1f))
            Macro(stringResource(R.string.fat), day.totalFat, day.targetFat, MaterialTheme.ledger.fat, Modifier.weight(1f))
        }
        if (target == null) {
            MutedText(stringResource(R.string.set_targets_why), Modifier.padding(top = 16.dp, bottom = 12.dp))
            FlowRow(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                SecondaryButton(stringResource(R.string.set_targets), onGoal)
                QuietButton(stringResource(R.string.talk_it_through), onSetup)
            }
        }
    }
}

private fun LazyListScope.meal(meal: Meal, onAdd: () -> Unit, onSelect: (MealLine) -> Unit) {
    item("meal-${meal.type}") {
        val name = mealName(meal.type)
        val add = stringResource(R.string.add_to_meal, name)
        Rule(Modifier.padding(top = 12.dp))
        SectionHeader(name) {
            meal.totals?.let { Text(stringResource(R.string.kcal, figure(it.calories)), style = MaterialTheme.typography.labelLarge) }
            IconAction(R.drawable.ic_plus, add, onAdd, Modifier.atEdge())
        }
        when {
            meal.totals != null -> MutedText(macros(meal.totals), Modifier.padding(bottom = 8.dp))
            meal.lines.isEmpty() -> MutedText(stringResource(R.string.nothing_logged), Modifier.padding(bottom = 8.dp))
        }
    }
    items(meal.lines, key = { it.id }) { line -> Line(line) { onSelect(line) } }
}

@Composable
private fun Line(line: MealLine, onSelect: () -> Unit) {
    HairRule()
    Row(
        Modifier
            .fillMaxWidth()
            .clickable(onClickLabel = stringResource(R.string.remove), onClick = onSelect)
            .heightIn(min = 48.dp)
            .padding(vertical = 8.dp),
        horizontalArrangement = Arrangement.spacedBy(12.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Column(Modifier.weight(1f)) {
            Text(line.name, style = MaterialTheme.typography.labelLarge)
            val macros = macros(line.totals)
            MutedText(line.grams?.let { "${stringResource(R.string.grams, figure(it))} · $macros" } ?: macros)
        }
        Text(figure(line.totals.calories), textAlign = TextAlign.End, style = MaterialTheme.typography.labelLarge)
    }
}

@Composable
private fun macros(totals: Totals) =
    stringResource(R.string.macros, figure(totals.protein), figure(totals.carbs), figure(totals.fat))

@OptIn(ExperimentalLayoutApi::class)
@Composable
private fun Water(hydration: Hydration, enabled: Boolean, onAdd: (Int) -> Unit) {
    Column {
        Rule(Modifier.padding(top = 12.dp))
        SectionHeader(stringResource(R.string.water)) {
            Text(
                stringResource(R.string.ml_of_target, figure(hydration.totalMl), figure(hydration.targetMl)),
                style = MaterialTheme.typography.labelLarge,
            )
        }
        Bar(hydration.percent, 100.0, MaterialTheme.ledger.teal)
        FlowRow(Modifier.padding(top = 12.dp), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            WaterSteps.forEach { step ->
                val label = stringResource(R.string.add_ml_description, figure(step))
                SecondaryButton(
                    stringResource(R.string.add_ml, figure(step)),
                    { onAdd(step) },
                    Modifier.semantics { contentDescription = label },
                    enabled = enabled,
                )
            }
        }
    }
}

/** The day's measurement, and the way to the others. A day that has not come cannot be measured. */
@OptIn(ExperimentalLayoutApi::class)
@Composable
private fun DayMeasurement(measurement: Measurement?, canAdd: Boolean, onAdd: () -> Unit, onAll: () -> Unit) {
    Column {
        Rule(Modifier.padding(top = 24.dp))
        SectionHeader(stringResource(R.string.measurements)) {
            measurement?.weightKg?.let { Text(stringResource(R.string.kg, measured(it)), style = MaterialTheme.typography.labelLarge) }
        }
        if (measurement == null) MutedText(stringResource(R.string.nothing_measured)) else MeasurementDetails(measurement)
        FlowRow(Modifier.padding(top = 12.dp), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            if (canAdd) SecondaryButton(stringResource(R.string.add_measurement), onAdd)
            SecondaryButton(stringResource(R.string.all_measurements), onAll)
        }
    }
}

@OptIn(ExperimentalLayoutApi::class)
@Composable
private fun DayWorkouts(
    /** Null while the day is unknown. */
    workouts: List<Workout>?,
    unfinished: WorkoutDraft?,
    onWorkout: (Workout) -> Unit,
    onResume: () -> Unit,
    onAll: () -> Unit,
) {
    Column {
        Rule(Modifier.padding(top = 24.dp))
        SectionHeader(stringResource(R.string.workouts))
        if (unfinished != null) {
            MutedText("${workoutName(unfinished.name)} · ${progressText(unfinished)}", Modifier.padding(bottom = 8.dp))
        } else if (workouts?.isEmpty() == true) {
            MutedText(stringResource(R.string.no_workouts))
        }
        workouts?.forEach { workout -> LinkRow(workoutName(workout.name), summaryText(workout), { onWorkout(workout) }) }
        FlowRow(Modifier.padding(top = 12.dp), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            if (unfinished != null) SecondaryButton(stringResource(R.string.resume_workout), onResume)
            SecondaryButton(stringResource(R.string.all_workouts), onAll)
        }
    }
}
