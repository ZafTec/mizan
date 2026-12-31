package com.zaftech.mizan.ui.social

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.imePadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import com.zaftech.mizan.R
import com.zaftech.mizan.api.Comment
import com.zaftech.mizan.api.Reported
import com.zaftech.mizan.ui.HairRule
import com.zaftech.mizan.ui.Loaded
import com.zaftech.mizan.ui.LoadedPage
import com.zaftech.mizan.ui.MessageField
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.Options
import com.zaftech.mizan.ui.atEdge

/** One post, what others said about it, and a field to say something too. */
@Composable
fun PostScreen(state: Loaded<PostPage>, model: PostViewModel, onBack: () -> Unit) {
    var asking by remember { mutableStateOf<PostQuestion?>(null) }
    val draft by model.draft.collectAsStateWithLifecycle()
    val reported by model.reported.collectAsStateWithLifecycle()
    val list = rememberLazyListState()
    val page = state.value
    val own = page?.post?.comments?.count { it.userId == page.viewer }
    var ownBefore by remember { mutableIntStateOf(Int.MAX_VALUE) }
    LaunchedEffect(own) {
        // The person sees the comment that they just wrote.
        if (own != null && own > ownBefore) list.animateScrollToItem(list.layoutInfo.totalItemsCount - 1)
        ownBefore = own ?: Int.MAX_VALUE
    }
    LoadedPage(
        stringResource(R.string.post),
        state,
        onBack,
        model::refresh,
        Modifier.imePadding(),
        bottom = page?.post?.let {
            { MessageField(draft, model::write, stringResource(R.string.write_comment), draft.isNotBlank() && !state.loading, model::send) }
        },
        notice = if (reported) stringResource(R.string.report_sent) else null,
        list = list,
    ) { shown ->
        val post = shown.post
        if (post == null) {
            item("gone") { MutedText(stringResource(R.string.post_gone), Modifier.padding(vertical = 12.dp)) }
            return@LoadedPage
        }
        item("post") { PostCard(post, shown.viewer, { model.react(post, it, shown.viewer) }, { asking = it }) }
        if (post.comments.isEmpty()) item("none") { MutedText(stringResource(R.string.no_comments)) }
        items(post.comments, key = Comment::id) { comment -> Said(comment, yours = comment.userId == shown.viewer) { asking = it } }
    }
    asking?.let { question -> Question(question, model, model::delete) { asking = null } }
}

@Composable
private fun Said(comment: Comment, yours: Boolean, onAsk: (PostQuestion) -> Unit) = Column {
    HairRule()
    Row(Modifier.fillMaxWidth().padding(vertical = 8.dp), Arrangement.spacedBy(12.dp), Alignment.Top) {
        Column(Modifier.weight(1f)) {
            Text(comment.displayName, style = MaterialTheme.typography.labelLarge)
            Text(comment.body, style = MaterialTheme.typography.bodyLarge)
            MutedText(whenText(comment.createdAt))
        }
        Options(comment.displayName, Modifier.atEdge()) { option ->
            if (yours) {
                option(R.string.delete_comment) { onAsk(PostQuestion.DeleteComment(comment)) }
            } else {
                option(R.string.report_comment) { onAsk(PostQuestion.Report(Reported.FeedComment, comment.id, comment.displayName)) }
            }
        }
    }
}
