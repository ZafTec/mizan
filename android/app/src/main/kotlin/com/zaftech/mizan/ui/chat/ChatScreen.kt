package com.zaftech.mizan.ui.chat

import android.content.ClipData
import android.net.Uri
import androidx.compose.animation.AnimatedContent
import androidx.compose.animation.core.LinearOutSlowInEasing
import androidx.compose.animation.core.tween
import androidx.compose.animation.fadeIn
import androidx.compose.animation.fadeOut
import androidx.compose.animation.scaleIn
import androidx.compose.animation.togetherWith
import androidx.compose.foundation.background
import androidx.compose.foundation.border
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Box
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.WindowInsets
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.offset
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.layout.safeDrawing
import androidx.compose.foundation.layout.size
import androidx.compose.foundation.layout.widthIn
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.LazyListScope
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.foundation.rememberScrollState
import androidx.compose.foundation.shape.CircleShape
import androidx.compose.foundation.verticalScroll
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.FilledIconButton
import androidx.compose.material3.Icon
import androidx.compose.material3.IconButton
import androidx.compose.material3.IconButtonDefaults
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Scaffold
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.rememberCoroutineScope
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.graphics.ImageBitmap
import androidx.compose.ui.platform.ClipEntry
import androidx.compose.ui.platform.LocalClipboard
import androidx.compose.ui.res.painterResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.semantics.stateDescription
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.api.AiConsent
import com.zaftech.mizan.api.AiPermission
import com.zaftech.mizan.api.AssistantUnavailableException
import com.zaftech.mizan.ui.ErrorNote
import com.zaftech.mizan.ui.IconAction
import com.zaftech.mizan.ui.LoadingRows
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.PhoneInputs
import com.zaftech.mizan.ui.PrimaryButton
import com.zaftech.mizan.ui.Rule
import com.zaftech.mizan.ui.ScreenPadding
import com.zaftech.mizan.ui.SecondaryButton
import com.zaftech.mizan.ui.SectionHeader
import com.zaftech.mizan.ui.errorText
import com.zaftech.mizan.ui.theme.ledger
import kotlinx.coroutines.delay
import kotlinx.coroutines.launch

/** Questions to the assistant, its answers, and what it did. */
@Composable
fun ChatScreen(state: ChatState, model: ChatViewModel, picture: () -> Uri, onBack: () -> Unit, onChats: () -> Unit) {
    state.report?.let { ReportDialog(it, model) }
    Scaffold(contentWindowInsets = WindowInsets.safeDrawing) { insets ->
        Column(Modifier.fillMaxSize().padding(insets), horizontalAlignment = Alignment.CenterHorizontally) {
            Row(Modifier.padding(horizontal = 8.dp), verticalAlignment = Alignment.CenterVertically) {
                IconAction(R.drawable.ic_chevron_left, stringResource(R.string.back), onBack)
                SectionHeader(stringResource(R.string.ask_mizan), Modifier.weight(1f)) {
                    IconAction(R.drawable.ic_messages_square, stringResource(R.string.chats), onChats)
                }
            }
            val consent = state.consent
            val body = Modifier.weight(1f).widthIn(max = 640.dp).fillMaxWidth()
            when {
                consent == null -> Column(body.padding(horizontal = ScreenPadding)) {
                    if (state.error == null) {
                        LoadingRows()
                    } else {
                        ErrorNote(state.error, onRetry = model::refresh)
                    }
                }
                state.asksPermission && !state.loading -> PermissionStep(state, model, body)
                else -> {
                    Transcript(state, consent, model, body)
                    Rule()
                    Column(Modifier.widthIn(max = 640.dp).padding(horizontal = ScreenPadding, vertical = 8.dp)) {
                        if (state.error != null) ErrorNote(state.error, text = chatError(state))
                        Composer(state, model, picture)
                    }
                }
            }
        }
    }
}

@Composable
private fun chatError(state: ChatState): String = when (val error = checkNotNull(state.error)) {
    is AssistantUnavailableException -> stringResource(R.string.chat_unavailable)
    else -> errorText(error)
}

