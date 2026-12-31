package com.zaftech.mizan.ui.connections

import androidx.annotation.StringRes
import androidx.compose.foundation.background
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxHeight
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.height
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.items
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.pluralStringResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.api.AppUsage
import com.zaftech.mizan.api.DayUse
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.api.ToolUse
import com.zaftech.mizan.ui.HairRule
import com.zaftech.mizan.ui.Heading
import com.zaftech.mizan.ui.Loaded
import com.zaftech.mizan.ui.LoadedPage
import com.zaftech.mizan.ui.LoadingViewModel
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.dateText
import com.zaftech.mizan.ui.figure
import com.zaftech.mizan.ui.theme.ledger
import java.time.LocalDate
import java.time.ZoneOffset

class AppUsageViewModel(private val api: MizanApi) : LoadingViewModel<AppUsage>() {
    override suspend fun load() = api.appUsage()
}

@Composable
fun AppUsageScreen(state: Loaded<AppUsage>, onBack: () -> Unit, onRefresh: () -> Unit) {
    LoadedPage(stringResource(R.string.app_usage), state, onBack, onRefresh) { usage ->
        if (usage.overview.totalCalls == 0) {
            item("none") { MutedText(stringResource(R.string.no_app_usage)) }
            return@LoadedPage
        }
        item("overview") {
            MutedText(stringResource(R.string.app_usage_detail), Modifier.padding(bottom = 12.dp))
            Line(R.string.calls, figure(usage.overview.totalCalls))
            Line(R.string.failed_calls, figure(usage.overview.failedCalls))
            Line(R.string.average_time, stringResource(R.string.milliseconds, figure(usage.overview.averageExecutionTimeMs)))
        }
        item("days") {
            Heading(R.string.calls_each_day)
            Days(usage.dailyUsage)
        }
        item("tools") { Heading(R.string.calls_by_tool) }
        items(usage.toolUsage, key = ToolUse::toolName) { tool ->
            Line(tool.toolName, pluralStringResource(R.plurals.calls_of_tool, tool.callCount, figure(tool.callCount)))
        }
    }
}

/** A bar for each of the last days, also for those without a call, which the API leaves out. */
@Composable
private fun Days(used: List<DayUse>) {
    val calls = used.associate { LocalDate.parse(it.date) to it.callCount }
    // The API counts in days of UTC.
    val today = LocalDate.now(ZoneOffset.UTC)
    val days = (DAYS downTo 0L).map(today::minusDays)
    val most = calls.values.maxOrNull() ?: return
    Row(
        Modifier.fillMaxWidth().height(96.dp).padding(top = 8.dp),
        horizontalArrangement = Arrangement.spacedBy(2.dp),
        verticalAlignment = Alignment.Bottom,
    ) {
        days.forEach { day ->
            val share = (calls[day] ?: 0).toFloat() / most
            Box(Modifier.weight(1f).fillMaxHeight(share.coerceAtLeast(0.02f)).background(if (share > 0) MaterialTheme.ledger.teal else MaterialTheme.ledger.track))
        }
    }
    Row(Modifier.fillMaxWidth().padding(top = 4.dp), horizontalArrangement = Arrangement.SpaceBetween) {
        MutedText(dateText(days.first(), "dMMM"))
        MutedText(dateText(days.last(), "dMMM"))
    }
}

@Composable
private fun Line(@StringRes name: Int, value: String) = Line(stringResource(name), value)

@Composable
private fun Line(name: String, value: String) {
    HairRule()
    Row(Modifier.padding(vertical = 10.dp).semantics(mergeDescendants = true) {}, horizontalArrangement = Arrangement.spacedBy(12.dp)) {
        Text(name, Modifier.weight(1f), style = MaterialTheme.typography.bodyMedium)
        Text(value, style = MaterialTheme.typography.labelLarge)
    }
}

/** How far back the API counts. */
private const val DAYS = 30L
