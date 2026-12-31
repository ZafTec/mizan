package com.zaftech.mizan.ui.chat

import android.graphics.BitmapFactory
import android.util.Log
import android.util.LruCache
import androidx.compose.ui.graphics.ImageBitmap
import androidx.compose.ui.graphics.asImageBitmap
import androidx.lifecycle.SavedStateHandle
import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewModelScope
import com.zaftech.mizan.PhotoException
import com.zaftech.mizan.Photos
import com.zaftech.mizan.api.AiConsent
import com.zaftech.mizan.api.AiPermission
import com.zaftech.mizan.api.ApiException
import com.zaftech.mizan.api.AssistantUnavailableException
import com.zaftech.mizan.api.ChatCard
import com.zaftech.mizan.api.ChatMessage
import com.zaftech.mizan.api.ChatThreadPage
import com.zaftech.mizan.api.ChatTurn
import com.zaftech.mizan.api.IdempotencyKey
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.api.PerformedAction
import com.zaftech.mizan.api.askAssistant
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import java.io.IOException
import java.time.ZoneId

/** Which conversation the chat opens with. */
sealed interface Opening {
    /** The one that goes on, or a new one when the last is long past. */
    data object Current : Opening
    data object New : Opening
    data class Thread(val id: String) : Opening

    /** The guided setup, which goes on where it stopped. */
    data object Setup : Opening
}

data class ChatLine(
    val message: ChatMessage,
    /** What came with a reply when it was given. Mizan keeps only the words. */
    val performed: List<PerformedAction> = emptyList(),
    val cards: List<ChatCard> = emptyList(),
    val needs: List<AiPermission> = emptyList(),
)

data class Question(val text: String, val photo: String? = null) {
    val isEmpty: Boolean get() = text.isBlank() && photo == null
}

/** A report about one answer, while the person writes and sends it. */
data class Report(val answer: String, val reason: String = "", val busy: Boolean = false, val error: IOException? = null)

data class ChatState(
    /** The guided setup: the assistant asks, and records the answers. */
    val setup: Boolean = false,
    /** Null until the first answer. */
    val consent: AiConsent? = null,
    val threadId: String? = null,
    val lines: List<ChatLine> = emptyList(),
    val hasOlder: Boolean = false,
    val loading: Boolean = true,
    val loadingOlder: Boolean = false,
    val draft: Question = Question(""),
    /** The question that waits for its answer. */
    val asked: Question? = null,
    /** The person chose to go on without allowing anything. */
    val notNow: Boolean = false,
    val savingConsent: Boolean = false,
    val report: Report? = null,
    /** The answers that were reported here. */
    val reported: Set<String> = emptySet(),
    val error: IOException? = null,
) {
    /** It may not do what this conversation is for: see something, or in the setup record something. */
    val isPowerless: Boolean get() = consent != null && if (setup) !consent.allows(Recording) else consent.allOff

    /** Asked before the first question. Who chatted before without allowing anything has already said no. */
    val asksPermission: Boolean get() = isPowerless && !notNow && lines.isEmpty() && asked == null

    /** What to offer to a person who turns this on. Their earlier choices stay. */
    val offer: AiChoice
        get() = consent?.takeIf { setup && it.enabled }?.let { AiChoice.of(it).copy(act = true) } ?: AiChoice()

    private companion object {
        val Recording = AiPermission("nutrition", "write")
    }
}

/** A picture in the conversation. */
sealed interface Picture {
    /** A photo that Mizan stored. */
    data class Stored(val address: String) : Picture

    /** A photo on this phone that is not sent yet. */
    data class Attached(val address: String) : Picture
    data class Week(val end: String) : Picture
}

