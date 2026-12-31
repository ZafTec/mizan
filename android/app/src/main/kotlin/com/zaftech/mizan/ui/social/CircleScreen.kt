package com.zaftech.mizan.ui.social

import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.items
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.pluralStringResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import com.zaftech.mizan.R
import com.zaftech.mizan.api.Post
import com.zaftech.mizan.ui.HairRule
import com.zaftech.mizan.ui.IconAction
import com.zaftech.mizan.ui.LinkRow
import com.zaftech.mizan.ui.Loaded
import com.zaftech.mizan.ui.LoadedPage
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.PrimaryButton
import com.zaftech.mizan.ui.SecondaryButton

/** What the people whom the person follows shared, and what the person did. */
@Composable
fun CircleScreen(
    state: Loaded<Circle>,
    model: CircleViewModel,
    onJoin: () -> Unit,
    onPeople: () -> Unit,
    onPost: (Post) -> Unit,
    onBack: () -> Unit,
) {
    var asking by remember { mutableStateOf<PostQuestion?>(null) }
    val reported by model.reported.collectAsStateWithLifecycle()
    LoadedPage(
        stringResource(R.string.training_circle),
        state,
        onBack,
        model::refresh,
        bottom = if (state.value == null || state.value.profile != null) {
            null
        } else {
            { PrimaryButton(stringResource(R.string.create_social_profile), onJoin, Modifier.fillMaxWidth()) }
        },
        trailing = { circle ->
            if (circle.profile != null) IconAction(R.drawable.ic_users, stringResource(R.string.profile_and_followers), onPeople)
        },
        notice = if (reported) stringResource(R.string.report_sent) else null,
    ) { circle ->
        if (circle.profile == null) {
            item("none") { MutedText(stringResource(R.string.no_social_profile), Modifier.padding(vertical = 12.dp)) }
            return@LoadedPage
        }
        val viewer = circle.profile.userId
        if (circle.requests > 0) {
            item("requests") { LinkRow(pluralStringResource(R.plurals.follow_requests, circle.requests, circle.requests), "", onPeople) }
        }
        if (circle.posts.isEmpty()) {
            item("empty") { MutedText(stringResource(R.string.no_posts), Modifier.padding(vertical = 12.dp)) }
        }
        items(circle.posts, key = Post::id) { post ->
            HairRule()
            PostCard(post, viewer, { model.react(post, it, viewer) }, { asking = it }, onOpen = { onPost(post) })
        }
        if (circle.hasOlder) {
            item("older") {
                HairRule()
                SecondaryButton(stringResource(R.string.older_posts), model::older, Modifier.padding(top = 12.dp), enabled = !state.loading)
            }
        }
    }
    asking?.let { question -> Question(question, model, onDeleteComment = {}) { asking = null } }
}
