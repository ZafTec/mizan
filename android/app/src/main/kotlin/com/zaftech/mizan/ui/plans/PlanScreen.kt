package com.zaftech.mizan.ui.plans

import androidx.annotation.StringRes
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
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.pluralStringResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.semantics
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
import com.zaftech.mizan.ui.IconAction
import com.zaftech.mizan.ui.Loaded
import com.zaftech.mizan.ui.LoadedPage
import com.zaftech.mizan.ui.Macro
import com.zaftech.mizan.ui.MoneyFact
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.Options
import com.zaftech.mizan.ui.PrimaryButton
import com.zaftech.mizan.ui.QuietButton
import com.zaftech.mizan.ui.RemoveDialog
import com.zaftech.mizan.ui.Rule
import com.zaftech.mizan.ui.SecondaryButton
import com.zaftech.mizan.ui.SectionHeader
import com.zaftech.mizan.ui.atEdge
import com.zaftech.mizan.ui.atStart
import com.zaftech.mizan.ui.dateText
import com.zaftech.mizan.ui.figure
import com.zaftech.mizan.ui.foods.confidenceName
import com.zaftech.mizan.ui.mealName
import com.zaftech.mizan.ui.money
import com.zaftech.mizan.ui.notices.CookingSession
import com.zaftech.mizan.ui.shopping.NameDialog
import com.zaftech.mizan.ui.theme.ledger
import java.time.LocalDate

class PlanActions(
    val onBack: () -> Unit,
    val onRecipe: (String) -> Unit,
    val onFood: (String) -> Unit,
    val onList: (String) -> Unit,
    val onChange: (MealPlan) -> Unit,
    val onEntry: (MealPlan, EntryForm) -> Unit,
    val onSession: (MealPlan, SessionForm) -> Unit,
    val onRemind: (CookingSession) -> Unit,
)

/** What the page asks about before it does it. */
private sealed interface Asking {
    data object Delete : Asking
    data object Template : Asking
    data class Entry(val id: String, val name: String) : Asking
    data class Session(val id: String, val name: String) : Asking
}

@Composable
fun PlanScreen(
    state: Loaded<PlanPage>,
    logging: Logging,
    model: PlanViewModel,
    actions: PlanActions,
    /** The date it opens at, when that is not today. */
    opensAt: String? = null,
) {
    var picked by rememberSaveable { mutableStateOf<Int?>(null) }
    var asking by remember { mutableStateOf<Asking?>(null) }
    val today = LocalDate.now()
    val name = state.value?.plan?.let { it.name ?: stringResource(R.string.meal_plan) }.orEmpty()
    LoadedPage(
        name,
        state,
        actions.onBack,
        model::refresh,
        bottom = state.value?.takeUnless { it.isForClient }?.let { page -> { Answers(page, name, enabled = !state.loading, model, actions.onList) } },
        trailing = { page -> if (page.plan.canEdit) PlanOptions(page, name, model::setStatus, actions.onChange) { asking = it } },
        notice = state.value?.template?.let { stringResource(R.string.template_saved, it) },
    ) { page ->
        val plan = page.plan
        val day = plan.days.find { it.dayIndex == picked }
            ?: plan.days.find { it.date == opensAt }
            ?: plan.days.find { it.date == today.toString() }
            ?: plan.days.firstOrNull()
        item("facts") { Facts(page) }
        item("money") { PlanMoney(plan) }
        if (plan.canEdit) swaps(page, enabled = !state.loading, model)
        if (day != null) {
            item("days") {
                Rule(Modifier.padding(top = 12.dp))
                Choices(plan.days, day, { dayTitle(it, today, "EEEd") }, { picked = it.dayIndex }, Modifier.padding(vertical = 8.dp))
            }
            logging.error?.let { error -> item("logging") { ErrorNote(error) } }
            // A draft is followed once it is accepted.
            val onLog: ((PlanEntry) -> Unit)? = if (page.canAnswer || page.isForClient) null else { entry -> model.log(day, entry) }
            day(plan, day, today, logging, onLog, actions) { asking = it }
        }
        if (plan.prepSessions.isNotEmpty() || plan.canEdit) cooking(plan, day?.dayIndex ?: 0, actions) { asking = it }
        if (plan.unpricedItems.isNotEmpty()) {
            item("unpriced") {
                Rule(Modifier.padding(top = 24.dp))
                SectionHeader(stringResource(R.string.plan_unpriced))
                MutedText(plan.unpricedItems.joinToString { it.name }, Modifier.padding(bottom = 8.dp))
            }
        }
    }
    Ask(asking, state.value?.plan, name, model) { asking = null }
}

