package com.zaftech.mizan.ui.coach

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.imePadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.itemsIndexed
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.compose.LocalLifecycleOwner
import androidx.lifecycle.repeatOnLifecycle
import com.zaftech.mizan.R
import com.zaftech.mizan.api.Message
import com.zaftech.mizan.ui.BarPage
import com.zaftech.mizan.ui.Bubble
import com.zaftech.mizan.ui.ErrorNote
import com.zaftech.mizan.ui.LoadingRows
import com.zaftech.mizan.ui.MessageField
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.ScreenPadding
import com.zaftech.mizan.ui.SecondaryButton
import com.zaftech.mizan.ui.dayName
import com.zaftech.mizan.ui.pageWidth
import com.zaftech.mizan.ui.settings.dayOf
import com.zaftech.mizan.ui.timeText
import kotlinx.serialization.Serializable
import java.time.Instant
import java.time.LocalDate
import java.time.ZoneId

/** Who the messages are with. */
@Serializable
data class Correspondent(val relationship: String, val userId: String, val name: String, val canMessage: Boolean)

/** The messages between a coach and a client. */
@Composable
fun MessagesScreen(state: MessagesState, model: MessagesViewModel, other: Correspondent, onBack: () -> Unit) {
    val owner = LocalLifecycleOwner.current
    LaunchedEffect(model, owner) { owner.repeatOnLifecycle(Lifecycle.State.RESUMED) { model.watch() } }
    BarPage(
        other.name,
        onBack,
        Modifier.imePadding(),
        bottom = {
            state.error?.let { ErrorNote(it, onRetry = if (state.conversation == null) model::refresh else null) }
            if (other.canMessage) {
                MessageField(state.draft, model::write, stringResource(R.string.write_message), state.canSend, model::send)
            } else {
                MutedText(stringResource(R.string.messages_off))
            }
        },
    ) { insets -> Talk(state, other, model::older, Modifier.fillMaxSize().padding(insets).pageWidth()) }
}

/** From the newest up, so that the keyboard and earlier messages leave the place as it is. */
@Composable
private fun Talk(state: MessagesState, other: Correspondent, onOlder: () -> Unit, modifier: Modifier) {
    val list = rememberLazyListState()
    val messages = state.messages.asReversed()
    val newest = messages.firstOrNull()
    LaunchedEffect(newest?.id) {
        // Someone who reads what was said earlier is not taken away from it.
        if (newest != null && (newest.senderId != other.userId || list.firstVisibleItemIndex <= 1)) list.scrollToItem(0)
    }
    LazyColumn(
        modifier,
        list,
        reverseLayout = true,
        contentPadding = PaddingValues(horizontal = ScreenPadding, vertical = 12.dp),
        verticalArrangement = Arrangement.spacedBy(8.dp, Alignment.Bottom),
    ) {
        itemsIndexed(messages, key = { _, message -> message.id }) { index, message ->
            Said(message, previous = messages.getOrNull(index + 1), next = messages.getOrNull(index - 1), other)
        }
        item("start") {
            when {
                state.hasOlder ->
                    SecondaryButton(stringResource(R.string.show_earlier), onOlder, Modifier.fillMaxWidth(), enabled = !state.loadingOlder)
                state.conversation == null -> if (state.error == null) LoadingRows()
                messages.isEmpty() -> MutedText(stringResource(R.string.no_messages))
            }
        }
    }
}

/** A message, under its day when it is the first of it. The last of several in a row says when. */
@Composable
private fun Said(message: Message, previous: Message?, next: Message?, other: Correspondent) {
    val day = dayOf(message.sentAt)
    val theirs = message.senderId == other.userId
    Column(
        Modifier.fillMaxWidth(),
        horizontalAlignment = if (theirs) Alignment.Start else Alignment.End,
        verticalArrangement = Arrangement.spacedBy(4.dp),
    ) {
        if (previous == null || dayOf(previous.sentAt) != day) {
            MutedText(dayName(day, LocalDate.now()), Modifier.align(Alignment.CenterHorizontally).padding(vertical = 8.dp))
        }
        Bubble(message.content, from = other.name.takeIf { theirs })
        if (next == null || next.senderId != message.senderId || dayOf(next.sentAt) != day) {
            MutedText(timeText(Instant.parse(message.sentAt).atZone(ZoneId.systemDefault()).toLocalTime()))
        }
    }
}
