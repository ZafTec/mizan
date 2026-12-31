package com.zaftech.mizan.ui.plans

import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.hapticfeedback.HapticFeedbackType
import androidx.compose.ui.platform.LocalHapticFeedback
import androidx.compose.ui.res.pluralStringResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.api.PlanEntry
import com.zaftech.mizan.api.PlanSlot
import com.zaftech.mizan.ui.HairRule
import com.zaftech.mizan.ui.IconAction
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.atEdge
import com.zaftech.mizan.ui.dateText
import com.zaftech.mizan.ui.figure
import com.zaftech.mizan.ui.measured
import com.zaftech.mizan.ui.money
import java.time.LocalDate

internal val SLOTS = listOf("BREAKFAST", "LUNCH", "DINNER", "SNACK")

/** In the order of the day; one that this app does not know comes last. */
internal fun List<PlanSlot>.inOrder(): List<PlanSlot> =
    sortedBy { SLOTS.indexOf(it.slot.uppercase()).let { at -> if (at < 0) SLOTS.size else at } }

@Composable
internal fun planStatus(status: String): String = when (status) {
    "Draft" -> stringResource(R.string.plan_draft)
    "Active" -> stringResource(R.string.plan_active)
    "Archived" -> stringResource(R.string.plan_archived)
    else -> status
}

/** "28 Dec – 3 Jan", or how long it takes for a plan without a start. */
@Composable
internal fun planDates(start: String?, end: String?, days: Int): String =
    if (start != null && end != null) {
        "${dateText(LocalDate.parse(start), "dMMM")} – ${dateText(LocalDate.parse(end), "dMMM")}"
    } else {
        pluralStringResource(R.plurals.days, days, days)
    }

@Composable
internal fun fromCoach(name: String?) = stringResource(R.string.plan_from_coach, name ?: stringResource(R.string.your_coach))

@Composable
internal fun entryName(entry: PlanEntry): String = when (entry.kind) {
    "Recipe" -> entry.recipeTitle ?: stringResource(R.string.recipe)
    "Food" -> entry.foodName ?: stringResource(R.string.food)
    else -> entry.text.orEmpty()
}

@Composable
internal fun entryAmount(entry: PlanEntry): String? = when (entry.kind) {
    "Recipe" -> entry.servings?.let { stringResource(if (it == 1.0) R.string.one_serving else R.string.n_servings, measured(it)) }
    "Food" -> entry.grams?.let { stringResource(R.string.grams, figure(Math.round(it))) }
    else -> null
}

/** One planned entry. [meal] and [currency] name what the page around it does not. Without [onLog] it is only read. */
@Composable
internal fun EntryRow(
    entry: PlanEntry,
    logged: Boolean,
    onLog: (() -> Unit)?,
    meal: String? = null,
    currency: String? = null,
    onOpen: (() -> Unit)? = null,
    options: @Composable (name: String) -> Unit = {},
) {
    val haptics = LocalHapticFeedback.current
    val name = entryName(entry)
    HairRule()
    Row(
        Modifier
            .fillMaxWidth()
            .then(if (onOpen != null) Modifier.clickable(onClick = onOpen) else Modifier)
            .heightIn(min = 56.dp)
            .padding(vertical = 4.dp),
        horizontalArrangement = Arrangement.spacedBy(12.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Column(Modifier.weight(1f)) {
            Text(name, style = MaterialTheme.typography.labelLarge)
            val detail = listOfNotNull(
                stringResource(R.string.logged).takeIf { logged },
                meal,
                entryAmount(entry),
                entry.nutrition?.let { stringResource(R.string.kcal, figure(Math.round(it.calories))) },
                entry.cost?.let { cost -> currency?.let { money(cost, it) } },
            )
            if (detail.isNotEmpty()) MutedText(detail.joinToString(" · "))
            entry.notes?.takeIf { it.isNotBlank() }?.let { MutedText(it) }
        }
        if (onLog != null && entry.canLog && !logged) {
            IconAction(R.drawable.ic_plus, stringResource(R.string.log_planned, name), {
                haptics.performHapticFeedback(HapticFeedbackType.Confirm)
                onLog()
            }, Modifier.atEdge())
        }
        options(name)
    }
}
