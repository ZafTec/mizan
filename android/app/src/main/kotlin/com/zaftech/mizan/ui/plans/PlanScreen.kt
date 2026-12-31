package com.zaftech.mizan.ui.plans

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ColumnScope
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyListScope
import androidx.compose.foundation.lazy.items
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.pluralStringResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.api.MealPlan
import com.zaftech.mizan.api.PlanBudget
import com.zaftech.mizan.api.PlanDay
import com.zaftech.mizan.api.PlanEntry
import com.zaftech.mizan.api.PlanSlot
import com.zaftech.mizan.api.PlanTargets
import com.zaftech.mizan.api.PrepSession
import com.zaftech.mizan.ui.Bar
import com.zaftech.mizan.ui.BudgetBar
import com.zaftech.mizan.ui.Choices
import com.zaftech.mizan.ui.ErrorNote
import com.zaftech.mizan.ui.HairRule
import com.zaftech.mizan.ui.Loaded
import com.zaftech.mizan.ui.LoadedPage
import com.zaftech.mizan.ui.Macro
import com.zaftech.mizan.ui.MoneyFact
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.Options
import com.zaftech.mizan.ui.PrimaryButton
import com.zaftech.mizan.ui.RemoveDialog
import com.zaftech.mizan.ui.Rule
import com.zaftech.mizan.ui.SecondaryButton
import com.zaftech.mizan.ui.SectionHeader
import com.zaftech.mizan.ui.dateText
import com.zaftech.mizan.ui.figure
import com.zaftech.mizan.ui.foods.confidenceName
import com.zaftech.mizan.ui.mealName
import com.zaftech.mizan.ui.money
import com.zaftech.mizan.ui.theme.ledger
import java.time.LocalDate

class PlanActions(
    val onBack: () -> Unit,
    val onRecipe: (String) -> Unit,
    val onFood: (String) -> Unit,
    val onList: (String) -> Unit,
)

@Composable
fun PlanScreen(state: Loaded<PlanPage>, logging: Logging, model: PlanViewModel, actions: PlanActions) {
    var picked by rememberSaveable { mutableStateOf<Int?>(null) }
    var deleting by rememberSaveable { mutableStateOf(false) }
    val today = LocalDate.now()
    val name = state.value?.plan?.let { it.name ?: stringResource(R.string.meal_plan) }.orEmpty()
    LoadedPage(
        name,
        state,
        actions.onBack,
        model::refresh,
        bottom = state.value?.let { page -> { Answers(page, name, enabled = !state.loading, model, actions.onList) } },
        trailing = { page -> if (page.plan.canEdit) PlanOptions(page.plan, name, model::setStatus) { deleting = true } },
    ) { page ->
        val plan = page.plan
        val day = plan.days.find { it.dayIndex == picked } ?: plan.days.find { it.date == today.toString() } ?: plan.days.firstOrNull()
        item("facts") { Facts(page) }
        item("money") { PlanMoney(plan) }
        if (day != null) {
            item("days") {
                Rule(Modifier.padding(top = 12.dp))
                Choices(plan.days, day, { dayTitle(it, today, "EEEd") }, { picked = it.dayIndex }, Modifier.padding(vertical = 8.dp))
            }
            logging.error?.let { error -> item("logging") { ErrorNote(error) } }
            // A draft is followed once it is accepted.
            val onLog: ((PlanEntry) -> Unit)? = if (page.canAnswer) null else { entry -> model.log(day, entry) }
            day(plan, day, today, logging, onLog, actions)
        }
        if (plan.prepSessions.isNotEmpty()) cooking(plan.prepSessions)
        if (plan.unpricedItems.isNotEmpty()) {
            item("unpriced") {
                Rule(Modifier.padding(top = 24.dp))
                SectionHeader(stringResource(R.string.plan_unpriced))
                MutedText(plan.unpricedItems.joinToString { it.name }, Modifier.padding(bottom = 8.dp))
            }
        }
    }
    if (deleting) {
        RemoveDialog(
            stringResource(R.string.delete_list_title, name),
            stringResource(R.string.delete_plan_body),
            onConfirm = {
                deleting = false
                model.delete()
            },
            onDismiss = { deleting = false },
            confirm = stringResource(R.string.delete),
        )
    }
}

