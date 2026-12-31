package com.zaftech.mizan.ui.foods

import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewModelScope
import com.zaftech.mizan.R
import com.zaftech.mizan.api.IdempotencyKey
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.api.PriceReport
import com.zaftech.mizan.ui.Choices
import com.zaftech.mizan.ui.ErrorNote
import com.zaftech.mizan.ui.FormPage
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.NumberField
import com.zaftech.mizan.ui.PrimaryButton
import com.zaftech.mizan.ui.typed
import com.zaftech.mizan.ui.typedAmount
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch
import java.io.IOException

internal val PriceUnits = listOf("g", "kg", "ml", "l", "piece", "lb", "oz", "gal", "fl oz", "dozen")

data class ReportPriceState(
    val price: String = "",
    val quantity: String,
    val unit: String,
    val note: String = "",
    val busy: Boolean = false,
    val sent: Boolean = false,
    val error: IOException? = null,
) {
    /** Null while an amount is missing. */
    fun report(): PriceReport? {
        val paid = typedAmount(price) ?: return null
        val bought = typedAmount(quantity) ?: return null
        return PriceReport(paid, bought, unit, note.trim().ifEmpty { null })
    }
}

/** [quantity] and [unit] are those of the price shown, when there is one. */
class ReportPriceViewModel(
    private val api: MizanApi,
    private val foodId: String,
    quantity: Double?,
    unit: String?,
) : ViewModel() {
    private val _state = MutableStateFlow(ReportPriceState(quantity = typed(quantity ?: 1.0), unit = unit?.takeIf { it in PriceUnits } ?: "kg"))
    val state: StateFlow<ReportPriceState> = _state.asStateFlow()

    private val key = IdempotencyKey<PriceReport>()

    fun change(state: ReportPriceState) = _state.update { state }

    fun send() {
        val report = _state.value.report() ?: return
        if (_state.value.busy || _state.value.sent) return
        _state.update { it.copy(busy = true, error = null) }
        viewModelScope.launch {
            try {
                api.reportPrice(foodId, report, key.of(report))
                key.done()
                _state.update { it.copy(sent = true) }
            } catch (e: IOException) {
                _state.update { it.copy(error = e) }
            } finally {
                _state.update { it.copy(busy = false) }
            }
        }
    }
}

@Composable
fun ReportPriceScreen(
    foodName: String,
    currency: String,
    state: ReportPriceState,
    onBack: () -> Unit,
    onChange: (ReportPriceState) -> Unit,
    onSend: () -> Unit,
) {
    FormPage(
        stringResource(R.string.report_price),
        onBack,
        bottom = {
            state.error?.let { ErrorNote(it) }
            if (state.sent) {
                PrimaryButton(stringResource(R.string.done), onBack, Modifier.fillMaxWidth())
            } else {
                PrimaryButton(
                    stringResource(if (state.busy) R.string.sending_report else R.string.send_report),
                    onSend,
                    Modifier.fillMaxWidth(),
                    enabled = state.report() != null && !state.busy,
                )
            }
        },
    ) {
        if (state.sent) {
            Text(stringResource(R.string.report_sent), Modifier.semantics { liveRegion = LiveRegionMode.Polite })
        } else {
            MutedText(stringResource(R.string.report_price_why, foodName))
            NumberField(state.price, { onChange(state.copy(price = it)) }, stringResource(R.string.price_in, currency), Modifier.fillMaxWidth())
            NumberField(state.quantity, { onChange(state.copy(quantity = it)) }, stringResource(R.string.quantity), Modifier.fillMaxWidth())
            Choices(PriceUnits, state.unit, { it }, { onChange(state.copy(unit = it)) }, Modifier.padding(vertical = 4.dp))
            OutlinedTextField(
                state.note,
                { onChange(state.copy(note = it)) },
                Modifier.fillMaxWidth(),
                label = { Text(stringResource(R.string.price_note)) },
            )
        }
    }
}
