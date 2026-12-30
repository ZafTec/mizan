package com.zaftech.mizan.ui.chat

import androidx.compose.foundation.Image
import androidx.compose.foundation.border
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.ColumnScope
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.aspectRatio
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.width
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.produceState
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.ImageBitmap
import androidx.compose.ui.res.pluralStringResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.api.ChatCard
import com.zaftech.mizan.api.CostCard
import com.zaftech.mizan.api.DayPlanCard
import com.zaftech.mizan.api.PlanCost
import com.zaftech.mizan.api.PlanEntry
import com.zaftech.mizan.api.PlanPreviewCard
import com.zaftech.mizan.api.PlanViolation
import com.zaftech.mizan.api.ShoppingListCard
import com.zaftech.mizan.api.WeekReportCard
import com.zaftech.mizan.ui.HairRule
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.dateText
import com.zaftech.mizan.ui.figure
import com.zaftech.mizan.ui.mealName
import com.zaftech.mizan.ui.measured
import com.zaftech.mizan.ui.money
import java.io.IOException
import java.time.LocalDate

/** What the assistant looked up or made, with Mizan's own numbers. */
@Composable
fun CardView(card: ChatCard, load: suspend (Picture) -> ImageBitmap) {
    when (card) {
        is PlanPreviewCard -> Frame(stringResource(R.string.plan)) { PlanPreview(card) }
        is DayPlanCard -> Frame(card.planName ?: stringResource(R.string.meal_plan)) { DayPlan(card) }
        is CostCard -> Frame(stringResource(R.string.cost_in, card.cost.regionCode)) { Cost(card.cost) }
        is ShoppingListCard -> Frame(stringResource(R.string.shopping_list)) {
            val toCheck = card.needsReviewCount.takeIf { it > 0 }?.let { stringResource(R.string.to_check, it) }
            Text(listOfNotNull(pluralStringResource(R.plurals.items, card.itemCount, card.itemCount), toCheck).joinToString(" · "))
        }
        is WeekReportCard -> Frame(stringResource(R.string.your_week)) {
            val range = "${dateText(LocalDate.parse(card.start), "dMMM")} – ${dateText(LocalDate.parse(card.end), "dMMM")}"
            LoadedPicture(
                Picture.Week(card.end),
                stringResource(R.string.week_picture, range),
                stringResource(R.string.week_picture_failed),
                load,
                Modifier.fillMaxWidth().aspectRatio(WEEK_SHAPE),
            )
        }
    }
}

@Composable
private fun Frame(caption: String, content: @Composable ColumnScope.() -> Unit) {
    Column(
        Modifier.fillMaxWidth().border(1.dp, MaterialTheme.colorScheme.outlineVariant, MaterialTheme.shapes.small).padding(12.dp),
        verticalArrangement = Arrangement.spacedBy(4.dp),
    ) {
        MutedText(caption)
        content()
    }
}

@Composable
private fun PlanPreview(plan: PlanPreviewCard) {
    Text(plan.name ?: stringResource(R.string.meal_plan), style = MaterialTheme.typography.labelLarge)
    val status = when (plan.status) {
        "Draft" -> stringResource(R.string.plan_draft)
        "Active" -> stringResource(R.string.plan_active)
        "Archived" -> stringResource(R.string.plan_archived)
        else -> plan.status
    }
    val days = pluralStringResource(R.plurals.days, plan.durationDays, plan.durationDays)
    val facts = listOfNotNull(
        status,
        plan.startDate?.let { stringResource(R.string.plan_from, dateText(LocalDate.parse(it), "dMMM"), days) } ?: days,
        pluralStringResource(R.plurals.entries, plan.entryCount, plan.entryCount),
        plan.unresolvedCount.takeIf { it > 0 }?.let { stringResource(R.string.to_review, it) },
    )
    Text(facts.joinToString(" · "), style = MaterialTheme.typography.bodyMedium)
    if (plan.weeklyCost != null && plan.currency != null) {
        val cost = money(plan.weeklyCost, plan.currency)
        Fact(
            weekLabel(plan.weeklyCostIsProjected),
            plan.budgetCeiling?.let { stringResource(R.string.cost_of_budget, cost, money(it, plan.currency)) } ?: cost,
        )
    }
    Violations(plan.violations)
}

