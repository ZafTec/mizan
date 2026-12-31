package com.zaftech.mizan.ui.history

import androidx.compose.foundation.layout.padding
import androidx.compose.material3.MaterialTheme
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.pluralStringResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.api.LoggedDays
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.ui.Choices
import com.zaftech.mizan.ui.LinkRow
import com.zaftech.mizan.ui.Loaded
import com.zaftech.mizan.ui.LoadedPage
import com.zaftech.mizan.ui.LoadingViewModel
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.Rule
import com.zaftech.mizan.ui.SectionHeader
import com.zaftech.mizan.ui.body.WeightTrend
import com.zaftech.mizan.ui.body.Weighed
import com.zaftech.mizan.ui.figure
import com.zaftech.mizan.ui.measured
import com.zaftech.mizan.ui.theme.ledger
import com.zaftech.mizan.ui.workouts.Figure
import kotlinx.coroutines.async
import kotlinx.coroutines.coroutineScope
import java.time.LocalDate

private val Periods = listOf(7, 30, 90)

/** Food and weight over some days that end today. */
data class Trends(val days: Int, val end: LocalDate, val food: LoggedDays, val weights: List<Weighed>, val workouts: Int) {
    val start: LocalDate get() = end.minusDays(days - 1L)
}

class TrendsViewModel(private val api: MizanApi) : LoadingViewModel<Trends>() {
    private var days = 30

    override suspend fun load(): Trends = coroutineScope {
        val end = LocalDate.now()
        val start = end.minusDays(days - 1L)
        val food = async { api.loggedDays(days, end) }
        val workouts = async { api.workouts(start, end) }
        val measurements = async { api.measurements(start, end) }
        val weights = measurements.await().mapNotNull { m -> m.weightKg?.let { Weighed(m.day, it) } }
        Trends(days, end, food.await(), weights.distinctBy { it.day }.asReversed(), workouts.await().totalCount)
    }

    fun show(days: Int) = change { this.days = days }
}

@Composable
fun TrendsScreen(
    state: Loaded<Trends>,
    onBack: () -> Unit,
    onRefresh: () -> Unit,
    onPeriod: (Int) -> Unit,
    onTraining: () -> Unit,
) {
    LoadedPage(stringResource(R.string.progress), state, onBack, onRefresh) { trends ->
        val food = trends.food
        item("period") {
            Choices(Periods, trends.days, { pluralStringResource(R.plurals.days, it, it) }, onPeriod, Modifier.padding(bottom = 8.dp))
        }
        item("figures") {
            Figure(stringResource(R.string.days_logged), stringResource(R.string.count_of, food.days.size, trends.days))
            Averages(food)
            food.proteinTargetDays?.let {
                Figure(stringResource(R.string.protein_target_days), stringResource(R.string.count_of, it, food.days.size))
            }
            Figure(stringResource(R.string.workouts), figure(trends.workouts))
        }
        if (food.days.isNotEmpty()) {
            item("calories") {
                ChartTitle(R.string.calories, food.targetCalories?.let { stringResource(R.string.kcal, figure(it)) })
                CaloriesByDay(food, trends.start, trends.end)
            }
            item("protein") {
                ChartTitle(R.string.protein, food.targetProteinGrams?.let { stringResource(R.string.grams, figure(it)) })
                DayBars(
                    food.days.associate { it.day to it.protein },
                    trends.start,
                    trends.end,
                    food.targetProteinGrams,
                    MaterialTheme.ledger.teal,
                    chartText(R.string.protein, food.averageProteinGrams, food.targetProteinGrams, R.string.grams),
                )
            }
        }
        item("weight") {
            ChartTitle(R.string.weight, null)
            when (trends.weights.size) {
                0 -> MutedText(stringResource(R.string.no_weight_in_period))
                1 -> MutedText(stringResource(R.string.kg, measured(trends.weights.single().kg)))
                else -> WeightTrend(trends.weights)
            }
        }
        item("training") {
            Rule(Modifier.padding(top = 20.dp))
            LinkRow(stringResource(R.string.training), stringResource(R.string.training_detail), onTraining)
        }
    }
}

@Composable
private fun ChartTitle(name: Int, target: String?) {
    Rule(Modifier.padding(top = 20.dp))
    SectionHeader(stringResource(name)) { if (target != null) MutedText(stringResource(R.string.target_of, target)) }
}