@Composable
private fun Ask(asking: Asking?, plan: MealPlan?, name: String, model: PlanViewModel, onDone: () -> Unit) {
    when (asking) {
        null -> Unit
        Asking.Template -> NameDialog(name, stringResource(R.string.save_as_template), stringResource(R.string.save_template), onDone) {
            onDone()
            if (plan != null) model.saveAsTemplate(plan, it)
        }
        Asking.Delete -> Remove(R.string.delete_list_title, name, R.string.delete_plan_body, R.string.delete, onDone, model::delete)
        is Asking.Entry -> Remove(R.string.remove_entry_title, asking.name, R.string.remove_planned_body, R.string.remove, onDone) {
            model.removeEntry(asking.id)
        }
        is Asking.Session -> Remove(R.string.remove_entry_title, asking.name, R.string.remove_session_body, R.string.remove, onDone) {
            model.removeSession(asking.id)
        }
    }
}

@Composable
private fun Remove(
    @StringRes title: Int,
    name: String,
    @StringRes body: Int,
    @StringRes confirm: Int,
    onDone: () -> Unit,
    onConfirm: () -> Unit,
) = RemoveDialog(
    stringResource(title, name),
    stringResource(body),
    onConfirm = {
        onDone()
        onConfirm()
    },
    onDismiss = onDone,
    confirm = stringResource(confirm),
)