@Composable
private fun PermissionStep(state: ChatState, model: ChatViewModel, modifier: Modifier) {
    var choice by remember { mutableStateOf(AiChoice()) }
    Column(modifier) {
        Column(Modifier.weight(1f).verticalScroll(rememberScrollState()).padding(horizontal = ScreenPadding, vertical = 8.dp)) {
            Text(
                stringResource(R.string.what_can_it_use),
                Modifier.semantics { heading() },
                style = MaterialTheme.typography.titleLarge,
            )
            MutedText(stringResource(R.string.only_what_you_switch_on), Modifier.padding(top = 4.dp))
            PermissionSwitches(choice) { choice = it }
        }
        Rule()
        Column(Modifier.padding(horizontal = ScreenPadding, vertical = 12.dp)) {
            state.error?.let { ErrorNote(it) }
            Row(horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                PrimaryButton(
                    stringResource(R.string.allow_and_start),
                    { model.start(choice) },
                    Modifier.weight(1f),
                    enabled = !state.savingConsent,
                )
                SecondaryButton(stringResource(R.string.not_now), model::notNow)
            }
        }
    }
}

@Composable
private fun Transcript(state: ChatState, consent: AiConsent, model: ChatViewModel, modifier: Modifier) {
    val list = rememberLazyListState()
    // An answer is read from its beginning. Earlier messages, added above, leave the place as it is.
    val newest = state.lines.lastOrNull()?.message?.id
    LaunchedEffect(newest, state.asked) {
        val above = (if (consent.allOff) 1 else 0) + (if (state.hasOlder) 1 else 0)
        val last = above + state.lines.size - (if (state.asked == null) 1 else 0)
        if (last >= above) list.scrollToItem(last)
    }
    LazyColumn(
        modifier,
        list,
        contentPadding = PaddingValues(horizontal = ScreenPadding, vertical = 12.dp),
        verticalArrangement = Arrangement.spacedBy(16.dp),
    ) {
        if (consent.allOff) {
            item("blind") {
                Column {
                    MutedText(stringResource(R.string.cannot_see_your_log))
                    SecondaryButton(
                        stringResource(R.string.allow_access),
                        { model.start(AiChoice()) },
                        Modifier.padding(top = 8.dp),
                        enabled = !state.savingConsent,
                    )
                }
            }
        }
        if (state.hasOlder) {
            item("older") {
                SecondaryButton(stringResource(R.string.show_earlier), model::older, Modifier.fillMaxWidth(), enabled = !state.loadingOlder)
            }
        }
        items(state.lines, key = { it.message.id }) { line ->
            if (line.message.fromUser) {
                Bubble(line.message.content) {
                    line.message.imageUrl?.let { Photo(Picture.Stored(it), model::picture) }
                }
            } else {
                Reply(line, consent, state, model)
            }
        }
        state.asked?.let { question ->
            item("asked") {
                Column(verticalArrangement = Arrangement.spacedBy(16.dp)) {
                    Bubble(question.text) { question.photo?.let { Photo(Picture.Attached(it), model::picture) } }
                    MutedText(
                        stringResource(R.string.assistant_writing),
                        Modifier.semantics { liveRegion = LiveRegionMode.Polite },
                    )
                }
            }
        }
        if (state.lines.isEmpty() && state.asked == null) {
            if (state.loading) item("loading") { LoadingRows() } else ideas(model)
        }
    }
}

private val Ideas = listOf(
    R.string.idea_macros to R.string.idea_macros_question,
    R.string.idea_week to R.string.idea_week_question,
    R.string.idea_snacks to R.string.idea_snacks_question,
    R.string.idea_workout to R.string.idea_workout_question,
)

private fun LazyListScope.ideas(model: ChatViewModel) {
    item("welcome") {
        Column {
            Text(
                stringResource(R.string.what_would_you_like),
                Modifier.semantics { heading() },
                style = MaterialTheme.typography.titleLarge,
            )
            MutedText(stringResource(R.string.ask_about), Modifier.padding(top = 4.dp))
        }
    }
    item("ideas") {
        Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
            MutedText(stringResource(R.string.try_asking))
            Ideas.forEach { (name, question) ->
                val words = stringResource(question)
                SecondaryButton(stringResource(name), { model.ask(Question(words)) }, Modifier.fillMaxWidth())
            }
        }
    }
}

/** What the person said. */
@Composable
private fun Bubble(text: String, picture: @Composable () -> Unit) {
    val you = stringResource(R.string.you)
    Column(
        Modifier.fillMaxWidth().padding(start = 48.dp),
        horizontalAlignment = Alignment.End,
        verticalArrangement = Arrangement.spacedBy(4.dp),
    ) {
        picture()
        if (text.isNotBlank()) {
            Text(
                text,
                Modifier.semantics { stateDescription = you }
                    .background(MaterialTheme.ledger.teal, MaterialTheme.shapes.small)
                    .padding(horizontal = 12.dp, vertical = 8.dp),
                color = MaterialTheme.colorScheme.background,
            )
        }
    }
}

