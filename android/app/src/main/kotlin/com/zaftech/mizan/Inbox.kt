package com.zaftech.mizan

import com.zaftech.mizan.api.MizanApi
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.launch
import java.io.IOException

/** How many notifications the person has not read. Without a connection it keeps the last count. */
class Inbox(private val api: MizanApi, private val scope: CoroutineScope) {
    private val _unread = MutableStateFlow(0)
    val unread: StateFlow<Int> = _unread.asStateFlow()

    fun refresh() = ask { }

    /** Runs to its end even when the page that it was read on is gone. */
    fun read(ids: List<String>) = ask { ids.forEach { api.readNotice(it) } }

    fun counted(unread: Int) {
        _unread.value = unread
    }

    private fun ask(before: suspend () -> Unit) {
        scope.launch {
            try {
                before()
                _unread.value = api.unreadNotices()
            } catch (_: IOException) {
                // The next look at the app asks again.
            }
        }
    }
}
