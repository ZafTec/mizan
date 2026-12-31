package com.zaftech.mizan.ui.achievements

import android.animation.ValueAnimator
import android.graphics.ColorMatrix
import android.graphics.ColorMatrixColorFilter
import android.graphics.drawable.AnimatedImageDrawable
import android.graphics.drawable.Drawable
import android.widget.ImageView
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.produceState
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.pluralStringResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.style.TextAlign
import androidx.compose.ui.unit.dp
import androidx.compose.ui.viewinterop.AndroidView
import com.zaftech.mizan.Badges
import com.zaftech.mizan.R
import com.zaftech.mizan.api.Achievement
import com.zaftech.mizan.api.ApiException
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.ui.LinkRow
import com.zaftech.mizan.ui.ListPage
import com.zaftech.mizan.ui.LoadingViewModel
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.dateText
import com.zaftech.mizan.ui.figure
import java.time.Instant
import java.time.ZoneId

/** The badge that a link names. */
class BadgeViewModel(private val api: MizanApi, private val slug: String) : LoadingViewModel<Achievement>() {
    override suspend fun load() = api.achievements().items.find { it.slug == slug } ?: throw ApiException(404, null, null)
}

/** One badge. An earned one folds itself out of a flat sheet when the page opens, and again when it is tapped. */
@Composable
fun BadgeScreen(badge: Achievement, badges: Badges, onBack: () -> Unit, onFold: () -> Unit) {
    ListPage(stringResource(R.string.badge), onBack) {
        item("badge") {
            Column(Modifier.fillMaxWidth(), horizontalAlignment = Alignment.CenterHorizontally) {
                LargeBadge(badge, badges)
                Text(
                    badge.name,
                    Modifier.padding(top = 12.dp).semantics { heading() },
                    style = MaterialTheme.typography.headlineMedium,
                    textAlign = TextAlign.Center,
                )
                badge.description?.let { Text(it, Modifier.padding(top = 4.dp), textAlign = TextAlign.Center) }
                val points = pluralStringResource(R.plurals.points, badge.points, figure(badge.points))
                val earned = badge.earnedAt?.let { dateText(Instant.parse(it).atZone(ZoneId.systemDefault()).toLocalDate(), "dMMMy") }
                MutedText(
                    if (earned != null) stringResource(R.string.earned_on, earned, points) else points,
                    Modifier.padding(top = 4.dp),
                )
                if (!badge.isEarned) Towards(badge, Modifier.padding(top = 20.dp))
            }
        }
        if (badge.hasFoldGuide) {
            item("fold") {
                Box(Modifier.padding(top = 24.dp)) {
                    if (badge.isEarned) {
                        LinkRow(stringResource(R.string.fold_it), stringResource(R.string.fold_it_detail), onFold)
                    } else {
                        MutedText(stringResource(R.string.fold_it_locked), Modifier.fillMaxWidth())
                    }
                }
            }
        }
    }
}

@Composable
private fun LargeBadge(badge: Achievement, badges: Badges) {
    val moves = badge.isEarned && ValueAnimator.areAnimatorsEnabled()
    val picture by produceState<Drawable?>(null, badge.iconUrl) {
        value = badges.large(badge, folding = moves)
        (value as? AnimatedImageDrawable)?.start()
    }
    val folding = picture as? AnimatedImageDrawable
    Box(
        Modifier.size(240.dp).then(
            if (folding == null) {
                Modifier
            } else {
                Modifier.clickable(onClickLabel = stringResource(R.string.fold_again), onClick = folding::start)
            },
        ),
    ) {
        AndroidView(
            { ImageView(it).apply { importantForAccessibility = ImageView.IMPORTANT_FOR_ACCESSIBILITY_NO } },
            Modifier.size(240.dp),
            update = { view ->
                view.setImageDrawable(picture)
                if (!badge.isEarned) {
                    view.colorFilter = ColorMatrixColorFilter(ColorMatrix().apply { setSaturation(0f) })
                    view.alpha = FAINT
                }
            },
        )
    }
}