/** What would cost less, and a way back from the last swap. */
private fun LazyListScope.swaps(page: PlanPage, enabled: Boolean, model: PlanViewModel) {
    val plan = page.plan
    page.swapped?.let { swapped ->
        item("swapped") {
            Row(verticalAlignment = Alignment.CenterVertically) {
                Text(stringResource(R.string.swapped, swapped.from, swapped.to), Modifier.weight(1f).semantics { liveRegion = LiveRegionMode.Polite })
                QuietButton(stringResource(R.string.undo), model::undoSwap)
            }
        }
    }
    val swaps = page.swaps
    if (swaps == null) {
        if (plan.totalCost != null && plan.entryCount > 0) {
            item("find-swaps") { QuietButton(stringResource(R.string.find_swaps), model::findSwaps, Modifier.atStart()) }
        }
        return
    }
    item("swaps") {
        Rule(Modifier.padding(top = 12.dp))
        SectionHeader(stringResource(R.string.cheaper_swaps))
        if (swaps.swaps.isEmpty()) MutedText(stringResource(R.string.no_swaps), Modifier.padding(bottom = 8.dp))
    }
    items(swaps.swaps, key = { "swap-${it.entryId}" }) { swap ->
        HairRule()
        Row(Modifier.padding(vertical = 4.dp), verticalAlignment = Alignment.CenterVertically) {
            Column(Modifier.weight(1f)) {
                Text(stringResource(R.string.swap_for, swap.toName, swap.fromName), style = MaterialTheme.typography.labelLarge)
                val day = plan.days.find { it.dayIndex == swap.dayIndex }
                MutedText(
                    listOfNotNull(
                        day?.let { dayTitle(it, LocalDate.now(), "EEEd") },
                        mealName(swap.slot),
                        stringResource(R.string.swap_saves, money(swap.saving, swaps.currency)),
                    ).joinToString(" · "),
                )
            }
            SecondaryButton(stringResource(R.string.swap), { model.swap(plan, swap) }, enabled = enabled)
        }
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
private fun PlanOptions(
    page: PlanPage,
    name: String,
    onStatus: (String) -> Unit,
    onChange: (MealPlan) -> Unit,
    onAsk: (Asking) -> Unit,
) = Options(name) { option ->
    val plan = page.plan
    option(R.string.change_plan) { onChange(plan) }
    if (page.keepsTemplates) option(R.string.save_as_template) { onAsk(Asking.Template) }
    when (plan.status) {
        "Active" -> option(R.string.archive_plan) { onStatus("Archived") }
        "Archived" -> option(R.string.activate_plan) { onStatus("Active") }
    }
    option(R.string.delete_plan) { onAsk(Asking.Delete) }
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
                stringResource(R.string.plan_for_client).takeIf { page.isForClient },
                stringResource(R.string.household).takeIf { plan.householdId != null },
                stringResource(R.string.drafted_by_assistant).takeIf { plan.generatedFrom != null },
            ).joinToString(" · "),
        )
        plan.description?.takeIf { it.isNotBlank() }?.let { Text(it) }
        if (page.canAnswer) Text(stringResource(R.string.plan_draft_lead))
        if (page.isForClient && plan.canEdit) Text(stringResource(R.string.client_draft_lead))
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
    onAsk: (Asking) -> Unit,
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
            EntryRow(entry, logging.isLogged(entry), onLog?.let { { it(entry) } }, currency = plan.currency, onOpen = open) { name ->
                if (plan.canEdit) {
                    Options(name, Modifier.atEdge()) { option ->
                        option(R.string.edit) { actions.onEntry(plan, EntryForm.of(entry, day.dayIndex, slot.slot)) }
                        option(R.string.remove) { onAsk(Asking.Entry(entry.id, name)) }
                    }
                }
            }
        }
    }
    if (plan.canEdit) {
        item("add-entry") {
            // The first meal of the day that has nothing yet.
            val free = SLOTS.firstOrNull { slot -> slots.none { it.slot.uppercase() == slot } } ?: SLOTS.last()
            SecondaryButton(
                stringResource(R.string.add_to_day),
                { actions.onEntry(plan, EntryForm(null, day.dayIndex, free)) },
                Modifier.fillMaxWidth().padding(top = 12.dp),
            )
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

/** [day] is where a new session goes unless the person says otherwise. */
private fun LazyListScope.cooking(plan: MealPlan, day: Int, actions: PlanActions, onAsk: (Asking) -> Unit) {
    item("cooking") {
        Rule(Modifier.padding(top = 24.dp))
        SectionHeader(stringResource(R.string.cooking_sessions)) {
            if (plan.canEdit) {
                IconAction(R.drawable.ic_plus, stringResource(R.string.add_session), { actions.onSession(plan, SessionForm(null, day)) }, Modifier.atEdge())
            }
        }
    }
    items(plan.prepSessions, key = { "cooking-${it.id}" }) { session ->
        HairRule()
        Row(verticalAlignment = Alignment.CenterVertically) {
            Column(Modifier.weight(1f).padding(vertical = 8.dp)) {
                Text(session.title, style = MaterialTheme.typography.labelLarge)
                MutedText(
                    session.date?.let { dateText(LocalDate.parse(it), "EEEdMMM") } ?: stringResource(R.string.day_number, session.dayIndex + 1),
                )
                session.notes?.takeIf { it.isNotBlank() }?.let { Text(it) }
            }
            Options(session.title, Modifier.atEdge()) { option ->
                option(R.string.remind_me) { actions.onRemind(CookingSession(plan.id, session.id, session.title)) }
                if (plan.canEdit) {
                    option(R.string.edit) { actions.onSession(plan, SessionForm.of(session)) }
                    option(R.string.remove) { onAsk(Asking.Session(session.id, session.title)) }
                }
            }
        }
    }
}
