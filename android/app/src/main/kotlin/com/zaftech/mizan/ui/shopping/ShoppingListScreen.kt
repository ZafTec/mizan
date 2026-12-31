package com.zaftech.mizan.ui.shopping

import androidx.annotation.StringRes
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.offset
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyListScope
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.selection.toggleable
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.Checkbox
import androidx.compose.material3.CheckboxDefaults
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.DropdownMenuItem
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.hapticfeedback.HapticFeedbackType
import androidx.compose.ui.platform.LocalHapticFeedback
import androidx.compose.ui.res.pluralStringResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.text.style.TextDecoration
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.Ticks
import com.zaftech.mizan.api.ShoppingBudget
import com.zaftech.mizan.api.ShoppingItem
import com.zaftech.mizan.api.ShoppingList
import com.zaftech.mizan.ui.Bar
import com.zaftech.mizan.ui.ErrorNote
import com.zaftech.mizan.ui.HairRule
import com.zaftech.mizan.ui.IconAction
import com.zaftech.mizan.ui.Loaded
import com.zaftech.mizan.ui.LoadedPage
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.NumberField
import com.zaftech.mizan.ui.PrimaryButton
import com.zaftech.mizan.ui.QuietButton
import com.zaftech.mizan.ui.RemoveDialog
import com.zaftech.mizan.ui.SecondaryButton
import com.zaftech.mizan.ui.SectionHeader
import com.zaftech.mizan.ui.atEdge
import com.zaftech.mizan.ui.foods.confidenceName
import com.zaftech.mizan.ui.money
import com.zaftech.mizan.ui.theme.ledger
import com.zaftech.mizan.ui.typed
import com.zaftech.mizan.ui.typedAmount

class ShoppingActions(
    val onBack: () -> Unit,
    val onAdd: () -> Unit,
    val onEdit: (ShoppingItem) -> Unit,
    val onPaid: (ShoppingItem, String) -> Unit,
)

private enum class Asking { Name, Budget, Clear, Delete }

