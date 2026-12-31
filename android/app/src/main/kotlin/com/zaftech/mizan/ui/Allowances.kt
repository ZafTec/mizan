package com.zaftech.mizan.ui

import androidx.annotation.StringRes
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.api.Allowance
import com.zaftech.mizan.api.AssistantUsage
import java.time.Instant
import java.time.ZoneId

/** What is used today of what the plan allows. */
@Composable
fun Allowances(usage: AssistantUsage) = Column {
    Used(R.string.usage_questions, usage.today.requestsUsed, usage.today.requestLimit)
    Used(R.string.usage_tokens, usage.today.tokensUsed, usage.today.tokenLimit)
    Used(R.string.usage_estimates, usage.estimates.requestsUsed, usage.estimates.requestLimit)
    Used(R.string.usage_plans, usage.planning.requestsUsed, usage.planning.requestLimit)
    MutedText(stringResource(R.string.usage_resets, timeText(usage.today.reset)), Modifier.padding(vertical = 4.dp))
}

private val Allowance.reset get() = Instant.parse(resetsAt).atZone(ZoneId.systemDefault()).toLocalTime()

@Composable
private fun Used(@StringRes name: Int, used: Int, limit: Int) = Column {
    HairRule()
    Row(
        Modifier.fillMaxWidth().padding(top = 10.dp, bottom = 6.dp).semantics(mergeDescendants = true) {},
        horizontalArrangement = Arrangement.spacedBy(12.dp),
    ) {
        Text(stringResource(name), Modifier.weight(1f), style = MaterialTheme.typography.bodyMedium)
        val text = if (limit > 0) stringResource(R.string.used_of, figure(used), figure(limit)) else stringResource(R.string.not_on_your_plan)
        Text(text, style = MaterialTheme.typography.labelLarge)
    }
    if (limit > 0) Bar(used.toDouble(), limit.toDouble(), MaterialTheme.colorScheme.primary, Modifier.padding(bottom = 10.dp))
}
