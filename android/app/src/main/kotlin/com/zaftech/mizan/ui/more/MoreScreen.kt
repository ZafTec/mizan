package com.zaftech.mizan.ui.more

import androidx.compose.foundation.layout.padding
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.ui.LinkRow
import com.zaftech.mizan.ui.ListPage
import com.zaftech.mizan.ui.SectionHeader
import com.zaftech.mizan.ui.figure

class MoreActions(
    val onBack: () -> Unit,
    val onAsk: () -> Unit,
    val onIdeas: () -> Unit,
    val onHistory: () -> Unit,
    val onProgress: () -> Unit,
    val onHabits: () -> Unit,
    val onAchievements: () -> Unit,
    val onNotices: () -> Unit,
    val onReminders: () -> Unit,
    val onFoods: () -> Unit,
    val onRecipes: () -> Unit,
    val onPlans: () -> Unit,
    val onShoppingLists: () -> Unit,
    val onGoal: () -> Unit,
    val onWorkouts: () -> Unit,
    val onMeasurements: () -> Unit,
    val onCircle: () -> Unit,
    val onHousehold: () -> Unit,
    val onCoach: () -> Unit,
    val onSettings: () -> Unit,
    val onPrivacy: () -> Unit,
    val onSignOut: () -> Unit,
)

/** Everything that Today does not open by itself. */
@Composable
fun MoreScreen(unread: Int, actions: MoreActions) {
    ListPage(stringResource(R.string.more), actions.onBack) {
        item("pages") {
            LinkRow(stringResource(R.string.ask_mizan), stringResource(R.string.ask_mizan_detail), actions.onAsk)
            LinkRow(stringResource(R.string.meal_ideas), stringResource(R.string.meal_ideas_detail), actions.onIdeas)
            LinkRow(stringResource(R.string.history), stringResource(R.string.history_detail), actions.onHistory)
            LinkRow(stringResource(R.string.progress), stringResource(R.string.progress_detail), actions.onProgress)
            LinkRow(stringResource(R.string.habits), stringResource(R.string.habits_detail), actions.onHabits)
            LinkRow(stringResource(R.string.achievements), stringResource(R.string.achievements_detail), actions.onAchievements)
            LinkRow(
                stringResource(R.string.notifications),
                stringResource(R.string.notifications_detail),
                actions.onNotices,
                trailing = if (unread > 0) figure(unread) else null,
            )
            LinkRow(stringResource(R.string.reminders), stringResource(R.string.reminders_detail), actions.onReminders)
            LinkRow(stringResource(R.string.foods), stringResource(R.string.foods_detail), actions.onFoods)
            LinkRow(stringResource(R.string.recipes), stringResource(R.string.recipes_detail), actions.onRecipes)
            LinkRow(stringResource(R.string.meal_plans), stringResource(R.string.meal_plans_detail), actions.onPlans)
            LinkRow(stringResource(R.string.shopping_lists), stringResource(R.string.shopping_lists_detail), actions.onShoppingLists)
            LinkRow(stringResource(R.string.goal), stringResource(R.string.goal_detail), actions.onGoal)
            LinkRow(stringResource(R.string.workouts), stringResource(R.string.workouts_detail), actions.onWorkouts)
            LinkRow(stringResource(R.string.training_circle), stringResource(R.string.training_circle_detail), actions.onCircle)
            LinkRow(stringResource(R.string.measurements), stringResource(R.string.measurements_detail), actions.onMeasurements)
        }
        item("account") {
            SectionHeader(stringResource(R.string.account), Modifier.padding(top = 24.dp))
            LinkRow(stringResource(R.string.household), stringResource(R.string.household_detail), actions.onHousehold)
            LinkRow(stringResource(R.string.coach), stringResource(R.string.coach_detail), actions.onCoach)
            LinkRow(stringResource(R.string.settings), stringResource(R.string.settings_detail), actions.onSettings)
            LinkRow(stringResource(R.string.privacy_policy), "", actions.onPrivacy)
            LinkRow(stringResource(R.string.sign_out), "", actions.onSignOut, opens = false)
        }
    }
}