@Composable
fun ShoppingListScreen(state: Loaded<ShoppingList>, ticks: Ticks, model: ShoppingListViewModel, actions: ShoppingActions) {
    var asking by rememberSaveable { mutableStateOf<Asking?>(null) }
    var atHomeMode by rememberSaveable { mutableStateOf(false) }
    val shown = remember(state.value, ticks) { state.value?.let { list -> list.copy(items = list.items.map(ticks::on)) } }
    LoadedPage(
        shown?.let { it.name ?: stringResource(R.string.shopping_list) }.orEmpty(),
        state.copy(value = shown),
        actions.onBack,
        model::refresh,
        bottom = if (shown?.canEdit != true) null else ({
            TickNotes(ticks)
            if (atHomeMode) {
                PrimaryButton(stringResource(R.string.done), { atHomeMode = false }, Modifier.fillMaxWidth())
            } else {
                PrimaryButton(stringResource(R.string.add_item), actions.onAdd, Modifier.fillMaxWidth())
            }
        }),
        trailing = { list -> if (list.canEdit && !atHomeMode) ListOptions(list, { asking = it }, { atHomeMode = true }) },
    ) { list ->
        if (atHomeMode) {
            item("home-mode") { MutedText(stringResource(R.string.at_home_lead), Modifier.padding(bottom = 8.dp)) }
        } else {
            item("money") { Money(list) }
            list.mealPlanId?.takeIf { list.planChangedSince && list.canEdit }?.let { plan ->
                item("plan-changed") {
                    Column(Modifier.padding(vertical = 8.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
                        Text(stringResource(R.string.plan_changed))
                        SecondaryButton(stringResource(R.string.update_from_plan), { model.updateFromPlan(plan) }, enabled = !state.loading)
                    }
                }
            }
        }
        lines(list, atHomeMode, if (atHomeMode) model::toggleAtHome else model::tick, model, actions)
    }
    if (shown != null) Dialogs(shown, asking, model) { asking = null }
}

/** Below the list, so that it shows wherever the person scrolled to. */
@Composable
private fun TickNotes(ticks: Ticks) {
    ticks.refused?.let { ErrorNote(it) }
    if (ticks.offline) {
        MutedText(stringResource(R.string.ticks_waiting), Modifier.padding(bottom = 8.dp).semantics { liveRegion = LiveRegionMode.Polite })
    }
}

/** What is left to buy comes first, then what needs no buying. */
private fun LazyListScope.lines(
    list: ShoppingList,
    atHomeMode: Boolean,
    onTick: (ShoppingItem) -> Unit,
    model: ShoppingListViewModel,
    actions: ShoppingActions,
) {
    val basket = list.items.filter { it.isChecked }
    val home = list.items.filter { it.haveAtHome && !it.isChecked }
    val toBuy = list.items.filter { !it.isChecked && (atHomeMode || !it.haveAtHome) }
    val row: @Composable (Modifier, ShoppingItem) -> Unit = { modifier, item ->
        ItemRow(item, list, atHomeMode, { onTick(item) }, modifier) { ItemOptions(item, list, model, actions) }
    }
    fun rows(items: List<ShoppingItem>) = items(items, key = ShoppingItem::id) { row(Modifier.animateItem(), it) }

    if (list.items.isEmpty()) {
        item("empty") { MutedText(stringResource(R.string.empty_list), Modifier.padding(vertical = 12.dp)) }
        return
    }
    if (toBuy.isEmpty()) {
        item("all") {
            Text(
                stringResource(if (basket.isEmpty()) R.string.all_at_home else R.string.all_in_basket),
                Modifier.padding(vertical = 16.dp).semantics { liveRegion = LiveRegionMode.Polite },
                style = MaterialTheme.typography.titleMedium,
            )
        }
    }
    val groups = groupsOf(toBuy, bySession = list.items.any { it.prepSessionId != null })
    groups.forEach { group ->
        // One group without a name needs no heading.
        if (groups.size > 1 || group.key.isNotEmpty()) {
            item("group-" + group.key) {
                val other = stringResource(if (group.bySession) R.string.any_time else R.string.other_items)
                GroupHeader(group.title ?: other, group.items.size)
            }
        }
        rows(group.items)
    }
    if (atHomeMode) return
    if (home.isNotEmpty()) {
        item("home") { GroupHeader(stringResource(R.string.at_home), home.size) }
        rows(home)
    }
    if (basket.isNotEmpty()) {
        item("basket") { GroupHeader(stringResource(R.string.in_the_basket), basket.size) }
        rows(basket)
    }
}

internal class ItemGroup(val key: String, val title: String?, val bySession: Boolean, val items: List<ShoppingItem>)

/** By the cooking session that needs the item when the list has any, else by the part of the shop. */
internal fun groupsOf(items: List<ShoppingItem>, bySession: Boolean): List<ItemGroup> =
    items.sortedBy { it.sortOrder }
        .groupBy { (if (bySession) it.prepSessionId else it.category).orEmpty() }
        .map { (key, group) -> ItemGroup(key, group.first().run { if (bySession) prepSessionTitle else category }, bySession, group) }

@Composable
private fun GroupHeader(title: String, count: Int) = SectionHeader(title, Modifier.padding(top = 12.dp)) { MutedText("$count") }

/** The whole row is the tick, because the other hand holds the basket. */
@Composable
private fun ItemRow(
    item: ShoppingItem,
    list: ShoppingList,
    atHomeMode: Boolean,
    onTick: () -> Unit,
    modifier: Modifier = Modifier,
    options: @Composable () -> Unit,
) {
    val haptics = LocalHapticFeedback.current
    val ticked = if (atHomeMode) item.haveAtHome else item.isChecked
    val quiet = item.isChecked || (item.haveAtHome && !atHomeMode)
    val color = if (quiet) MaterialTheme.colorScheme.onSurfaceVariant else MaterialTheme.colorScheme.onBackground
    Column(modifier.fillMaxWidth()) {
        HairRule()
        Row(verticalAlignment = Alignment.CenterVertically) {
            Row(
                Modifier.weight(1f).heightIn(min = 56.dp)
                    .toggleable(ticked, enabled = list.canEdit, role = Role.Checkbox) {
                        haptics.performHapticFeedback(HapticFeedbackType.Confirm)
                        onTick()
                    }
                    .padding(vertical = 8.dp),
                horizontalArrangement = Arrangement.spacedBy(12.dp),
                verticalAlignment = Alignment.CenterVertically,
            ) {
                Checkbox(ticked, null, enabled = list.canEdit, colors = CheckboxDefaults.colors(checkedColor = MaterialTheme.ledger.teal))
                Column(Modifier.weight(1f)) {
                    Text(
                        item.itemName,
                        color = color,
                        style = MaterialTheme.typography.bodyLarge,
                        textDecoration = if (item.isChecked) TextDecoration.LineThrough else null,
                    )
                    if (!item.isChecked) item.reviewReason?.let { MutedText(it) }
                }
                Column(horizontalAlignment = Alignment.End) {
                    item.amountText?.let { Text(it, color = color, style = MaterialTheme.typography.labelLarge) }
                    costText(item, list)?.let { MutedText(it) }
                }
            }
            if (list.canEdit && !atHomeMode) options()
        }
    }
}

@Composable
private fun costText(item: ShoppingItem, list: ShoppingList): String? = when {
    item.paidPrice != null -> stringResource(R.string.paid_amount, money(item.paidPrice, item.paidCurrency ?: list.currency))
    item.haveAtHome -> stringResource(R.string.at_home)
    item.costBasis == "pack" && item.packs != null && item.costToBuy != null ->
        pluralStringResource(R.plurals.packs_for, item.packs, item.packs, money(item.costToBuy, list.currency))
    item.cost != null -> money(item.cost, list.currency)
    list.totalCost != null && item.unpricedReason != null -> stringResource(R.string.not_priced)
    else -> null
}

@Composable
private fun ItemOptions(item: ShoppingItem, list: ShoppingList, model: ShoppingListViewModel, actions: ShoppingActions) =
    Options(item.itemName, Modifier.atEdge()) { Option ->
        Option(R.string.edit) { actions.onEdit(item) }
        Option(if (item.paidPrice == null) R.string.enter_paid else R.string.change_paid) { actions.onPaid(item, list.currency) }
        if (!item.isChecked) Option(if (item.haveAtHome) R.string.buy_after_all else R.string.have_at_home) { model.toggleAtHome(item) }
        Option(R.string.remove) { model.remove(item) }
    }

@Composable
private fun ListOptions(list: ShoppingList, onAsk: (Asking) -> Unit, onAtHome: () -> Unit) =
    Options(list.name ?: stringResource(R.string.shopping_list)) { Option ->
        if (list.items.any { !it.isChecked }) Option(R.string.tick_at_home, onAtHome)
        Option(if (list.budget == null) R.string.set_budget else R.string.change_budget) { onAsk(Asking.Budget) }
        if (list.items.any(::canClear)) Option(R.string.clear_basket) { onAsk(Asking.Clear) }
        Option(R.string.rename) { onAsk(Asking.Name) }
        Option(R.string.delete_list) { onAsk(Asking.Delete) }
    }

/** A paid item stays when the basket is cleared, because the budget counts it. */
private fun canClear(item: ShoppingItem) = item.isChecked && item.paidPrice == null

@Composable
private fun Options(
    name: String,
    modifier: Modifier = Modifier,
    content: @Composable (option: @Composable (Int, () -> Unit) -> Unit) -> Unit,
) {
    var open by remember { mutableStateOf(false) }
    Box(modifier) {
        IconAction(R.drawable.ic_ellipsis_vertical, stringResource(R.string.options_for, name), { open = true })
        DropdownMenu(open, { open = false }) {
            content { text, onClick ->
                DropdownMenuItem({ Text(stringResource(text)) }, {
                    open = false
                    onClick()
                })
            }
        }
    }
}

@Composable
private fun Money(list: ShoppingList) {
    val priced = list.totalCost != null || list.paidTotal > 0
    if (!priced && list.budget == null) return
    Column(Modifier.padding(bottom = 8.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
        if (priced) {
            Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(12.dp)) {
                Fact(R.string.to_buy, list.remainingCostToBuy ?: list.remainingCost, list.currency, Modifier.weight(1f))
                Fact(R.string.paid, list.paidTotal, list.currency, Modifier.weight(1f))
                Fact(R.string.in_all, list.expectedTotal, list.currency, Modifier.weight(1f))
            }
        }
        list.budget?.let { Budget(it, list) }
        val notes = listOfNotNull(
            list.costConfidence?.let { confidenceName(it) },
            if (list.unpricedCount > 0) pluralStringResource(R.plurals.without_price, list.unpricedCount, list.unpricedCount) else null,
        )
        if (notes.isNotEmpty()) MutedText(notes.joinToString(" · "))
    }
}

@Composable
private fun Fact(@StringRes name: Int, amount: Double?, currency: String, modifier: Modifier) {
    Column(modifier) {
        MutedText(stringResource(name))
        Text(amount?.let { money(it, currency) } ?: stringResource(R.string.not_priced), style = MaterialTheme.typography.titleMedium)
    }
}

@Composable
private fun Budget(budget: Double, list: ShoppingList) {
    val currency = list.budgetCurrency ?: list.currency
    val left = list.budgetLeft
    Column(verticalArrangement = Arrangement.spacedBy(6.dp)) {
        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(12.dp)) {
            MutedText(
                stringResource(if (list.budgetFromPlan) R.string.budget_from_plan else R.string.budget_of, money(budget, currency)),
                Modifier.weight(1f),
            )
            val color = if (list.overBudget) MaterialTheme.colorScheme.error else MaterialTheme.colorScheme.onBackground
            val text = when {
                left != null -> stringResource(if (list.overBudget) R.string.over_budget else R.string.budget_left, money(kotlin.math.abs(left), currency))
                currency != list.currency -> stringResource(R.string.prices_in, list.currency)
                else -> null
            }
            text?.let { Text(it, color = color, style = MaterialTheme.typography.labelLarge, textAlign = TextAlign.End) }
        }
        if (left != null) {
            Bar(list.budgetShare ?: 0.0, 1.0, if (list.overBudget) MaterialTheme.colorScheme.error else MaterialTheme.ledger.teal)
        }
    }
}