/** What to do with the plan next: answer a draft, or shop for it. */
@Composable
private fun ColumnScope.Answers(page: PlanPage, name: String, enabled: Boolean, model: PlanViewModel, onList: (String) -> Unit) {
    val list = page.plan.shoppingListId
    val wide = Modifier.fillMaxWidth()
    if (page.canAnswer) {
        Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            SecondaryButton(stringResource(R.string.decline_plan), { model.answer(false) }, Modifier.weight(1f), enabled)
            PrimaryButton(stringResource(R.string.accept_plan), { model.answer(true) }, Modifier.weight(1f), enabled)
        }
    } else if (list != null) {
        PrimaryButton(stringResource(R.string.open_shopping_list), { onList(list) }, wide)
    } else {
        val listName = stringResource(R.string.plan_list_name, name)
        PrimaryButton(stringResource(R.string.make_shopping_list), { model.makeList(listName) }, wide, enabled && page.plan.entryCount > 0)
    }
}

@Composable
private fun PlanOptions(plan: MealPlan, name: String, onStatus: (String) -> Unit, onDelete: () -> Unit) = Options(name) { option ->
    when (plan.status) {
        "Active" -> option(R.string.archive_plan) { onStatus("Archived") }
        "Archived" -> option(R.string.activate_plan) { onStatus("Active") }
    }
    option(R.string.delete_plan, onDelete)
}

@Composable
private fun Facts(page: PlanPage) {
    val plan = page.plan
    Column(Modifier.padding(bottom = 12.dp), verticalArrangement = Arrangement.spacedBy(4.dp)) {
        MutedText(
            listOfNotNull(
                planStatus(plan.status),
                planDates(plan.startDate, plan.endDate, plan.durationDays),
                if (plan.people > 1) pluralStringResource(R.plurals.for_people, plan.people, plan.people) else null,
                if (page.isFromCoach) fromCoach(plan.authoredByName) else null,
                stringResource(R.string.household).takeIf { plan.householdId != null },
                stringResource(R.string.drafted_by_assistant).takeIf { plan.generatedFrom != null },
            ).joinToString(" · "),
        )
        plan.description?.takeIf { it.isNotBlank() }?.let { Text(it) }
        if (page.canAnswer) Text(stringResource(R.string.plan_draft_lead))
    }
}

@Composable
private fun PlanMoney(plan: MealPlan) {
    val budget = plan.budget
    val week = plan.weeklyCost
    if (budget == null && week == null) {
        if (plan.entryCount > 0) MutedText(stringResource(R.string.no_prices_yet))
        return
    }
    Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
        if (budget != null) {
            PlanBudgetBar(budget, plan.currency)
        } else if (week != null) {
            Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(12.dp)) {
                if (plan.weeklyCostIsProjected && plan.totalCost != null) {
                    MoneyFact(R.string.whole_plan, plan.totalCost, plan.currency, Modifier.weight(1f))
                    MoneyFact(R.string.cost_a_week_projected, week, plan.currency, Modifier.weight(1f))
                } else {
                    MoneyFact(R.string.cost_a_week, week, plan.currency, Modifier.weight(1f))
                }
                plan.totalCostToBuy?.takeIf { it != plan.totalCost }?.let {
                    MoneyFact(R.string.in_whole_packs, it, plan.currency, Modifier.weight(1f))
                }
            }
        }
        val unpriced = plan.unpricedItems.size
        val notes = listOfNotNull(
            plan.costConfidence?.let { confidenceName(it) },
            if (unpriced > 0) pluralStringResource(R.plurals.without_price, unpriced, unpriced) else null,
        )
        if (notes.isNotEmpty()) MutedText(notes.joinToString(" · "))
    }
}

@Composable
private fun PlanBudgetBar(budget: PlanBudget, prices: String) {
    val amount = money(budget.amount, budget.currency)
    BudgetBar(
        budget.spent?.let { stringResource(R.string.cost_of_budget, money(it, budget.currency), amount) }
            ?: stringResource(R.string.budget_of, amount),
        budget.left,
        budget.share,
        budget.over,
        budget.currency,
        note = if (budget.otherCurrency) stringResource(R.string.prices_in, prices) else null,
    )
    if (budget.spent == null && !budget.otherCurrency) MutedText(stringResource(R.string.no_prices_yet))
}

@Composable
private fun dayTitle(day: PlanDay, today: LocalDate, parts: String): String = when (val date = day.date?.let(LocalDate::parse)) {
    null -> stringResource(R.string.day_number, day.dayIndex + 1)
    today -> stringResource(R.string.today)
    else -> dateText(date, parts)
}

