package com.zaftech.mizan.ui

import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewModelScope
import com.zaftech.mizan.api.ApiException
import com.zaftech.mizan.auth.SignedOutException
import kotlinx.coroutines.Job
import kotlinx.coroutines.cancelAndJoin
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch
import java.io.IOException
import kotlin.time.Duration.Companion.seconds

/** Where a screen goes once its task is done. */
enum class Next { Close, Session }

data class Loaded<T>(
    /** Null until the first answer; a later failure keeps it. */
    val value: T? = null,
    val loading: Boolean = true,
    /** A change is on its way, and another would be lost. */
    val changing: Boolean = false,
    val error: IOException? = null,
    val next: Next? = null,
)

/**
 * One answer from the API, and changes to it. One change at a time: a second tap meanwhile does nothing.
 * A change or a refresh does not wait for a refresh, it takes its place: what the older one asked for can be old.
 */
abstract class LoadingViewModel<T> : ViewModel() {
    private val _state = MutableStateFlow(Loaded<T>())
    val state: StateFlow<Loaded<T>> = _state.asStateFlow()

    private var working: Job? = null
    private var changing = false
    private var reloading: Job? = null
    private var asked = 0
    private var shown = 0

    protected abstract suspend fun load(): T

    fun refresh() = work(changes = false) { loadAgain() }

    /** Runs [task], then loads the answer again. The next change need not wait for that: it is a refresh like any other. */
    protected fun change(task: suspend () -> Unit) = work {
        task()
        changing = false
        _state.update { it.copy(changing = false) }
        loadAgain()
    }

    private suspend fun loadAgain() {
        // What it asked for is older.
        reloading?.cancel()
        show { copy(value = it) }
    }

    /** Loads the answer and shows it, unless one that was asked for later is there already. */
    private suspend fun show(with: Loaded<T>.(T) -> Loaded<T>) {
        val turn = ++asked
        val value = load()
        if (turn < shown) return
        shown = turn
        _state.update { it.with(value) }
    }

    /** Loads the answer again behind the one that shows, and tries until there is a connection. */
    protected fun reload() {
        reloading?.cancel()
        reloading = viewModelScope.launch {
            while (true) {
                try {
                    // What the API refused stays to be read; a lost connection is over.
                    show { copy(value = it, error = error as? ApiException) }
                    return@launch
                } catch (e: IOException) {
                    // The page's own requests say what is wrong with the answer or the sign-in.
                    if (e is SignedOutException || (e is ApiException && e.status in 400..499)) return@launch
                    delay(RELOAD_AFTER)
                }
            }
        }
    }

    /** Runs [task], after which the screen goes to [next]. */
    protected fun finish(next: Next, task: suspend () -> Unit) = work {
        task()
        _state.update { it.copy(next = next) }
    }

    /** The screen went on, so coming back to it finds it as before. */
    fun resume() = _state.update { it.copy(next = null) }

    private fun work(changes: Boolean = true, task: suspend () -> Unit) {
        val before = working?.takeIf(Job::isActive)
        if (before != null && changing) return
        changing = changes
        working = viewModelScope.launch {
            before?.cancelAndJoin()
            _state.update { it.copy(loading = true, changing = changes, error = null) }
            try {
                task()
            } catch (e: IOException) {
                _state.update { it.copy(error = e) }
            } finally {
                _state.update { it.copy(loading = false, changing = false) }
            }
        }
    }
}

private val RELOAD_AFTER = 5.seconds
