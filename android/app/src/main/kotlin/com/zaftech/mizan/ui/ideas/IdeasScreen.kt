package com.zaftech.mizan.ui.ideas

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.items
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.hapticfeedback.HapticFeedbackType
import androidx.compose.ui.platform.LocalHapticFeedback
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.api.MealIdea
import com.zaftech.mizan.ui.ErrorNote
import com.zaftech.mizan.ui.HairRule
import com.zaftech.mizan.ui.IconAction
import com.zaftech.mizan.ui.ListPage
import com.zaftech.mizan.ui.LoadingRows
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.PrimaryButton
import com.zaftech.mizan.ui.atEdge
import com.zaftech.mizan.ui.figure
import com.zaftech.mizan.ui.measured

/** What to eat for the rest of today. [onLog] gets an idea of the assistant or a meal of the plan. */
@Composable
fun IdeasScreen(state: IdeasState, onBack: () -> Unit, onAsk: () -> Unit, onAllow: () -> Unit, onLog: (MealIdea) -> Unit) {
    ListPage(
        stringResource(R.string.meal_ideas),
        onBack,
        trailing = {
            if (state.ideas != null) {
                IconAction(R.drawable.ic_refresh_cw, stringResource(R.string.other_ideas), onAsk, enabled = !state.asking)
            }
        },
    ) {
        state.error?.let { error -> item("error") { ErrorNote(error, onRetry = onAsk) } }
        if (state.asking) {
            item("asking") {
                MutedText(
                    stringResource(R.string.finding_ideas),
                    Modifier.padding(bottom = 12.dp).semantics { liveRegion = LiveRegionMode.Polite },
                )
                if (state.ideas == null) LoadingRows()
            }
        } else if (state.needsPermission) {
            item("permission") {
                Column(verticalArrangement = Arrangement.spacedBy(12.dp)) {
                    Text(stringResource(R.string.ideas_need_meals))
                    PrimaryButton(stringResource(R.string.allow_meals), onAllow)
                }
            }
        }
        val ideas = state.ideas ?: return@ListPage
        if (ideas.suggestions.isEmpty()) item("none") { MutedText(stringResource(R.string.no_ideas)) }
        items(ideas.suggestions) { idea -> Idea(idea, idea.planEntryId in state.logged, onLog) }
        ideas.note?.let { note -> item("note") { MutedText(note, Modifier.padding(top = 12.dp)) } }
    }
}

@Composable
private fun Idea(idea: MealIdea, logged: Boolean, onLog: (MealIdea) -> Unit) {
    val haptics = LocalHapticFeedback.current
    HairRule()
    Row(
        Modifier.fillMaxWidth().heightIn(min = 56.dp).padding(vertical = 12.dp),
        horizontalArrangement = Arrangement.spacedBy(12.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Column(Modifier.weight(1f), verticalArrangement = Arrangement.spacedBy(2.dp)) {
            Text(idea.title, style = MaterialTheme.typography.labelLarge)
            val figures = listOfNotNull(
                stringResource(R.string.logged).takeIf { logged },
                idea.grams?.let { stringResource(R.string.grams, measured(it)) },
                idea.servings?.let { stringResource(if (it == 1.0) R.string.one_serving else R.string.n_servings, measured(it)) },
                stringResource(R.string.kcal, figure(Math.round(idea.calories))),
                stringResource(
                    R.string.macros,
                    figure(Math.round(idea.protein)), figure(Math.round(idea.carbs)), figure(Math.round(idea.fat)),
                ),
            )
            MutedText(figures.joinToString(" · "))
            if (idea.overTarget) Text(stringResource(R.string.over_carb_limit), style = MaterialTheme.typography.bodyMedium)
            // Why a planned meal is here is that it is planned.
            Text(if (idea.isPlanned) idea.description else idea.reason, style = MaterialTheme.typography.bodyMedium)
        }
        if (!logged) {
            IconAction(R.drawable.ic_plus, stringResource(R.string.log_planned, idea.title), {
                if (idea.isPlanned) haptics.performHapticFeedback(HapticFeedbackType.Confirm)
                onLog(idea)
            }, Modifier.atEdge())
        }
    }
}
