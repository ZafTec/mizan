package com.zaftech.mizan.ui

import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewModelScope
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch
import java.io.IOException

data class Editing<F>(
    val form: F,
    val changed: Boolean = false,
    val busy: Boolean = false,
    val error: IOException? = null,
    /** The id of what was saved, once it is. */
    val saved: String? = null,
)

/** A form that is saved once. */
abstract class EditViewModel<F>(initial: F) : ViewModel() {
    private val _state = MutableStateFlow(Editing(initial))
    val state: StateFlow<Editing<F>> = _state.asStateFlow()

    open fun change(edit: (F) -> F) = _state.update { it.copy(form = edit(it.form), changed = true) }

    /** Runs [task], whose answer is the id of what it saved. */
    protected fun save(task: suspend () -> String) {
        if (_state.value.busy || _state.value.saved != null) return
        _state.update { it.copy(busy = true, error = null) }
        viewModelScope.launch {
            try {
                val id = task()
                _state.update { it.copy(saved = id) }
            } catch (e: IOException) {
                _state.update { it.copy(error = e) }
            } finally {
                _state.update { it.copy(busy = false) }
            }
        }
    }
}
