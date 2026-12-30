package com.zaftech.mizan.ui.body

import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewModelScope
import com.zaftech.mizan.api.Measurement
import com.zaftech.mizan.api.MeasurementPage
import com.zaftech.mizan.api.MizanApi
import kotlinx.coroutines.Job
import kotlinx.coroutines.async
import kotlinx.coroutines.awaitAll
import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch
import java.io.IOException

data class MeasurementsState(
    /** Newest first; null until the first answer. */
    val measurements: List<Measurement>? = null,
    val hasOlder: Boolean = false,
    val loading: Boolean = true,
    val error: IOException? = null,
)

class MeasurementsViewModel(private val api: MizanApi) : ViewModel() {
    private val _state = MutableStateFlow(MeasurementsState())
    val state: StateFlow<MeasurementsState> = _state.asStateFlow()

    private var working: Job? = null
    private var pages = 1

    fun refresh() = work { load(pages) }

    fun older() = work { load(pages + 1) }

    fun remove(measurement: Measurement) = work {
        api.deleteMeasurement(checkNotNull(measurement.id))
        load(pages)
    }

    /** Always every page so far, so a refresh or a removal keeps the older days that are shown. */
    private suspend fun load(count: Int) {
        val answers = coroutineScope { (1..count).map { async { api.measurements(it, PAGE_SIZE) } }.awaitAll() }
        pages = count
        _state.update {
            it.copy(
                // A day logged elsewhere between two answers moves the pages by one, so a row can come twice.
                measurements = answers.flatMap(MeasurementPage::items).distinctBy(Measurement::id),
                hasOlder = count * PAGE_SIZE < answers.last().totalCount,
            )
        }
    }

    /** One at a time: a removal is never cut short, and a tap meanwhile does nothing. */
    private fun work(task: suspend () -> Unit) {
        if (working?.isActive == true) return
        _state.update { it.copy(loading = true, error = null) }
        working = viewModelScope.launch {
            try {
                task()
            } catch (e: IOException) {
                _state.update { it.copy(error = e) }
            } finally {
                _state.update { it.copy(loading = false) }
            }
        }
    }

    private companion object {
        /** The most the API gives at once. */
        const val PAGE_SIZE = 100
    }
}
