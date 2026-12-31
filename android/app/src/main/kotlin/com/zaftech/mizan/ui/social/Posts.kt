package com.zaftech.mizan.ui.social

import androidx.compose.foundation.background
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.DropdownMenu
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.pluralStringResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.clearAndSetSemantics
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.api.Comment
import com.zaftech.mizan.api.Post
import com.zaftech.mizan.api.Reported
import com.zaftech.mizan.api.SharedExercise
import com.zaftech.mizan.api.SharedWorkout
import com.zaftech.mizan.ui.Chips
import com.zaftech.mizan.ui.IconAction
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.Options
import com.zaftech.mizan.ui.RemoveDialog
import com.zaftech.mizan.ui.atEdge
import com.zaftech.mizan.ui.atStart
import com.zaftech.mizan.ui.dayName
import com.zaftech.mizan.ui.figure
import com.zaftech.mizan.ui.measured
import com.zaftech.mizan.ui.settings.dayOf
import com.zaftech.mizan.ui.timeText
import com.zaftech.mizan.ui.workouts.exercisesText
import com.zaftech.mizan.ui.workouts.setsText
import java.time.Instant
import java.time.LocalDate
import java.time.ZoneId

/** Those that the API takes, in the order of the website. */
private val EMOJIS = listOf("👍", "❤️", "💪", "🔥", "👏", "🎉", "🏆")
private const val EMOJIS_IN_ROW = 4
private const val LONGEST_REASON = 500

/** What the page asks before it does it. */
sealed interface PostQuestion {
    data class DeletePost(val post: Post) : PostQuestion
    data class DeleteComment(val comment: Comment) : PostQuestion
    data class Report(val type: Reported, val id: String, val name: String) : PostQuestion
}

/** What somebody shared. [onOpen] leads to its comments, where they do not show already. */
@Composable
fun PostCard(post: Post, viewer: String, onReact: (String) -> Unit, onAsk: (PostQuestion) -> Unit, onOpen: (() -> Unit)? = null) =
    Column(Modifier.fillMaxWidth().padding(vertical = 12.dp), verticalArrangement = Arrangement.spacedBy(8.dp)) {
        Row(horizontalArrangement = Arrangement.spacedBy(12.dp), verticalAlignment = Alignment.CenterVertically) {
            Initial(post.displayName)
            Column(Modifier.weight(1f)) {
                Text(post.displayName, style = MaterialTheme.typography.labelLarge)
                MutedText(whenText(post.createdAt))
            }
            Options(post.displayName, Modifier.atEdge()) { option ->
                if (post.userId == viewer) {
                    option(R.string.delete_post) { onAsk(PostQuestion.DeletePost(post)) }
                } else {
                    option(R.string.report_post) { onAsk(PostQuestion.Report(Reported.FeedItem, post.id, post.displayName)) }
                }
            }
        }
        Column(
            if (onOpen == null) Modifier else Modifier.fillMaxWidth().clickable(onClick = onOpen),
            verticalArrangement = Arrangement.spacedBy(8.dp),
        ) {
            post.caption?.ifBlank { null }?.let { Text(it, style = MaterialTheme.typography.bodyLarge) }
            if (post.workout != null) Training(post.workout) else Text(whatText(post.type), style = MaterialTheme.typography.titleMedium)
        }
        Row(verticalAlignment = Alignment.CenterVertically) {
            Reactions(post, viewer, onReact, Modifier.weight(1f))
            if (onOpen != null) {
                val count = post.comments.size
                TextButton(onOpen) {
                    Text(if (count == 0) stringResource(R.string.comment) else pluralStringResource(R.plurals.comments, count, count))
                }
            }
        }
    }

@Composable
private fun Training(workout: SharedWorkout) = Column {
    Text(workout.name, style = MaterialTheme.typography.titleMedium)
    MutedText(
        listOfNotNull(
            exercisesText(workout.exercises.size),
            workout.durationMinutes?.takeIf { it > 0 }?.let { stringResource(R.string.minutes, it) },
            workout.totalVolumeKg.takeIf { it > 0 }?.let { stringResource(R.string.kg, figure(it)) },
        ).joinToString(" · "),
        Modifier.padding(bottom = 4.dp),
    )
    workout.exercises.forEach { exercise ->
        Row(Modifier.fillMaxWidth().padding(vertical = 2.dp), horizontalArrangement = Arrangement.spacedBy(12.dp)) {
            Text(exercise.name, Modifier.weight(1f), style = MaterialTheme.typography.bodyMedium)
            MutedText(bestText(exercise))
        }
    }
}