@Composable
private fun Dialogs(list: ShoppingList, asking: Asking?, model: ShoppingListViewModel, onDone: () -> Unit) {
    val name = list.name ?: stringResource(R.string.shopping_list)
    when (asking) {
        null -> Unit
        Asking.Name -> NameDialog(name, stringResource(R.string.rename_list), stringResource(R.string.rename), onDone) {
            model.rename(it)
            onDone()
        }
        Asking.Budget -> BudgetDialog(list, onDone) {
            model.setBudget(it)
            onDone()
        }
        Asking.Clear -> RemoveDialog(
            stringResource(R.string.clear_basket_title),
            stringResource(if (list.items.any { it.isChecked && !canClear(it) }) R.string.clear_basket_paid else R.string.clear_basket_body),
            {
                model.clearBasket()
                onDone()
            },
            onDone,
            confirm = stringResource(R.string.clear),
        )
        Asking.Delete -> RemoveDialog(
            stringResource(R.string.delete_list_title, name),
            stringResource(R.string.delete_list_body),
            {
                model.delete()
                onDone()
            },
            onDone,
            confirm = stringResource(R.string.delete),
        )
    }
}

@Composable
private fun BudgetDialog(list: ShoppingList, onDismiss: () -> Unit, onSave: (ShoppingBudget) -> Unit) {
    var typed by rememberSaveable { mutableStateOf(typed(list.budget)) }
    val amount = typedAmount(typed)
    val currency = list.budgetCurrency ?: list.currency
    AlertDialog(
        onDismissRequest = onDismiss,
        title = { Text(stringResource(if (list.budget == null) R.string.set_budget else R.string.change_budget), style = MaterialTheme.typography.titleLarge) },
        text = {
            Column {
                NumberField(typed, { typed = it }, stringResource(R.string.budget_in, currency), Modifier.fillMaxWidth())
                if (list.mealPlanId != null && !list.budgetFromPlan) {
                    QuietButton(stringResource(R.string.use_plan_budget), { onSave(ShoppingBudget(fromPlan = true)) }, Modifier.offset(x = (-12).dp))
                }
                if (list.budget != null) {
                    QuietButton(stringResource(R.string.no_budget), { onSave(ShoppingBudget()) }, Modifier.offset(x = (-12).dp))
                }
            }
        },
        confirmButton = {
            // Without a budget so far the API knows the currency of the person's prices.
            TextButton({ onSave(ShoppingBudget(amount, currency.takeIf { list.budget != null })) }, enabled = amount != null) {
                Text(stringResource(R.string.save_budget))
            }
        },
        dismissButton = { TextButton(onDismiss) { Text(stringResource(R.string.cancel)) } },
        shape = MaterialTheme.shapes.small,
    )
}