@Composable
private fun Photo(picture: Picture, load: suspend (Picture) -> ImageBitmap) = LoadedPicture(
    picture,
    stringResource(R.string.photo_you_sent),
    stringResource(R.string.photo_failed),
    load,
    Modifier.heightIn(max = 200.dp),
)

@Composable
private fun Reply(line: ChatLine, consent: AiConsent, state: ChatState, model: ChatViewModel) {
    Column(verticalArrangement = Arrangement.spacedBy(12.dp)) {
        ReplyText(line.message.content)
        line.cards.forEach { CardView(it, model::picture) }
        line.performed.forEach { action ->
            val color = if (action.succeeded) MaterialTheme.colorScheme.onSurface else MaterialTheme.colorScheme.error
            Row(Modifier.semantics(mergeDescendants = true) {}, horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                Icon(
                    painterResource(if (action.succeeded) R.drawable.ic_check else R.drawable.ic_x),
                    stringResource(if (action.succeeded) R.string.done else R.string.not_done),
                    Modifier.size(20.dp),
                    tint = color,
                )
                Text(
                    if (action.succeeded) action.summary else action.error ?: action.summary,
                    color = color,
                    style = MaterialTheme.typography.bodyMedium,
                )
            }
        }
        if (line.needs.isNotEmpty()) Needs(line, consent, state, model)
        Row(verticalAlignment = Alignment.CenterVertically) {
            CopyAction(line.message.content)
            if (line.message.id in state.reported) {
                MutedText(stringResource(R.string.report_sent), Modifier.semantics { liveRegion = LiveRegionMode.Polite })
            } else {
                IconButton({ model.startReport(line.message.id) }, Modifier.offset(x = (-14).dp).size(48.dp)) {
                    Icon(
                        painterResource(R.drawable.ic_flag),
                        stringResource(R.string.report_answer),
                        Modifier.size(20.dp),
                        tint = MaterialTheme.colorScheme.onSurfaceVariant,
                    )
                }
            }
        }
    }
}

/** For an answer that is wrong, harmful or offensive. It says what is sent before anything is. */
@Composable
private fun ReportDialog(report: Report, model: ChatViewModel) {
    AlertDialog(
        onDismissRequest = model::dropReport,
        title = { Text(stringResource(R.string.report_answer), style = MaterialTheme.typography.titleLarge) },
        text = {
            Column(Modifier.verticalScroll(rememberScrollState()), verticalArrangement = Arrangement.spacedBy(12.dp)) {
                Text(stringResource(R.string.report_answer_what))
                OutlinedTextField(
                    report.reason,
                    { model.writeReport(it.take(LONGEST_REASON)) },
                    Modifier.fillMaxWidth(),
                    enabled = !report.busy,
                    label = { Text(stringResource(R.string.report_answer_why)) },
                    maxLines = 4,
                )
                report.error?.let { ErrorNote(it) }
            }
        },
        confirmButton = {
            TextButton(model::sendReport, enabled = !report.busy) {
                Text(stringResource(if (report.busy) R.string.sending_report else R.string.send_report))
            }
        },
        dismissButton = { TextButton(model::dropReport) { Text(stringResource(R.string.cancel)) } },
    )
}

private const val LONGEST_REASON = 500

/** Copies [text], and shows a tick for a moment once that is done. */
@Composable
private fun CopyAction(text: String) {
    val clipboard = LocalClipboard.current
    val scope = rememberCoroutineScope()
    val label = stringResource(R.string.ask_mizan)
    var copied by remember { mutableIntStateOf(0) }
    LaunchedEffect(copied) {
        if (copied > 0) {
            delay(COPIED_MS)
            copied = 0
        }
    }
    val swap = tween<Float>(180, easing = LinearOutSlowInEasing)
    IconButton(
        {
            scope.launch {
                clipboard.setClipEntry(ClipEntry(ClipData.newPlainText(label, text)))
                copied++
            }
        },
        // Its drawing lines up with the reply's text.
        Modifier.offset(x = (-14).dp).size(48.dp),
    ) {
        AnimatedContent(
            copied > 0,
            transitionSpec = { fadeIn(swap) + scaleIn(swap, 0.95f) togetherWith fadeOut(swap) },
            label = "copy",
        ) { done ->
            Icon(
                painterResource(if (done) R.drawable.ic_check else R.drawable.ic_copy),
                stringResource(if (done) R.string.copied else R.string.copy),
                Modifier.size(20.dp).semantics { if (done) liveRegion = LiveRegionMode.Polite },
                tint = if (done) MaterialTheme.ledger.teal else MaterialTheme.colorScheme.onSurfaceVariant,
            )
        }
    }
}

