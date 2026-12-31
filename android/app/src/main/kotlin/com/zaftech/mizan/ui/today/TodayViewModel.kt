package com.zaftech.mizan.ui.today

import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewModelScope
import com.zaftech.mizan.api.DailyNutrition
import com.zaftech.mizan.api.Hydration
import com.zaftech.mizan.api.IdempotencyKey
import com.zaftech.mizan.api.LogDrink
import com.zaftech.mizan.api.Measurement
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.api.PlanDayView
import com.zaftech.mizan.api.PlanEntry
import com.zaftech.mizan.api.Workout
import com.zaftech.mizan.ui.plans.EntryLogger
import com.zaftech.mizan.ui.plans.Logging
import java.io.IOException
import java.time.LocalDate
import kotlinx.coroutines.Job
import kotlinx.coroutines.async
import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch

data class Day(
    val nutrition: DailyNutrition,
    val meals: List<Meal>,
    val hydration: Hydration,
    val measurement: Measurement?,
    val workouts: List<Workout>,
    val plan: PlanDayView? = null,
)

data class TodayState(
    val date: LocalDate,
    val today: LocalDate,
    val day: Day? = null,
    val loading: Boolean = true,
    /** A water or removal request is on its way. */
    val busy: Boolean = false,
    val error: IOException? = null,
)

class TodayViewModel(
    private val api: MizanApi,
    /** The day to open on, today by default. */
    date: LocalDate? = null,
    private val clock: () -> LocalDate = LocalDate::now,
) : ViewModel() {
    private val _state = MutableStateFlow(clock().let { TodayState(date = date ?: it, today = it) })
    val state: StateFlow<TodayState> = _state.asStateFlow()

    private var loading: Job? = null
    private val drinkKey = IdempotencyKey<LogDrink>()
    private val logger = EntryLogger(api, viewModelScope) { refresh() }
    val logging: StateFlow<Logging> = logger.state

    /** Loads the day again. Someone who was looking at today still is after midnight. */
    fun refresh() {
        val today = clock()
        val current = _state.value
        show(if (current.date == current.today) today else current.date, today)
    }

    fun move(days: Long) = show(_state.value.date.plusDays(days), clock())

    private fun show(date: LocalDate, today: LocalDate) {
        loading?.cancel()
        _state.update {
            it.copy(date = date, today = today, day = it.day.takeIf { _ -> it.date == date }, loading = true, error = null)
        }
        loading = viewModelScope.launch {
            try {
                val day = load(date)
                _state.update { it.copy(day = day, loading = false) }
            } catch (e: IOException) {
                _state.update { it.copy(loading = false, error = e) }
            }
        }
    }

    private suspend fun load(date: LocalDate): Day = coroutineScope {
        val sent = logging.value.sent
        val nutrition = async { api.nutrition(date) }
        val diary = async { api.diary(date) }
        val hydration = async { api.hydration(date) }
        val measurement = async { api.measurement(date) }
        val workouts = async { api.workouts(date) }
        val plan = async { api.planDay(date) }
        Day(nutrition.await(), diary.await().byMeal(), hydration.await(), measurement.await(), workouts.await(), plan.await())
            .also { logger.seen(sent) }
    }

    fun logPlanned(plan: String, entries: List<PlanEntry>) = logger.log(plan, entries, _state.value.date)

    fun addWater(volumeMl: Int) = change {
        val drink = LogDrink(volumeMl, _state.value.date.toString())
        api.logDrink(drink, drinkKey.of(drink))
        drinkKey.done()
    }

    fun remove(line: MealLine) = change {
        if (line.isGroup) api.deleteGroup(line.id) else api.deleteEntry(line.id)
    }

    private fun change(send: suspend () -> Unit) {
        if (_state.value.busy) return
        _state.update { it.copy(busy = true, error = null) }
        viewModelScope.launch {
            try {
                send()
                refresh()
            } catch (e: IOException) {
                _state.update { it.copy(error = e) }
            } finally {
                _state.update { it.copy(busy = false) }
            }
        }
    }
}
