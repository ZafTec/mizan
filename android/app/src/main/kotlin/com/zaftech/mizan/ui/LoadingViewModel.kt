package com.zaftech.mizan.ui

import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewModelScope
import kotlinx.coroutines.Job
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch
import java.io.IOException

/** Where a screen goes once its task is done. */
enum class Next { Close, Session }

data class Loaded<T>(
    /** Null until the first answer; a later failure keeps it. */
    val value: T? = null,
    val loading: Boolean = true,
    val error: IOException? = null,
    val next: Next? = null,
)

/** One answer from the API, and changes to it. One request at a time: a tap meanwhile does nothing. */
abstract class LoadingViewModel<T> : ViewModel() {
    private val _state = MutableStateFlow(Loaded<T>())
    val state: StateFlow<Loaded<T>> = _state.asStateFlow()

    private var working: Job? = null

    protected abstract suspend fun load(): T

    fun refresh() = change { }

    /** Runs [task], then loads the answer again. */
    protected fun change(task: suspend () -> Unit) = work {
        task()
        val value = load()
        _state.update { it.copy(value = value) }
    }

    /** Runs [task], after which the screen goes to [next]. */
    protected fun finish(next: Next, task: suspend () -> Unit) = work {
        task()
        _state.update { it.copy(next = next) }
    }

    /** The screen went on, so coming back to it finds it as before. */
    fun resume() = _state.update { it.copy(next = null) }

    private fun work(task: suspend () -> Unit) {
        if (working?.isActive == true) return
        _state.update { it.copy(loading = true, error = null) }
        working = viewModelScope.launch {
            try {
                task()
            } catch (e: IOException) {
                _state.update { it.copy(error = e) }
            } finally {
                _state.update { it.copy(loading = false) }
            }
        }
    }
}
