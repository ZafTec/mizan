package com.zaftech.mizan.ui.today

import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyListScope
import androidx.compose.foundation.lazy.items
import androidx.compose.runtime.Composable
import androidx.compose.runtime.remember
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalConfiguration
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.api.PlanDayView
import com.zaftech.mizan.api.PlanEntry
import com.zaftech.mizan.ui.ErrorNote
import com.zaftech.mizan.ui.IconAction
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.QuietButton
import com.zaftech.mizan.ui.Rule
import com.zaftech.mizan.ui.SectionHeader
import com.zaftech.mizan.ui.atEdge
import com.zaftech.mizan.ui.mealName
import com.zaftech.mizan.ui.plans.EntryRow
import com.zaftech.mizan.ui.plans.Logging
import com.zaftech.mizan.ui.plans.inOrder
import java.time.LocalTime
import java.time.format.DateTimeFormatter
import java.time.format.FormatStyle

/** What is still planned for the day. What was logged from it is in the diary below. */
internal fun LazyListScope.dayPlan(view: PlanDayView, logging: Logging, onPlan: () -> Unit, onLog: (List<PlanEntry>) -> Unit) {
    val planned = view.day.slots.inOrder().flatMap { slot -> slot.entries.map { slot.slot to it } }
    val left = planned.filterNot { (_, entry) -> logging.isLogged(entry) }
    val loggable = left.map { it.second }.filter { it.canLog }
    val logged = planned.size - left.size
    item("plan") {
        Rule(Modifier.padding(top = 12.dp))
        SectionHeader(stringResource(R.string.planned)) {
            if (loggable.size > 1) QuietButton(stringResource(R.string.log_all), { onLog(loggable) })
            IconAction(R.drawable.ic_chevron_right, stringResource(R.string.open_plan), onPlan, Modifier.atEdge())
        }
        val notes = listOfNotNull(
            if (logged > 0) stringResource(R.string.planned_logged, logged, logged + loggable.size) else null,
            view.rules.eatingWindowEnd?.let { stringResource(R.string.eat_by, timeText(it)) },
        )
        if (notes.isNotEmpty()) MutedText(notes.joinToString(" · "), Modifier.padding(bottom = 8.dp))
        logging.error?.let { ErrorNote(it) }
    }
    items(left, key = { (_, entry) -> "planned-${entry.id}" }) { (slot, entry) ->
        EntryRow(entry, logged = false, { onLog(listOf(entry)) }, meal = mealName(slot))
    }
}

/** "20:00:00" as the person's phone writes it. */
@Composable
private fun timeText(time: String): String {
    val locale = LocalConfiguration.current.locales[0]
    return remember(time, locale) { LocalTime.parse(time).format(DateTimeFormatter.ofLocalizedTime(FormatStyle.SHORT).withLocale(locale)) }
}
