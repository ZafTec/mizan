package com.zaftech.mizan.ui.coach

import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewModelScope
import com.zaftech.mizan.api.ApiException
import com.zaftech.mizan.api.ChatMessage
import com.zaftech.mizan.api.Client
import com.zaftech.mizan.api.ClientFood
import com.zaftech.mizan.api.ClientRequest
import com.zaftech.mizan.api.IdempotencyKey
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.api.WorkoutPage
import com.zaftech.mizan.api.askAssistant
import com.zaftech.mizan.ui.LoadingViewModel
import com.zaftech.mizan.ui.chat.AnswerReports
import kotlinx.coroutines.Job
import kotlinx.coroutines.async
import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch
import java.io.IOException
import java.time.LocalDate

private const val LONGEST_QUESTION = 4000
private const val WORKOUTS_AT_ONCE = 20

/** The most that the API gives at once. */
private const val MOST_WORKOUTS = 100

/** The people whom the person coaches, and who asked to be. */
data class ClientList(val requests: List<ClientRequest>, val clients: List<Client>)

class ClientsViewModel(private val api: MizanApi) : LoadingViewModel<ClientList>() {
    override suspend fun load(): ClientList = coroutineScope {
        val requests = async { api.clientRequests() }
        val clients = async { api.clients() }
        ClientList(requests.await(), clients.await())
    }

    /** They can take it back meanwhile: when the API refuses, the page is out of date. */
    fun answer(request: ClientRequest, accept: Boolean) = change {
        try {
            api.answerClient(request.relationshipId, accept)
        } catch (e: ApiException) {
            reload()
            throw e
        }
    }
}

/** [client] is null when the person does not coach them, or not any more. */
data class ClientPage(val client: Client?, val workouts: WorkoutPage? = null) {
    val hasOlder: Boolean get() = workouts != null && workouts.items.size < minOf(workouts.totalCount, MOST_WORKOUTS)
}

/** [client] is an id or the name in an address. */
class ClientViewModel(private val api: MizanApi, private val client: String) : LoadingViewModel<ClientPage>() {
    private var count = WORKOUTS_AT_ONCE

    override suspend fun load(): ClientPage {
        val found = api.clients().find { it.clientId == client || it.clientSlug == client }
        return ClientPage(found, found?.takeIf { it.canViewWorkouts }?.let { api.clientWorkouts(it.clientId, count) })
    }

    fun olderWorkouts() {
        count = MOST_WORKOUTS
        refresh()
    }
}

/** What the client ate on [date]. [food] is null until it is known. */
data class ClientDay(val date: LocalDate = LocalDate.now(), val food: ClientFood? = null, val error: IOException? = null)

class ClientFoodViewModel(private val api: MizanApi, private val client: String) : ViewModel() {
    private val _state = MutableStateFlow(ClientDay())
    val state: StateFlow<ClientDay> = _state.asStateFlow()
    private var loading: Job? = null

    init {
        refresh()
    }

    fun move(days: Long) {
        _state.update { ClientDay(it.date.plusDays(days)) }
        refresh()
    }

    fun refresh() {
        loading?.cancel()
        loading = viewModelScope.launch {
            _state.update { it.copy(error = null) }
            try {
                val food = api.clientFood(client, _state.value.date)
                _state.update { it.copy(food = food) }
            } catch (e: IOException) {
                _state.update { it.copy(error = e) }
            }
        }
    }
}

/** A question about a client and its answer, and which of their records the assistant saw. */
data class ClientTurn(val question: String, val reply: ChatMessage, val saw: List<String>)

data class AskClientState(
    val turns: List<ClientTurn> = emptyList(),
    val draft: String = "",
    /** The question that waits for its answer. */
    val asked: String? = null,
    val error: IOException? = null,
) {
    val canAsk: Boolean get() = asked == null && draft.isNotBlank()
}

class AskClientViewModel(private val api: MizanApi, private val client: String) : ViewModel() {
    private val _state = MutableStateFlow(AskClientState())
    val state: StateFlow<AskClientState> = _state.asStateFlow()
    val reports = AnswerReports(api, viewModelScope)
    private val key = IdempotencyKey<String>()
    private var thread: String? = null

    fun write(text: String) = _state.update { it.copy(draft = text.take(LONGEST_QUESTION)) }

    fun ask() {
        val question = _state.value.takeIf { it.canAsk }?.draft?.trim() ?: return
        _state.update { it.copy(draft = "", asked = question, error = null) }
        viewModelScope.launch {
            try {
                val answer = askAssistant { api.askAboutClient(client, thread, question, key.of(question)) }
                key.done()
                thread = answer.threadId
                _state.update { it.copy(turns = it.turns + ClientTurn(question, answer.reply, answer.axesSeen), asked = null) }
            } catch (e: IOException) {
                // The question goes back to the field, unless another is being written there.
                _state.update { it.copy(draft = it.draft.ifEmpty { question }, asked = null, error = e) }
            }
        }
    }
}
