package com.zaftech.mizan.ui.history

import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.items
import androidx.compose.material3.MaterialTheme
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.pluralStringResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.api.LoggedDay
import com.zaftech.mizan.api.LoggedDays
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.ui.IconAction
import com.zaftech.mizan.ui.LinkRow
import com.zaftech.mizan.ui.Loaded
import com.zaftech.mizan.ui.LoadedPage
import com.zaftech.mizan.ui.LoadingViewModel
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.Rule
import com.zaftech.mizan.ui.atEdge
import com.zaftech.mizan.ui.dateText
import com.zaftech.mizan.ui.dayName
import com.zaftech.mizan.ui.figure
import com.zaftech.mizan.ui.measured
import com.zaftech.mizan.ui.theme.ledger
import com.zaftech.mizan.ui.workouts.Figure
import kotlinx.coroutines.async
import kotlinx.coroutines.coroutineScope
import java.time.LocalDate

/** Two weeks of the log. */
data class History(
    val end: LocalDate,
    val today: LocalDate,
    val food: LoggedDays,
    val workouts: Map<LocalDate, Int>,
    val weights: Map<LocalDate, Double>,
) {
    val start: LocalDate get() = end.minusDays(DAYS - 1L)

    companion object {
        const val DAYS = 14
    }
}

class HistoryViewModel(private val api: MizanApi) : LoadingViewModel<History>() {
    /** Null for the days up to today, also after midnight. */
    private var end: LocalDate? = null

    override suspend fun load(): History = coroutineScope {
        val today = LocalDate.now()
        val last = end ?: today
        val first = last.minusDays(History.DAYS - 1L)
        val food = async { api.loggedDays(History.DAYS, last) }
        val workouts = async { api.workouts(first, last) }
        val measurements = async { api.measurements(first, last) }
        History(
            last,
            today,
            food.await(),
            workouts.await().items.groupingBy { it.day }.eachCount(),
            measurements.await().mapNotNull { m -> m.weightKg?.let { m.day to it } }.toMap(),
        )
    }

    fun earlier() = move(-History.DAYS.toLong())

    fun later() = move(History.DAYS.toLong())

    private fun move(days: Long) {
        val shown = state.value.value ?: return
        change { end = shown.end.plusDays(days).takeIf { it.isBefore(shown.today) } }
    }
}

@Composable
fun HistoryScreen(
    state: Loaded<History>,
    onBack: () -> Unit,
    onRefresh: () -> Unit,
    onEarlier: () -> Unit,
    onLater: () -> Unit,
    onDay: (LocalDate) -> Unit,
) {
    LoadedPage(stringResource(R.string.history), state, onBack, onRefresh) { history ->
        val byDay = history.food.days.associateBy { it.day }
        item("period") {
            Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
                MutedText(
                    stringResource(R.string.date_range, dateText(history.start, "dMMM"), dateText(history.end, "dMMMy")),
                    Modifier.weight(1f),
                )
                IconAction(R.drawable.ic_chevron_left, stringResource(R.string.earlier_days), onEarlier)
                IconAction(
                    R.drawable.ic_chevron_right,
                    stringResource(R.string.later_days),
                    onLater,
                    Modifier.atEdge(),
                    enabled = history.end.isBefore(history.today),
                )
            }
        }
        if (byDay.isNotEmpty()) item("chart") { CaloriesByDay(history.food, history.start, history.end, Modifier.padding(vertical = 8.dp)) }
        item("averages") {
            Figure(
                stringResource(R.string.days_logged),
                stringResource(R.string.count_of, history.food.days.size, History.DAYS),
            )
            Averages(history.food)
            Rule()
        }
        items((0L until History.DAYS).map(history.end::minusDays), key = { it.toEpochDay() }) { day ->
            val food = byDay[day]
            LinkRow(
                dayName(day, history.today),
                daySummary(food, history.workouts[day] ?: 0, history.weights[day]),
                { onDay(day) },
                trailing = food?.let { stringResource(R.string.kcal, figure(it.calories)) },
            )
        }
    }
}

@Composable
private fun daySummary(food: LoggedDay?, workouts: Int, weight: Double?): String = buildList {
    if (food != null) {
        standing(food.standing)?.let { add(it) }
        add(stringResource(R.string.grams_protein, figure(food.protein)))
    }
    if (workouts > 0) add(pluralStringResource(R.plurals.workouts, workouts, workouts))
    if (weight != null) add(stringResource(R.string.kg, measured(weight)))
    if (isEmpty()) add(stringResource(R.string.empty_day))
}.joinToString(" · ")

/** Nothing for a day that is only logged: its figures say so already. */
@Composable
private fun standing(name: String): String? = when (name) {
    "InProgress" -> stringResource(R.string.day_in_progress)
    "OnTarget" -> stringResource(R.string.on_target)
    "Over" -> stringResource(R.string.over_target)
    "Under" -> stringResource(R.string.under_target)
    else -> null
}

@Composable
internal fun Averages(food: LoggedDays) {
    val none = stringResource(R.string.no_figure)
    Figure(stringResource(R.string.average_calories), food.averageCalories?.let { stringResource(R.string.kcal, figure(it)) } ?: none)
    Figure(stringResource(R.string.average_protein), food.averageProteinGrams?.let { stringResource(R.string.grams, figure(it)) } ?: none)
    if (food.averageLeavesOutToday) MutedText(stringResource(R.string.today_not_averaged), Modifier.padding(bottom = 10.dp))
}

@Composable
internal fun CaloriesByDay(food: LoggedDays, start: LocalDate, end: LocalDate, modifier: Modifier = Modifier) = DayBars(
    food.days.associate { it.day to it.calories },
    start,
    end,
    food.targetCalories,
    MaterialTheme.ledger.teal,
    chartText(R.string.calories, food.averageCalories, food.targetCalories, R.string.kcal),
    modifier,
)

@Composable
internal fun chartText(name: Int, average: Double?, target: Double?, unit: Int): String = listOfNotNull(
    stringResource(R.string.by_day, stringResource(name)),
    average?.let { stringResource(R.string.average_of, stringResource(unit, figure(it))) },
    target?.let { stringResource(R.string.target_of, stringResource(unit, figure(it))) },
).joinToString(", ")
