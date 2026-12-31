package com.zaftech.mizan.ui.achievements

import androidx.annotation.StringRes
import androidx.compose.foundation.Image
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.lazy.LazyListScope
import androidx.compose.foundation.lazy.items
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.produceState
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.ColorFilter
import androidx.compose.ui.graphics.ColorMatrix
import androidx.compose.ui.res.pluralStringResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.Dp
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.Badges
import com.zaftech.mizan.R
import com.zaftech.mizan.api.Achievement
import com.zaftech.mizan.api.AchievementPage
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
import com.zaftech.mizan.ui.theme.ledger
import com.zaftech.mizan.ui.workouts.Figure
import kotlinx.coroutines.async
import kotlinx.coroutines.coroutineScope

data class Achieved(val page: AchievementPage, val streak: Streak)

class AchievementsViewModel(private val api: MizanApi) : LoadingViewModel<Achieved>() {
    override suspend fun load(): Achieved = coroutineScope {
        val streak = async { api.streak() }
        Achieved(api.achievements(), streak.await())
    }
}

@Composable
fun AchievementsScreen(
    state: Loaded<Achieved>,
    badges: Badges,
    onBack: () -> Unit,
    onRefresh: () -> Unit,
    onBadge: (Achievement) -> Unit,
) {
    LoadedPage(stringResource(R.string.achievements), state, onBack, onRefresh) { (page, streak) ->
        item("level") { Level(page, badges) }
        item("figures") {
            Column(Modifier.padding(top = 16.dp)) {
                Figure(stringResource(R.string.badges_earned), stringResource(R.string.count_of, page.earnedCount, page.totalCount))
                Figure(stringResource(R.string.streak), pluralStringResource(R.plurals.days, streak.currentStreak, streak.currentStreak))
                Figure(stringResource(R.string.longest_streak), pluralStringResource(R.plurals.days, streak.longestStreak, streak.longestStreak))
            }
        }
        // Within a group the API's order holds.
        val (earned, open) = page.items.partition { it.isEarned }
        val (started, locked) = open.partition { it.progress > 0 }
        group(R.string.earned, earned, badges, onBadge)
        group(R.string.under_way, started, badges, onBadge)
        group(R.string.locked, locked, badges, onBadge)
    }
}

@Composable
private fun Level(page: AchievementPage, badges: Badges) {
    Row(horizontalArrangement = Arrangement.spacedBy(16.dp), verticalAlignment = Alignment.CenterVertically) {
        badges.ofLevel(page.levelName)?.let { BadgePicture(it, badges, 64.dp) }
        Column(Modifier.weight(1f)) {
            Text(page.levelName, style = MaterialTheme.typography.headlineMedium)
            MutedText(pluralStringResource(R.plurals.points, page.totalPoints, figure(page.totalPoints)))
            val next = page.nextLevelAt
            if (next != null) {
                Bar(
                    (page.totalPoints - page.levelFloor).toDouble(),
                    (next - page.levelFloor).toDouble(),
                    MaterialTheme.ledger.teal,
                    Modifier.padding(vertical = 6.dp),
                )
                MutedText(stringResource(R.string.points_to_level, figure(page.pointsToNextLevel ?: 0), page.nextLevelName.orEmpty()))
            } else {
                MutedText(stringResource(R.string.top_level))
            }
        }
    }
}

private fun LazyListScope.group(@StringRes title: Int, items: List<Achievement>, badges: Badges, onBadge: (Achievement) -> Unit) {
    if (items.isEmpty()) return
    item("group-$title") {
        SectionHeader(stringResource(title), Modifier.padding(top = 20.dp)) { MutedText(figure(items.size)) }
    }
    items(items, key = { it.id }) { BadgeRow(it, badges) { onBadge(it) } }
}

@Composable
private fun BadgeRow(badge: Achievement, badges: Badges, onClick: () -> Unit) {
    Column(Modifier.fillMaxWidth().clickable(onClick = onClick)) {
        HairRule()
        Row(
            Modifier.padding(vertical = 10.dp),
            horizontalArrangement = Arrangement.spacedBy(14.dp),
            verticalAlignment = Alignment.CenterVertically,
        ) {
            BadgePicture(badge.iconUrl, badges, 48.dp, badge.isEarned)
            Column(Modifier.weight(1f)) {
                Text(badge.name, style = MaterialTheme.typography.labelLarge)
                badge.description?.let { MutedText(it) }
                if (!badge.isEarned && badge.progress > 0) Towards(badge, Modifier.padding(top = 6.dp))
            }
        }
    }
}

/** How far the person is, as a bar and in figures. */
@Composable
internal fun Towards(badge: Achievement, modifier: Modifier = Modifier) {
    Row(modifier.fillMaxWidth(), Arrangement.spacedBy(12.dp), Alignment.CenterVertically) {
        Bar(badge.progress.toDouble(), badge.threshold.toDouble(), MaterialTheme.ledger.teal, Modifier.weight(1f))
        MutedText(stringResource(R.string.progress_of, figure(badge.progress), figure(badge.threshold)))
    }
}

/** Keeps its place while it loads. One that is not [earned] yet is grey and faint; the name beside it says which it is. */
@Composable
internal fun BadgePicture(address: String?, badges: Badges, size: Dp, earned: Boolean = true) {
    val picture by produceState(address?.let(badges::ready), address) { if (value == null && address != null) value = badges.small(address) }
    Box(Modifier.size(size)) {
        picture?.let {
            Image(it, null, Modifier.size(size), alpha = if (earned) 1f else FAINT, colorFilter = if (earned) null else Grey)
        }
    }
}

internal const val FAINT = 0.7f
private val Grey = ColorFilter.colorMatrix(ColorMatrix().apply { setToSaturation(0f) })
