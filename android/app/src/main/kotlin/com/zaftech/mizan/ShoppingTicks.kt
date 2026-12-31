package com.zaftech.mizan

import com.zaftech.mizan.api.ApiException
import com.zaftech.mizan.api.ChangeShoppingItem
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.api.ShoppingItem
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch
import java.io.IOException
import kotlin.time.Duration
import kotlin.time.Duration.Companion.seconds

/** What the person marked on an item; null is what they left alone. */
data class Mark(val isChecked: Boolean? = null, val haveAtHome: Boolean? = null) {
    operator fun plus(later: Mark) = Mark(later.isChecked ?: isChecked, later.haveAtHome ?: haveAtHome)
}

data class Ticks(
    /** By item, in the order they are sent. */
    val waiting: Map<String, Mark> = emptyMap(),
    /** Mizan has these, but no list was read since. */
    val sent: Map<String, Mark> = emptyMap(),
    val offline: Boolean = false,
    val refused: IOException? = null,
) {
    fun on(item: ShoppingItem): ShoppingItem {
        val mark = (sent[item.id] ?: Mark()) + (waiting[item.id] ?: Mark())
        return item.copy(isChecked = mark.isChecked ?: item.isChecked, haveAtHome = mark.haveAtHome ?: item.haveAtHome)
    }
}

/**
 * Shops have a weak signal, so a tick shows at once and is sent behind the page, one after the other. Without a
 * connection it waits here, also when the person leaves the page. Only a refusal takes it back.
 */
class ShoppingTicks(private val api: MizanApi, scope: CoroutineScope, private val retryAfter: Duration = 5.seconds) {
    private val _state = MutableStateFlow(Ticks())
    val state: StateFlow<Ticks> = _state.asStateFlow()

    init {
        scope.launch {
            while (true) {
                val (item, mark) = _state.first { it.waiting.isNotEmpty() }.waiting.entries.first()
                send(item, mark)
            }
        }
    }

    fun mark(item: String, mark: Mark) = _state.update {
        it.copy(waiting = it.waiting + (item to (it.waiting[item] ?: Mark()) + mark), refused = null)
    }

    /** A list that was asked for after [sent] shows those marks itself. */
    fun seen(sent: Map<String, Mark>) = _state.update { ticks -> ticks.copy(sent = ticks.sent.filter { (item, mark) -> sent[item] != mark }) }

    fun forgetRefusal() = _state.update { it.copy(refused = null) }

    fun forget() = _state.update { Ticks() }

    private suspend fun send(item: String, mark: Mark) {
        try {
            api.changeShoppingItem(item, ChangeShoppingItem(isChecked = mark.isChecked, haveAtHome = mark.haveAtHome))
            _state.update {
                it.copy(waiting = it.without(item, mark), sent = it.sent + (item to (it.sent[item] ?: Mark()) + mark), offline = false)
            }
        } catch (e: IOException) {
            if (e is ApiException && e.status in 400..499 && e.status != TOO_MANY) {
                _state.update { it.copy(waiting = it.without(item, mark), offline = false, refused = e) }
            } else {
                _state.update { it.copy(offline = it.waiting.isNotEmpty()) }
                delay(retryAfter)
            }
        }
    }

    /** The person may have marked the item again meanwhile; that is still to be sent. */
    private fun Ticks.without(item: String, mark: Mark) = if (waiting[item] == mark) waiting - item else waiting

    private companion object {
        const val TOO_MANY = 429
    }
}
