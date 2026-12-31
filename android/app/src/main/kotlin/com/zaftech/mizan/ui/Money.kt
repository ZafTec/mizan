package com.zaftech.mizan.ui

import androidx.annotation.StringRes
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.ui.theme.ledger
import kotlin.math.abs

/** An amount of money under what it is. */
@Composable
fun MoneyFact(@StringRes name: Int, amount: Double?, currency: String, modifier: Modifier) {
    Column(modifier) {
        MutedText(stringResource(name))
        Text(amount?.let { money(it, currency) } ?: stringResource(R.string.not_priced), style = MaterialTheme.typography.titleMedium)
    }
}

/** A budget and what is left of it. Without [left] there is nothing to compare, for which [note] is the reason. */
@Composable
fun BudgetBar(label: String, left: Double?, share: Double?, over: Boolean, currency: String, note: String?) {
    Column(verticalArrangement = Arrangement.spacedBy(6.dp)) {
        Row(Modifier.fillMaxWidth(), horizontalArrangement = Arrangement.spacedBy(12.dp)) {
            MutedText(label, Modifier.weight(1f))
            val color = if (over) MaterialTheme.colorScheme.error else MaterialTheme.colorScheme.onBackground
            val text = left?.let { stringResource(if (over) R.string.over_budget else R.string.budget_left, money(abs(it), currency)) } ?: note
            text?.let { Text(it, color = color, style = MaterialTheme.typography.labelLarge, textAlign = TextAlign.End) }
        }
        if (left != null) Bar(share ?: 0.0, 1.0, if (over) MaterialTheme.colorScheme.error else MaterialTheme.ledger.teal)
    }
}