private fun LazyListScope.day(
    plan: MealPlan,
    day: PlanDay,
    today: LocalDate,
    logging: Logging,
    onLog: ((PlanEntry) -> Unit)?,
    actions: PlanActions,
) {
    item("day") { DayTotals(plan, day, dayTitle(day, today, "EEEdMMM")) }
    val slots = day.slots.filter { it.entries.isNotEmpty() }.inOrder()
    if (slots.isEmpty()) item("day-empty") { MutedText(stringResource(R.string.nothing_planned), Modifier.padding(vertical = 8.dp)) }
    slots.forEach { slot ->
        item("slot-${day.dayIndex}-${slot.slot}") { SlotHeader(slot) }
        items(slot.entries, key = PlanEntry::id) { entry ->
            val open = when (entry.kind) {
                "Recipe" -> entry.recipeId?.let { { actions.onRecipe(it) } }
                "Food" -> entry.foodId?.let { { actions.onFood(it) } }
                else -> null
            }
            EntryRow(entry, logging.isLogged(entry), onLog?.let { { it(entry) } }, currency = plan.currency, onOpen = open)
        }
    }
    // The budget bar already says that the plan is over its budget.
    val whole = plan.violations.filter { it.dayIndex == null && !(it.rule == "budget_over" && plan.budget?.over == true) }
    val missed = whole + day.violations
    if (missed.isNotEmpty()) {
        item("missed") {
            Rule(Modifier.padding(top = 24.dp))
            SectionHeader(stringResource(R.string.not_on_target))
            missed.forEach { Text(it.message, Modifier.padding(bottom = 8.dp)) }
        }
    }
}

@Composable
private fun SlotHeader(slot: PlanSlot) {
    Rule(Modifier.padding(top = 12.dp))
    SectionHeader(mealName(slot.slot)) {
        slot.totals?.let {
            Text(stringResource(R.string.kcal, figure(Math.round(it.calories))), style = MaterialTheme.typography.labelLarge)
        }
    }
}

@Composable
private fun DayTotals(plan: MealPlan, day: PlanDay, title: String) {
    val targets: PlanTargets = plan.effectiveTargets
    val totals = day.totals
    val calories = targets.calories.value
    val ledger = MaterialTheme.ledger
    Column(Modifier.padding(bottom = 8.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
        SectionHeader(title) {
            Text(stringResource(R.string.kcal, figure(Math.round(totals.calories))), style = MaterialTheme.typography.labelLarge)
            if (calories != null) MutedText(stringResource(R.string.kcal_of_target, figure(Math.round(calories))))
        }
        if (calories != null) Bar(totals.calories, calories, ledger.teal)
        Row(horizontalArrangement = Arrangement.spacedBy(16.dp)) {
            Macro(stringResource(R.string.protein), totals.proteinGrams, targets.protein.value, ledger.teal, Modifier.weight(1f))
            Macro(stringResource(R.string.carbs), totals.carbsGrams, targets.maxCarbs.value, ledger.carbs, Modifier.weight(1f))
            Macro(stringResource(R.string.fat), totals.fatGrams, targets.fat.value, ledger.fat, Modifier.weight(1f))
        }
        if (targets.goalMissing) MutedText(stringResource(R.string.plan_goal_missing))
        day.cost?.let { cost ->
            val amount = money(cost, plan.currency)
            // Without an answer to "over budget?" the two are not in one currency.
            val budget = plan.rules.dailyBudget?.takeIf { day.overBudget != null }
            MutedText(
                if (budget != null) {
                    stringResource(R.string.cost_of_budget, amount, money(budget, plan.currency))
                } else {
                    stringResource(R.string.cost_in, amount)
                },
            )
        }
    }
}

private fun LazyListScope.cooking(sessions: List<PrepSession>) {
    item("cooking") {
        Rule(Modifier.padding(top = 24.dp))
        SectionHeader(stringResource(R.string.cooking_sessions))
    }
    items(sessions, key = { "cooking-${it.id}" }) { session ->
        HairRule()
        Column(Modifier.padding(vertical = 8.dp)) {
            Text(session.title, style = MaterialTheme.typography.labelLarge)
            MutedText(
                session.date?.let { dateText(LocalDate.parse(it), "EEEdMMM") } ?: stringResource(R.string.day_number, session.dayIndex + 1),
            )
            session.notes?.takeIf { it.isNotBlank() }?.let { Text(it) }
        }
    }
}