private const val COPIED_MS = 2_000L

/** Permissions that the answer went without, each with a button that gives just that one. */
@Composable
private fun Needs(line: ChatLine, consent: AiConsent, state: ChatState, model: ChatViewModel) {
    Column(
        Modifier.fillMaxWidth().border(1.dp, MaterialTheme.colorScheme.outline, MaterialTheme.shapes.small).padding(12.dp),
        verticalArrangement = Arrangement.spacedBy(8.dp),
    ) {
        Text(stringResource(R.string.permission_needed), style = MaterialTheme.typography.labelLarge)
        line.needs.distinct().forEach { need ->
            val (missing, allow) = need.words()
            Text(stringResource(missing), style = MaterialTheme.typography.bodyMedium)
            if (consent.allows(need)) {
                MutedText(stringResource(R.string.allowed))
            } else {
                PrimaryButton(stringResource(allow), { model.allow(need) }, enabled = !state.savingConsent)
            }
        }
        if (line.needs.all { consent.allows(it) }) {
            MutedText(stringResource(R.string.send_it_again))
            SecondaryButton(stringResource(R.string.send_again), { model.askAgain(line) }, enabled = state.asked == null)
        } else {
            MutedText(stringResource(R.string.turn_on_just_this))
        }
    }
}

/** What is missing, and the button that allows it. */
private fun AiPermission.words(): Pair<Int, Int> = when (axis to isWrite) {
    "nutrition" to false -> R.string.cannot_see_meals to R.string.allow_meals
    "training" to false -> R.string.cannot_see_workouts to R.string.allow_workouts
    "body" to false -> R.string.cannot_see_body to R.string.allow_body
    "nutrition" to true -> R.string.cannot_log_meals to R.string.allow_logging_meals
    "training" to true -> R.string.cannot_log_workouts to R.string.allow_logging_workouts
    else -> R.string.cannot_log_body to R.string.allow_logging_body
}

@Composable
private fun Composer(state: ChatState, model: ChatViewModel, picture: () -> Uri) {
    val send = stringResource(R.string.send)
    state.draft.photo?.let { photo ->
        Row(verticalAlignment = Alignment.CenterVertically, horizontalArrangement = Arrangement.spacedBy(8.dp)) {
            LoadedPicture(
                Picture.Attached(photo),
                stringResource(R.string.photo_to_send),
                stringResource(R.string.error_photo),
                model::picture,
                Modifier.size(48.dp),
            )
            IconAction(R.drawable.ic_x, stringResource(R.string.remove_photo), model::detach)
        }
    }
    Row(verticalAlignment = Alignment.Bottom, horizontalArrangement = Arrangement.spacedBy(8.dp)) {
        OutlinedTextField(
            state.draft.text,
            model::write,
            Modifier.weight(1f),
            placeholder = { Text(stringResource(R.string.ask_a_question)) },
            maxLines = 5,
        )
        Box(Modifier.heightIn(min = 56.dp), contentAlignment = Alignment.Center) {
            FilledIconButton(
                model::send,
                Modifier.size(48.dp),
                enabled = !state.draft.isEmpty && state.asked == null && !state.loading,
                shape = CircleShape,
                colors = IconButtonDefaults.filledIconButtonColors(
                    containerColor = MaterialTheme.ledger.teal,
                    contentColor = MaterialTheme.colorScheme.background,
                ),
            ) { Icon(painterResource(R.drawable.ic_arrow_up), send, Modifier.size(24.dp)) }
        }
    }
    PhoneInputs(
        stringResource(R.string.ask_a_question),
        onHeard = { heard -> model.write(listOf(state.draft.text, heard).filter { it.isNotBlank() }.joinToString(" ")) },
        onPhoto = { model.attach(it.toString()) },
        picture = picture,
    )
}