@Composable
private fun DayPlan(card: DayPlanCard) {
    val day = card.day
    Fact(
        day.date?.let { dateText(LocalDate.parse(it), "EEEd") } ?: stringResource(R.string.day_number, day.dayIndex + 1),
        stringResource(R.string.kcal, figure(Math.round(day.totals.calories))),
    )
    val slots = day.slots.sortedBy { SLOTS.indexOf(it.slot.uppercase()).let { at -> if (at < 0) SLOTS.size else at } }
    if (slots.all { it.entries.isEmpty() }) MutedText(stringResource(R.string.nothing_planned))
    slots.forEach { slot ->
        slot.entries.forEach { entry ->
            HairRule()
            Row(Modifier.padding(vertical = 4.dp), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                MutedText(mealName(slot.slot), Modifier.width(72.dp))
                Column(Modifier.weight(1f)) {
                    Text(entryName(entry), style = MaterialTheme.typography.bodyMedium)
                    entry.notes?.takeIf { it.isNotBlank() }?.let { MutedText(it) }
                }
                entryAmount(entry)?.let { MutedText(it) }
            }
        }
    }
    Violations(day.violations)
}

@Composable
private fun entryName(entry: PlanEntry): String = when (entry.kind) {
    "Recipe" -> entry.recipeTitle ?: stringResource(R.string.recipe)
    "Food" -> entry.foodName ?: stringResource(R.string.food)
    else -> entry.text.orEmpty()
}

@Composable
private fun entryAmount(entry: PlanEntry): String? = when (entry.kind) {
    "Recipe" -> entry.servings?.let { stringResource(if (it == 1.0) R.string.one_serving else R.string.n_servings, measured(it)) }
    "Food" -> entry.grams?.let { stringResource(R.string.grams, figure(Math.round(it))) }
    else -> null
}

@Composable
private fun Cost(cost: PlanCost) {
    if (cost.pricedItems == 0) {
        MutedText(stringResource(R.string.no_prices_yet))
    } else {
        val week = money(cost.weeklyTotal, cost.currency)
        Fact(
            weekLabel(cost.weeklyCostIsProjected),
            cost.weeklyBudget?.let { stringResource(R.string.cost_of_budget, week, money(it, cost.currency)) } ?: week,
        )
        Fact(stringResource(R.string.whole_plan), money(cost.total, cost.currency))
        cost.totalToBuy?.takeIf { it != cost.total }?.let {
            Fact(stringResource(R.string.in_whole_packs), money(it, cost.currency))
        }
        val all = pluralStringResource(R.plurals.items, cost.totalItems, cost.totalItems)
        Fact(stringResource(R.string.priced), stringResource(R.string.priced_of, cost.pricedItems, all))
    }
    cost.items.forEach { item ->
        HairRule()
        Row(Modifier.padding(vertical = 4.dp), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            Column(Modifier.weight(1f)) {
                Text(item.name, style = MaterialTheme.typography.bodyMedium)
                val detail = listOfNotNull(
                    item.grams?.let { stringResource(R.string.grams, figure(Math.round(it))) },
                    item.reason.takeIf { item.cost == null },
                )
                if (detail.isNotEmpty()) MutedText(detail.joinToString(" · "))
            }
            if (item.cost == null) {
                MutedText(stringResource(R.string.not_priced))
            } else {
                Text(money(item.cost, cost.currency), style = MaterialTheme.typography.bodyMedium)
            }
        }
    }
}

@Composable
private fun weekLabel(projected: Boolean) = stringResource(if (projected) R.string.cost_a_week_projected else R.string.cost_a_week)

@Composable
private fun Fact(name: String, value: String) {
    Row(horizontalArrangement = Arrangement.spacedBy(12.dp)) {
        MutedText(name, Modifier.weight(1f))
        Text(value, Modifier.weight(1f, fill = false), style = MaterialTheme.typography.labelLarge)
    }
}

@Composable
private fun Violations(violations: List<PlanViolation>) = violations.forEach {
    Text(it.message, color = MaterialTheme.colorScheme.error, style = MaterialTheme.typography.bodyMedium)
}

/** The place of a picture, which [failed] fills when it cannot be loaded. */
@Composable
fun LoadedPicture(
    picture: Picture,
    description: String,
    failed: String,
    load: suspend (Picture) -> ImageBitmap,
    modifier: Modifier = Modifier,
) {
    val loaded by produceState<Result<ImageBitmap>?>(null, picture) {
        value = try {
            Result.success(load(picture))
        } catch (e: IOException) {
            Result.failure(e)
        }
    }
    val image = loaded?.getOrNull()
    when {
        image != null -> Image(image, description, modifier)
        loaded != null -> MutedText(failed)
        else -> MutedText(stringResource(R.string.loading), modifier.semantics { contentDescription = description })
    }
}

private val SLOTS = listOf("BREAKFAST", "LUNCH", "DINNER", "SNACK")
private const val WEEK_SHAPE = 1080f / 1200f
