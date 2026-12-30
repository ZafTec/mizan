package com.zaftech.mizan.ui.body

import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.WindowInsets
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.navigationBarsPadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.safeDrawing
import androidx.compose.foundation.layout.statusBarsPadding
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.items
import androidx.compose.material3.ExperimentalMaterial3Api
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.material3.pulltorefresh.PullToRefreshBox
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.api.Measurement
import com.zaftech.mizan.ui.ArrowButton
import com.zaftech.mizan.ui.ErrorNote
import com.zaftech.mizan.ui.HairRule
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.PrimaryButton
import com.zaftech.mizan.ui.RemoveDialog
import com.zaftech.mizan.ui.Rule
import com.zaftech.mizan.ui.ScreenPadding
import com.zaftech.mizan.ui.SecondaryButton
import com.zaftech.mizan.ui.SectionHeader
import com.zaftech.mizan.ui.dateText
import com.zaftech.mizan.ui.measured

@OptIn(ExperimentalMaterial3Api::class)
@Composable
fun MeasurementsScreen(
    state: MeasurementsState,
    onBack: () -> Unit,
    onAdd: () -> Unit,
    onRefresh: () -> Unit,
    onOlder: () -> Unit,
    onRemove: (Measurement) -> Unit,
) {
    var removing by remember { mutableStateOf<Measurement?>(null) }

    Scaffold(
        contentWindowInsets = WindowInsets.safeDrawing,
        topBar = {
            Row(
                Modifier.background(MaterialTheme.colorScheme.background).statusBarsPadding().padding(horizontal = 8.dp),
                verticalAlignment = Alignment.CenterVertically,
            ) {
                ArrowButton("‹", stringResource(R.string.back), onBack)
                SectionHeader(stringResource(R.string.measurements), Modifier.weight(1f))
            }
        },
        bottomBar = {
            Column(Modifier.background(MaterialTheme.colorScheme.background)) {
                Rule()
                PrimaryButton(
                    stringResource(R.string.add_measurement),
                    onAdd,
                    Modifier.fillMaxWidth().navigationBarsPadding().padding(horizontal = ScreenPadding, vertical = 12.dp),
                )
            }
        },
    ) { insets ->
        val measurements = state.measurements
        PullToRefreshBox(
            isRefreshing = state.loading && measurements != null,
            onRefresh = onRefresh,
            modifier = Modifier.fillMaxSize().padding(insets),
            contentAlignment = Alignment.TopCenter,
        ) {
            LazyColumn(
                Modifier.widthIn(max = 640.dp).fillMaxHeight(),
                contentPadding = PaddingValues(horizontal = ScreenPadding, vertical = 12.dp),
            ) {
                state.error?.let { error ->
                    item("error") { ErrorNote(error, onRetry = onRefresh) }
                }
                when {
                    measurements == null ->
                        if (state.loading) item("loading") { MutedText(stringResource(R.string.loading)) }

                    measurements.isEmpty() -> item("none") { MutedText(stringResource(R.string.nothing_measured)) }

                    else -> {
                        item("weight") { WeightSummary(measurements) }
                        item("history") {
                            Rule(Modifier.padding(top = 24.dp))
                            SectionHeader(stringResource(R.string.measurement_history))
                        }
                        items(measurements, key = { checkNotNull(it.id) }) { Line(it) { removing = it } }
                        if (state.hasOlder) {
                            item("older") {
                                SecondaryButton(
                                    stringResource(R.string.older_measurements),
                                    onOlder,
                                    Modifier.padding(top = 12.dp),
                                    enabled = !state.loading,
                                )
                            }
                        }
                    }
                }
            }
        }
    }

    removing?.let { measurement ->
        RemoveDialog(
            stringResource(R.string.remove_measurement_title, dateText(measurement.day, "dMMMy")),
            stringResource(R.string.remove_measurement_body),
            onConfirm = {
                removing = null
                onRemove(measurement)
            },
            onDismiss = { removing = null },
        )
    }
}

@Composable
private fun WeightSummary(measurements: List<Measurement>) {
    // Oldest first, as the line is read.
    val weights = remember(measurements) {
        measurements.mapNotNull { m -> m.weightKg?.let { Weighed(m.day, it) } }.asReversed()
    }
    val latest = weights.lastOrNull() ?: return
    Column {
        MutedText(stringResource(R.string.latest_weight))
        Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            Text(
                stringResource(R.string.kg, measured(latest.kg)),
                Modifier.alignByBaseline(),
                style = MaterialTheme.typography.headlineLarge,
            )
            MutedText(stringResource(R.string.on_date, dateText(latest.day, "dMMMy")), Modifier.alignByBaseline())
        }
        if (weights.size > 1) {
            WeightTrend(weights, Modifier.padding(top = 16.dp))
        } else {
            MutedText(stringResource(R.string.second_weight), Modifier.padding(top = 8.dp))
        }
    }
}

@Composable
private fun Line(measurement: Measurement, onSelect: () -> Unit) {
    HairRule()
    Column(
        Modifier
            .fillMaxWidth()
            .clickable(onClickLabel = stringResource(R.string.remove), onClick = onSelect)
            .heightIn(min = 48.dp)
            .padding(vertical = 8.dp),
        verticalArrangement = Arrangement.Center,
    ) {
        Row(horizontalArrangement = Arrangement.spacedBy(12.dp)) {
            Text(dateText(measurement.day, "dMMMy"), Modifier.weight(1f), style = MaterialTheme.typography.labelLarge)
            measurement.weightKg?.let {
                Text(stringResource(R.string.kg, measured(it)), style = MaterialTheme.typography.labelLarge)
            }
        }
        MeasurementDetails(measurement)
    }
}