/** "3 sets · 60 kg", or the most repetitions where there was no weight. */
@Composable
private fun bestText(exercise: SharedExercise): String = listOfNotNull(
    setsText(exercise.sets),
    when {
        exercise.topWeightKg > 0 -> stringResource(R.string.kg, measured(exercise.topWeightKg))
        exercise.topReps > 0 -> pluralStringResource(R.plurals.reps, exercise.topReps, exercise.topReps)
        else -> null
    },
).joinToString(" · ")

@Composable
private fun Reactions(post: Post, viewer: String, onReact: (String) -> Unit, modifier: Modifier) =
    Row(modifier, verticalAlignment = Alignment.CenterVertically) {
        var choosing by remember { mutableStateOf(false) }
        Box {
            IconAction(R.drawable.ic_smile_plus, stringResource(R.string.react_to, post.displayName), { choosing = true }, Modifier.atStart())
            DropdownMenu(choosing, { choosing = false }) {
                EMOJIS.chunked(EMOJIS_IN_ROW).forEach { row ->
                    Row(Modifier.padding(horizontal = 8.dp)) {
                        row.forEach { emoji ->
                            TextButton({
                                choosing = false
                                onReact(emoji)
                            }) { Text(emoji, style = MaterialTheme.typography.titleLarge) }
                        }
                    }
                }
            }
        }
        val given = post.reactions.groupBy { it.emoji }
        Chips(
            EMOJIS.filter { it in given },
            { emoji -> given.getValue(emoji).any { it.userId == viewer } },
            { emoji -> stringResource(R.string.reaction_count, emoji, given.getValue(emoji).size) },
            onReact,
        )
    }

@Composable
internal fun Initial(name: String) = Box(
    Modifier.size(40.dp).background(MaterialTheme.colorScheme.surfaceVariant, CircleShape).clearAndSetSemantics { },
    contentAlignment = Alignment.Center,
) {
    Text(name.trim().take(1).uppercase(), color = MaterialTheme.colorScheme.onSurfaceVariant, style = MaterialTheme.typography.labelLarge)
}

/** "Today · 18:20", and only the day once it is past. */
@Composable
internal fun whenText(time: String): String {
    val day = dayOf(time)
    val today = LocalDate.now()
    val name = dayName(day, today)
    if (day != today) return name
    return listOf(name, timeText(Instant.parse(time).atZone(ZoneId.systemDefault()).toLocalTime())).joinToString(" · ")
}

@Composable
private fun whatText(type: String): String = stringResource(
    when (type) {
        "AchievementUnlocked" -> R.string.shared_achievement
        "StreakMilestone" -> R.string.shared_streak
        "TemplateShared" -> R.string.shared_template
        else -> R.string.shared_workout
    },
)

@Composable
fun Question(question: PostQuestion, model: PostsViewModel<*>, onDeleteComment: (Comment) -> Unit, onDone: () -> Unit) = when (question) {
    is PostQuestion.DeletePost -> RemoveDialog(
        stringResource(R.string.delete_post_title),
        stringResource(R.string.delete_post_body),
        onConfirm = {
            onDone()
            model.delete(question.post)
        },
        onDismiss = onDone,
        confirm = stringResource(R.string.delete),
    )
    is PostQuestion.DeleteComment -> RemoveDialog(
        stringResource(R.string.delete_comment_title),
        question.comment.body,
        onConfirm = {
            onDone()
            onDeleteComment(question.comment)
        },
        onDismiss = onDone,
        confirm = stringResource(R.string.delete),
    )
    is PostQuestion.Report -> ReportDialog(question.name, onDone) { reason ->
        onDone()
        model.report(question.type, question.id, reason)
    }
}

@Composable
private fun ReportDialog(name: String, onDismiss: () -> Unit, onReport: (String) -> Unit) {
    var reason by rememberSaveable { mutableStateOf("") }
    AlertDialog(
        onDismissRequest = onDismiss,
        title = { Text(stringResource(R.string.report_title, name), style = MaterialTheme.typography.titleLarge) },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                Text(stringResource(R.string.report_body))
                OutlinedTextField(reason, { reason = it.take(LONGEST_REASON) }, label = { Text(stringResource(R.string.report_reason)) }, maxLines = 4)
            }
        },
        confirmButton = { TextButton({ onReport(reason.trim()) }, enabled = reason.isNotBlank()) { Text(stringResource(R.string.report)) } },
        dismissButton = { TextButton(onDismiss) { Text(stringResource(R.string.cancel)) } },
        shape = MaterialTheme.shapes.small,
    )
}
