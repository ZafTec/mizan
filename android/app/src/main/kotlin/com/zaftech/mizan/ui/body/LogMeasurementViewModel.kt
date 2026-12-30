package com.zaftech.mizan.ui.body

import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewModelScope
import com.zaftech.mizan.api.IdempotencyKey
import com.zaftech.mizan.api.Measurement
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.ui.typedAmount
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch
import java.io.IOException
import java.time.LocalDate

data class LogMeasurementState(
    val date: LocalDate,
    /** As typed; a field left alone has no entry. */
    val amounts: Map<Metric, String> = emptyMap(),
    val notes: String = "",
    val saving: Boolean = false,
    val saved: Boolean = false,
    val error: IOException? = null,
) {
    /** Text that is not an amount stops the save, so a slip is never dropped without a word. */
    fun isWrong(metric: Metric) = amounts[metric].let { !it.isNullOrBlank() && typedAmount(it) == null }

    val canSave get() = !saving && amounts.values.any { it.isNotBlank() } && Metric.entries.none(::isWrong)
}

class LogMeasurementViewModel(private val api: MizanApi, date: LocalDate) : ViewModel() {
    private val _state = MutableStateFlow(LogMeasurementState(date))
    val state: StateFlow<LogMeasurementState> = _state.asStateFlow()

    private val key = IdempotencyKey<Measurement>()

    fun setAmount(metric: Metric, text: String) =
        _state.update { it.copy(amounts = it.amounts + (metric to text), error = null) }

    fun setNotes(notes: String) = _state.update { it.copy(notes = notes, error = null) }

    fun save() {
        val current = _state.value
        if (!current.canSave || current.saved) return
        val measurement = current.toMeasurement()
        _state.update { it.copy(saving = true, error = null) }
        viewModelScope.launch {
            try {
                api.logMeasurement(measurement, key.of(measurement))
                key.done()
                _state.update { it.copy(saved = true) }
            } catch (e: IOException) {
                _state.update { it.copy(error = e) }
            } finally {
                _state.update { it.copy(saving = false) }
            }
        }
    }

    private fun LogMeasurementState.toMeasurement(): Measurement {
        fun amount(metric: Metric) = amounts[metric]?.let(::typedAmount)
        return Measurement(
            date = date.toString(),
            weightKg = amount(Metric.Weight),
            bodyFatPercentage = amount(Metric.BodyFat),
            muscleMassKg = amount(Metric.MuscleMass),
            waistCm = amount(Metric.Waist),
            hipsCm = amount(Metric.Hips),
            chestCm = amount(Metric.Chest),
            leftArmCm = amount(Metric.LeftArm),
            rightArmCm = amount(Metric.RightArm),
            leftThighCm = amount(Metric.LeftThigh),
            rightThighCm = amount(Metric.RightThigh),
            notes = notes.trim().ifEmpty { null },
        )
    }
}
