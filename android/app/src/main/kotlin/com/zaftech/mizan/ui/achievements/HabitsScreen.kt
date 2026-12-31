package com.zaftech.mizan.ui.achievements

import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.lazy.items
import androidx.compose.material3.Icon
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.pluralStringResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.semantics.stateDescription
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.api.DailyHabit
import com.zaftech.mizan.api.DailyHabits
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.api.Streak
import com.zaftech.mizan.ui.Bar
import com.zaftech.mizan.ui.HairRule
import com.zaftech.mizan.ui.Loaded
import com.zaftech.mizan.ui.LoadedPage
import com.zaftech.mizan.ui.LoadingViewModel
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.SectionHeader
import com.zaftech.mizan.ui.figure
import com.zaftech.mizan.ui.mealName
import com.zaftech.mizan.ui.theme.ledger
import kotlinx.coroutines.async
import kotlinx.coroutines.coroutineScope
import java.time.LocalDate

data class CheckIn(val habits: DailyHabits, val streak: Streak)

class HabitsViewModel(private val api: MizanApi) : LoadingViewModel<CheckIn>() {
    override suspend fun load(): CheckIn = coroutineScope {
        val streak = async { api.streak() }
        CheckIn(api.dailyHabits(LocalDate.now()), streak.await())
    }
}

/** What the day asks for. A row goes to where the person can do it. */
@Composable
fun HabitsScreen(
    state: Loaded<CheckIn>,
    onBack: () -> Unit,
    onRefresh: () -> Unit,
    onMeal: (String) -> Unit,
    onGoal: () -> Unit,
) {
    LoadedPage(stringResource(R.string.habits), state, onBack, onRefresh) { (day, streak) ->
        item("streak") { StreakNow(streak) }
        item("title") {
            SectionHeader(stringResource(R.string.today), Modifier.padding(top = 20.dp)) {
                MutedText(stringResource(R.string.count_of, day.done, day.habits.size))
            }
        }
        items(day.habits, key = { it.key }) { habit ->
            HabitRow(habit) { if (habit.target == null) onMeal(habit.key.uppercase()) else onGoal() }
        }
    }
}

@Composable
private fun StreakNow(streak: Streak) {
    Column(Modifier.fillMaxWidth().semantics(mergeDescendants = true) {}) {
        Text(
            pluralStringResource(R.plurals.day_streak, streak.currentStreak, streak.currentStreak),
            style = MaterialTheme.typography.headlineMedium,
        )
        MutedText(
            stringResource(
                when {
                    streak.isActiveToday -> R.string.streak_counted
                    streak.atRisk -> R.string.streak_at_risk
                    else -> R.string.streak_start
                },
            ),
        )
        if (streak.freezesAvailable > 0) {
            MutedText(pluralStringResource(R.plurals.streak_freezes, streak.freezesAvailable, streak.freezesAvailable))
        }
    }
}

@Composable
private fun HabitRow(habit: DailyHabit, onClick: () -> Unit) {
    val said = stringResource(if (habit.done) R.string.habit_done else R.string.habit_open)
    Column(Modifier.fillMaxWidth().clickable(onClick = onClick).semantics { stateDescription = said }) {
        HairRule()
        Row(
            Modifier.heightIn(min = 56.dp).padding(vertical = 10.dp),
            horizontalArrangement = Arrangement.spacedBy(14.dp),
            verticalAlignment = Alignment.CenterVertically,
        ) {
            Icon(
                painterResource(if (habit.done) R.drawable.ic_circle_check else R.drawable.ic_circle),
                null,
                Modifier.size(24.dp),
                tint = if (habit.done) MaterialTheme.ledger.teal else MaterialTheme.colorScheme.outline,
            )
            Column(Modifier.weight(1f), Arrangement.spacedBy(6.dp)) {
                Text(
                    when (habit.key) {
                        "calories" -> stringResource(R.string.calories)
                        "protein" -> stringResource(R.string.protein)
                        else -> mealName(habit.key)
                    },
                    style = MaterialTheme.typography.labelLarge,
                )
                val amount = habit.amount ?: 0.0
                val target = habit.target
                if (target != null) {
                    MutedText(
                        stringResource(if (habit.key == "protein") R.string.grams_of else R.string.kcal_of, figure(amount), figure(target)),
                    )
                    Bar(amount, target, MaterialTheme.ledger.teal)
                }
            }
            Icon(
                painterResource(R.drawable.ic_chevron_right),
                null,
                Modifier.size(20.dp),
                tint = MaterialTheme.colorScheme.onSurfaceVariant,
            )
        }
    }
}
