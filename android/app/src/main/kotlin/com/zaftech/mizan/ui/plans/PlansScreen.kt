package com.zaftech.mizan.ui.plans

import androidx.annotation.StringRes
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyListScope
import androidx.compose.foundation.lazy.items
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.pluralStringResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.api.MealPlanSummary
import com.zaftech.mizan.ui.LinkRow
import com.zaftech.mizan.ui.Loaded
import com.zaftech.mizan.ui.LoadedPage
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.PrimaryButton
import com.zaftech.mizan.ui.SectionHeader
import java.time.LocalDate

@Composable
fun PlansScreen(state: Loaded<Plans>, onBack: () -> Unit, onRefresh: () -> Unit, onNew: () -> Unit, onPlan: (MealPlanSummary) -> Unit) {
    val today = LocalDate.now()
    LoadedPage(
        stringResource(R.string.meal_plans),
        state,
        onBack,
        onRefresh,
        bottom = { PrimaryButton(stringResource(R.string.new_plan), onNew, Modifier.fillMaxWidth()) },
    ) { plans ->
        if (plans.items.isEmpty()) item("none") { MutedText(stringResource(R.string.no_plans)) }
        val byStatus = plans.items.groupBy { it.status }
        section(R.string.plans_active, byStatus["Active"].orEmpty().sortedByDescending { it.covers(today) }, plans.viewer, today, onPlan)
        section(R.string.plans_drafts, byStatus["Draft"].orEmpty(), plans.viewer, today, onPlan)
        section(R.string.plans_past, byStatus["Archived"].orEmpty(), plans.viewer, today, onPlan)
    }
}

private fun LazyListScope.section(
    @StringRes title: Int,
    plans: List<MealPlanSummary>,
    viewer: String?,
    today: LocalDate,
    onPlan: (MealPlanSummary) -> Unit,
) {
    if (plans.isEmpty()) return
    item("section-$title") { SectionHeader(stringResource(title), Modifier.padding(top = 12.dp)) }
    items(plans, key = MealPlanSummary::id) { plan ->
        val byViewer = plan.authoredByUserId == viewer
        LinkRow(
            plan.name ?: stringResource(R.string.meal_plan),
            listOfNotNull(
                planDates(plan.startDate, plan.endDate, plan.durationDays),
                stringResource(R.string.plan_now).takeIf { plan.status == "Active" && plan.covers(today) },
                if (plan.authoredByUserId != null && !byViewer) fromCoach(plan.authoredByName) else null,
                stringResource(R.string.plan_for_client).takeIf { plan.authoredByUserId != null && byViewer && plan.userId != null && plan.userId != viewer },
                stringResource(R.string.household).takeIf { plan.householdId != null },
                stringResource(R.string.drafted_by_assistant).takeIf { plan.generatedFrom != null },
            ).joinToString(" · "),
            { onPlan(plan) },
            trailing = pluralStringResource(R.plurals.entries, plan.entryCount, plan.entryCount),
        )
    }
}

private fun MealPlanSummary.covers(date: LocalDate): Boolean =
    startDate != null && endDate != null && date in LocalDate.parse(startDate)..LocalDate.parse(endDate)
