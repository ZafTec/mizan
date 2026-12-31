package com.zaftech.mizan.ui.coach

import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewModelScope
import com.zaftech.mizan.api.ApiException
import com.zaftech.mizan.api.ChangeSharing
import com.zaftech.mizan.api.Coach
import com.zaftech.mizan.api.CoachOnMizan
import com.zaftech.mizan.api.CoachRequest
import com.zaftech.mizan.api.Conversation
import com.zaftech.mizan.api.IdempotencyKey
import com.zaftech.mizan.api.Message
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.ui.LoadingViewModel
import kotlinx.coroutines.async
import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch
import java.io.IOException
import kotlin.time.Duration.Companion.seconds

data class Coaching(val coach: Coach?, val requests: List<CoachRequest>)

class CoachViewModel(private val api: MizanApi) : LoadingViewModel<Coaching>() {
    override suspend fun load(): Coaching = api.coaching()

    fun share(coach: Coach, change: ChangeSharing) = ask { api.changeSharing(coach.relationshipId, change) }

    fun end(coach: Coach) = ask { api.changeSharing(coach.relationshipId, ChangeSharing(end = true)) }

    /** The coach can end it too: when the API refuses, the page is out of date. */
    private fun ask(task: suspend () -> Unit) = change {
        try {
            task()
        } catch (e: ApiException) {
            reload()
            throw e
        }
    }
}

private suspend fun MizanApi.coaching(): Coaching = coroutineScope {
    val coach = async { coach() }
    val requests = async { coachRequests() }
    Coaching(coach.await(), requests.await())
}

/** The coaches on Mizan, and which of them the person has asked already. */
data class Coaches(val all: List<CoachOnMizan>, val coaching: Coaching)

class CoachesViewModel(private val api: MizanApi) : LoadingViewModel<Coaches>() {
    override suspend fun load(): Coaches = coroutineScope {
        val all = async { api.coaches() }
        val coaching = async { api.coaching() }
        Coaches(all.await(), coaching.await())
    }

    fun ask(coach: CoachOnMizan) = change { api.askCoach(coach.id) }
}

data class MessagesState(
    val conversation: String? = null,
    val messages: List<Message> = emptyList(),
    val hasOlder: Boolean = false,
    val loadingOlder: Boolean = false,
    val draft: String = "",
    val sending: Boolean = false,
    val error: IOException? = null,
) {
    val canSend: Boolean get() = conversation != null && !sending && draft.isNotBlank()

    /** With the newest [page], and the earlier messages that this phone has already. */
    fun showing(page: Conversation): MessagesState {
        // An answer that was asked for earlier and came later lacks the newest messages.
        val late = messages.isNotEmpty() && page.messages.none { it.id == messages.last().id } &&
            (page.messages.isEmpty() || messages.any { it.id == page.messages.last().id })
        if (late) return this
        val known = messages.indexOfFirst { it.id == page.messages.firstOrNull()?.id }
        val earlier = if (known > 0) messages.take(known) else emptyList()
        return copy(
            conversation = page.id,
            messages = earlier + page.messages,
            hasOlder = if (earlier.isEmpty()) page.hasOlder else hasOlder,
            error = null,
        )
    }
}

/** Finds who [person] in the address of a conversation is: the coach, or a client. */
class CorrespondentViewModel(private val api: MizanApi, private val person: String) : LoadingViewModel<Correspondent>() {
    override suspend fun load(): Correspondent {
        api.coach()?.takeIf { person == it.trainerSlug || person == it.trainerId }?.let {
            return Correspondent(it.relationshipId, it.trainerId, it.name, it.canMessage)
        }
        val client = api.clients().find { person == it.clientSlug || person == it.clientId } ?: throw ApiException(404, null, null)
        return Correspondent(client.relationshipId, client.clientId, client.name, client.canMessage)
    }
}

/** [onSeen] runs when the person has seen messages that were new. */
class MessagesViewModel(
    private val api: MizanApi,
    private val relationship: String,
    private val onSeen: () -> Unit,
) : ViewModel() {
    private val _state = MutableStateFlow(MessagesState())
    val state: StateFlow<MessagesState> = _state.asStateFlow()
    private val key = IdempotencyKey<String>()
    private var seen: String? = null

    /** Asks for new messages for as long as someone looks at them. */
    suspend fun watch() {
        while (true) {
            attempt {
                read()
                look()
            }
            delay(ASK_AGAIN_AFTER)
        }
    }

    fun refresh() {
        viewModelScope.launch { attempt { read() } }
    }

    fun write(text: String) = _state.update { it.copy(draft = text.take(LONGEST_MESSAGE)) }

    fun older() {
        val first = _state.value.messages.firstOrNull() ?: return
        if (_state.value.loadingOlder) return
        _state.update { it.copy(loadingOlder = true) }
        viewModelScope.launch {
            attempt {
                val page = api.conversation(relationship, before = first.id)
                _state.update { now ->
                    if (now.messages.firstOrNull()?.id != first.id) return@update now
                    now.copy(messages = page.messages + now.messages, hasOlder = page.hasOlder)
                }
            }
            _state.update { it.copy(loadingOlder = false) }
        }
    }

    /** The words stay in the field until Mizan has them. */
    fun send() {
        val now = _state.value
        val conversation = now.conversation
        if (!now.canSend || conversation == null) return
        val text = now.draft.trim()
        _state.update { it.copy(sending = true, error = null) }
        viewModelScope.launch {
            attempt {
                api.sendMessage(conversation, text, key.of(text))
                key.done()
                _state.update { if (it.draft.trim() == text) it.copy(draft = "") else it }
                read()
            }
            _state.update { it.copy(sending = false) }
        }
    }

    private suspend fun read() {
        val page = api.conversation(relationship)
        _state.update { it.showing(page) }
    }

    private suspend fun look() {
        val newest = _state.value.messages.lastOrNull()?.id
        try {
            api.lookAt(relationship)
        } catch (_: IOException) {
            // The next time says it again.
            return
        }
        if (newest != seen) onSeen()
        seen = newest
    }

    private suspend fun attempt(task: suspend () -> Unit) = try {
        task()
    } catch (e: IOException) {
        _state.update { it.copy(error = e) }
    }

    private companion object {
        val ASK_AGAIN_AFTER = 15.seconds
        const val LONGEST_MESSAGE = 5000
    }
}
