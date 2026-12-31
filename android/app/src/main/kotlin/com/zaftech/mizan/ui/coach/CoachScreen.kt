package com.zaftech.mizan.ui.coach

import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyListScope
import androidx.compose.foundation.lazy.items
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.api.ChangeSharing
import com.zaftech.mizan.api.Coach
import com.zaftech.mizan.api.CoachRequest
import com.zaftech.mizan.ui.HairRule
import com.zaftech.mizan.ui.Heading
import com.zaftech.mizan.ui.Loaded
import com.zaftech.mizan.ui.LoadedPage
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.PrimaryButton
import com.zaftech.mizan.ui.QuietButton
import com.zaftech.mizan.ui.RemoveDialog
import com.zaftech.mizan.ui.SectionHeader
import com.zaftech.mizan.ui.SwitchRow
import com.zaftech.mizan.ui.atStart
import com.zaftech.mizan.ui.dateText
import com.zaftech.mizan.ui.settings.dayOf

/** The person's coach and what they let the coach see, or the way to one. */
@Composable
fun CoachScreen(
    state: Loaded<Coaching>,
    model: CoachViewModel,
    onMessages: (Coach) -> Unit,
    onFind: () -> Unit,
    onBack: () -> Unit,
) {
    var ending by remember { mutableStateOf<Coach?>(null) }
    val page = state.value
    LoadedPage(
        stringResource(R.string.coach),
        state,
        onBack,
        model::refresh,
        bottom = page?.let {
            {
                if (it.coach == null) {
                    PrimaryButton(stringResource(R.string.find_coach), onFind, Modifier.fillMaxWidth())
                } else {
                    PrimaryButton(stringResource(R.string.messages), { onMessages(it.coach) }, Modifier.fillMaxWidth())
                }
            }
        },
    ) { shown ->
        if (shown.coach == null) {
            item("none") { MutedText(stringResource(R.string.no_coach), Modifier.padding(vertical = 12.dp)) }
        } else {
            coach(shown.coach, { model.share(shown.coach, it) }, onEnd = { ending = shown.coach })
        }
        requests(shown.requests)
    }
    ending?.let { coach ->
        RemoveDialog(
            stringResource(R.string.end_coaching_with, coach.name),
            stringResource(R.string.end_coaching_body),
            onConfirm = {
                ending = null
                model.end(coach)
            },
            onDismiss = { ending = null },
            confirm = stringResource(R.string.end_coaching),
        )
    }
}

private fun LazyListScope.coach(coach: Coach, onShare: (ChangeSharing) -> Unit, onEnd: () -> Unit) {
    item("coach") {
        SectionHeader(coach.name)
        MutedText(
            listOfNotNull(
                coach.trainerEmail.takeIf { it != coach.name },
                stringResource(R.string.since, dateText(dayOf(coach.startedAt), "dMMMy")),
            ).joinToString(" · "),
        )
    }
    item("shares") {
        Heading(R.string.what_you_share)
        SwitchRow(stringResource(R.string.meals_and_nutrition), stringResource(R.string.coach_sees_meals), coach.canViewNutrition) {
            onShare(ChangeSharing(canViewNutrition = it))
        }
        SwitchRow(stringResource(R.string.workouts), stringResource(R.string.coach_sees_workouts), coach.canViewWorkouts) {
            onShare(ChangeSharing(canViewWorkouts = it))
        }
        SwitchRow(stringResource(R.string.body_measurements), stringResource(R.string.coach_sees_body), coach.canViewMeasurements) {
            onShare(ChangeSharing(canViewMeasurements = it))
        }
    }
    item("does") {
        Heading(R.string.what_coach_may_do)
        SwitchRow(stringResource(R.string.messages), stringResource(R.string.coach_writes), coach.canMessage) {
            onShare(ChangeSharing(canMessage = it))
        }
        SwitchRow(stringResource(R.string.coach_drafts), stringResource(R.string.coach_drafts_detail), coach.canPlanMeals) {
            onShare(ChangeSharing(canPlanMeals = it))
        }
        QuietButton(stringResource(R.string.end_coaching), onEnd, Modifier.padding(top = 16.dp).atStart())
    }
}

private fun LazyListScope.requests(requests: List<CoachRequest>) {
    if (requests.isEmpty()) return
    item("waiting") { Heading(R.string.waiting_for_answer) }
    items(requests, key = { it.relationshipId }) { request ->
        Column {
            HairRule()
            Column(Modifier.fillMaxWidth().padding(vertical = 12.dp)) {
                Text(request.name, style = MaterialTheme.typography.labelLarge)
                MutedText(stringResource(R.string.asked_on, dateText(dayOf(request.requestedAt), "dMMM")))
            }
        }
    }
}