class ChatViewModel(
    private val api: MizanApi,
    private val photos: Photos,
    private val opening: Opening,
    private val handle: SavedStateHandle,
) : ViewModel() {
    private val _state = MutableStateFlow(
        ChatState(setup = opening == Opening.Setup, threadId = handle[THREAD], draft = Question(handle.get<String>(WORDS).orEmpty(), handle[PHOTO])),
    )
    val state: StateFlow<ChatState> = _state.asStateFlow()

    private val key = IdempotencyKey<Pair<String?, Question>>()
    private val pictures = LruCache<Picture, ImageBitmap>(PICTURES_KEPT)
    private var loading: Job? = null
    private var asking: Job? = null

    /** Whether [opening] was looked up. After that the conversation is what the person made of it. */
    private var opened = false

    /** Permissions may have changed on another screen, and the conversation on another device. */
    fun refresh() {
        if (loading?.isActive == true || asking?.isActive == true) return
        _state.update { it.copy(loading = true, error = null) }
        loading = attempt {
            if (!opened) fillInTimeZone()
            val consent = api.consent()
            _state.update { it.copy(consent = consent) }
            if (!opened && _state.value.threadId == null) {
                val thread = when (opening) {
                    Opening.Current -> api.currentConversation().threadId
                    Opening.New -> null
                    is Opening.Thread -> opening.id
                    Opening.Setup -> api.setupConversation()
                }
                goOnWith(thread)
            }
            opened = true
            _state.value.threadId?.let { show(it) }
        }
        loading?.invokeOnCompletion { _state.update { it.copy(loading = false) } }
    }

    /** "Today" means the same day to the assistant as to the phone. Chatting goes on when this fails. */
    private suspend fun fillInTimeZone() {
        try {
            api.fillInTimeZone(ZoneId.systemDefault().id)
        } catch (e: IOException) {
            Log.w("Mizan", "The time zone was not saved: ${e.javaClass.simpleName}")
        }
    }

    fun older() {
        val state = _state.value
        val thread = state.threadId ?: return
        val first = state.lines.firstOrNull() ?: return
        if (state.loadingOlder) return
        _state.update { it.copy(loadingOlder = true, error = null) }
        attempt {
            val page = api.chatThread(thread, before = first.message.id)
            _state.update { now ->
                if (now.lines.firstOrNull()?.message?.id != first.message.id) return@update now
                now.copy(lines = page.messages.map { ChatLine(it) } + now.lines, hasOlder = page.hasOlder)
            }
        }.invokeOnCompletion { _state.update { it.copy(loadingOlder = false) } }
    }

    fun write(text: String) = draft { it.copy(text = text) }

    fun attach(photo: String) {
        // The camera leaves every picture at the same address.
        pictures.remove(Picture.Attached(photo))
        key.done()
        draft { it.copy(photo = photo) }
    }

    fun detach() = draft { it.copy(photo = null) }

    fun send() = ask(_state.value.draft)

    fun ask(question: Question) {
        if (question.isEmpty || loading?.isActive == true || asking?.isActive == true) return
        if (question == _state.value.draft) draft { Question("") }
        _state.update { it.copy(asked = question, error = null) }
        asking = viewModelScope.launch {
            try {
                val turn = answer(question)
                key.done()
                goOnWith(turn.threadId)
                _state.update { it.copy(lines = it.lines + turn.lines(), asked = null) }
            } catch (e: IOException) {
                if (e.isFinal) key.done()
                giveBack(question)
                _state.update { it.copy(asked = null, error = e) }
            }
        }
    }

    /** Asks again what led to [reply], now that it may do more. */
    fun askAgain(reply: ChatLine) {
        val lines = _state.value.lines
        val question = lines.take(lines.indexOf(reply)).lastOrNull { it.message.fromUser } ?: return
        ask(Question(question.message.content))
    }

    fun startReport(answer: String) = _state.update { it.copy(report = Report(answer)) }

    fun writeReport(reason: String) = _state.update { it.copy(report = it.report?.copy(reason = reason)) }

    fun dropReport() = _state.update { it.copy(report = null) }

    fun sendReport() {
        val report = _state.value.report ?: return
        if (report.busy) return
        val sending = report.copy(busy = true, error = null)
        _state.update { it.copy(report = sending) }
        viewModelScope.launch {
            try {
                api.reportAnswer(report.answer, report.reason.trim().ifEmpty { null })
                // The person may have closed this report meanwhile, and opened another.
                _state.update { it.copy(report = it.report.takeIf { now -> now != sending }, reported = it.reported + report.answer) }
            } catch (e: IOException) {
                _state.update { if (it.report == sending) it.copy(report = report.copy(error = e)) else it }
            }
        }
    }

    fun allow(need: AiPermission) = saveConsent { it.allowing(need) }

    fun start(choice: AiChoice) = saveConsent { choice.over(it) }

    fun notNow() = _state.update { it.copy(notNow = true) }

    fun choosePermissions() = _state.update { it.copy(notNow = false) }

    suspend fun picture(picture: Picture): ImageBitmap = pictures[picture] ?: run {
        val bytes = when (picture) {
            is Picture.Stored -> api.storedPhoto(picture.address)
            is Picture.Attached -> photos.read(picture.address)
            is Picture.Week -> api.weekReport(picture.end)
        }
        val drawn = withContext(Dispatchers.Default) { BitmapFactory.decodeByteArray(bytes, 0, bytes.size) }
            ?: throw IOException("Not a picture")
        drawn.asImageBitmap().also { pictures.put(picture, it) }
    }

    override fun onCleared() = photos.forget()

    private suspend fun answer(question: Question): ChatTurn {
        val thread = _state.value.threadId
        return try {
            askAssistant { call(thread, question) }
        } catch (e: AssistantUnavailableException) {
            if (thread == null || (e.cause as? ApiException)?.status != 404) throw e
            // The conversation was deleted elsewhere, so the question starts another.
            leaveThread()
            askAssistant { call(null, question) }
        }
    }

    private suspend fun call(thread: String?, question: Question): ChatTurn {
        val key = key.of(thread to question)
        if (opening == Opening.Setup) {
            val turn = api.setUp(thread, question.text.trim(), key)
            // Its own id and time come with the next look at the conversation.
            val asked = ChatMessage("to-${turn.reply.id}", fromUser = true, question.text.trim(), turn.reply.createdAt)
            return ChatTurn(turn.threadId, asked, turn.reply, turn.performed)
        }
        return if (question.photo == null) {
            api.chat(thread, question.text.trim(), key)
        } else {
            api.chat(thread, question.text.trim(), photos.read(question.photo), key)
        }
    }

    /** Puts an unanswered question back, before anything that was typed meanwhile. */
    private fun giveBack(question: Question) = draft { now ->
        Question(
            listOf(question.text, now.text).filter { it.isNotBlank() }.joinToString("\n"),
            now.photo ?: question.photo,
        )
    }

    private suspend fun show(thread: String) {
        val page = try {
            api.chatThread(thread)
        } catch (e: ApiException) {
            if (e.status != 404) throw e
            leaveThread()
            return
        }
        _state.update { it.showing(page) }
    }

    private fun ChatState.showing(page: ChatThreadPage): ChatState {
        val known = lines.associateBy { it.message.id }
        val newest = page.messages.map { known[it.id]?.copy(message = it) ?: ChatLine(it) }
        val first = page.messages.firstOrNull()?.id
        val earlier = if (first in known) lines.takeWhile { it.message.id != first } else emptyList()
        return copy(lines = earlier + newest, hasOlder = if (earlier.isEmpty()) page.hasOlder else hasOlder)
    }

    private fun leaveThread() {
        goOnWith(null)
        _state.update { it.copy(lines = emptyList(), hasOlder = false) }
    }

    private fun goOnWith(thread: String?) {
        handle[THREAD] = thread
        _state.update { it.copy(threadId = thread) }
    }

    private fun draft(change: (Question) -> Question) {
        _state.update { it.copy(draft = change(it.draft)) }
        handle[WORDS] = _state.value.draft.text
        handle[PHOTO] = _state.value.draft.photo
    }

    private fun saveConsent(change: (AiConsent) -> AiConsent) {
        if (_state.value.savingConsent) return
        _state.update { it.copy(savingConsent = true, error = null) }
        attempt {
            // Saved as a whole, so it starts from what holds now.
            val saved = api.saveConsent(change(api.consent()))
            _state.update { it.copy(consent = saved, notNow = saved.allOff || it.setup) }
        }.invokeOnCompletion { _state.update { it.copy(savingConsent = false) } }
    }

    private fun attempt(task: suspend () -> Unit): Job = viewModelScope.launch {
        try {
            task()
        } catch (e: IOException) {
            _state.update { it.copy(error = e) }
        }
    }

    private fun ChatTurn.lines() = listOf(
        ChatLine(message),
        ChatLine(reply, performed, cards.mapNotNull { it.card() }, consentRequired),
    )

    /** Mizan refused, so asking again is another request. A lost or unfinished answer is asked for with the same key. */
    private val IOException.isFinal: Boolean
        get() {
            val status = ((if (this is AssistantUnavailableException) cause else this) as? ApiException)?.status
            return this is PhotoException || (status != null && status != 409 && status < 500)
        }

    private companion object {
        const val THREAD = "thread"
        const val WORDS = "words"
        const val PHOTO = "photo"
        const val PICTURES_KEPT = 8
    }
}
