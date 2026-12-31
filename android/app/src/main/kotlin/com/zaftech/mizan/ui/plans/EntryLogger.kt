package com.zaftech.mizan.ui.plans

import com.zaftech.mizan.api.ApiException
import com.zaftech.mizan.api.IdempotencyKey
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.api.PlanEntry
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import java.io.IOException
import java.time.LocalDate

/** The planned entries that were just logged, by id. */
data class Logging(
    val waiting: Set<String> = emptySet(),
    /** The API has these, and the page does not say so yet. */
    val sent: Set<String> = emptySet(),
    val error: IOException? = null,
) {
    /** Said at once; a refusal takes it back. */
    fun isLogged(entry: PlanEntry) = entry.logged || entry.id in waiting || entry.id in sent
}

/** Logs planned entries one after the other, so that a second tap does not wait for the first answer. */
class EntryLogger(private val api: MizanApi, private val scope: CoroutineScope, private val onLogged: () -> Unit) {
    private val _state = MutableStateFlow(Logging())
    val state: StateFlow<Logging> = _state.asStateFlow()

    private val turns = Mutex()
    private val keys = mutableMapOf<String, IdempotencyKey<String>>()

    fun log(planId: String, entries: List<PlanEntry>, date: LocalDate) {
        val left = entries.filter { it.canLog && !_state.value.isLogged(it) }.map(PlanEntry::id)
        if (left.isEmpty()) return
        _state.update { it.copy(waiting = it.waiting + left, error = null) }
        scope.launch {
            val any = turns.withLock { left.takeWhile { send(planId, it, date.toString()) }.isNotEmpty() }
            _state.update { it.copy(waiting = it.waiting - left.toSet()) }
            if (any && _state.value.waiting.isEmpty()) onLogged()
        }
    }

    private suspend fun send(planId: String, entry: String, date: String): Boolean {
        val key = keys.getOrPut(entry) { IdempotencyKey() }
        return try {
            api.logPlanEntry(planId, entry, date, key.of(date))
            keys.remove(entry)
            _state.update { it.copy(sent = it.sent + entry) }
            true
        } catch (e: IOException) {
            // The API repeats a refusal for its key. Any other failure may have logged the entry.
            if (e is ApiException && e.status in 400..499 && e.status != CONFLICT) keys.remove(entry)
            _state.update { it.copy(error = e) }
            false
        }
    }

    /** The page was loaded after [sent] reached the API, so it knows them itself. */
    fun seen(sent: Set<String>) = _state.update { it.copy(sent = it.sent - sent) }
}

private const val CONFLICT = 409
