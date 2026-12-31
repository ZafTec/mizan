package com.zaftech.mizan.ui.more

import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewModelScope
import com.zaftech.mizan.api.MizanApi
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.launch
import java.io.IOException

class MoreViewModel(private val api: MizanApi) : ViewModel() {
    private val _trainer = MutableStateFlow(false)

    /** Whether the person coaches others. False until the API says so. */
    val trainer: StateFlow<Boolean> = _trainer.asStateFlow()

    init {
        viewModelScope.launch {
            try {
                _trainer.value = api.signedIn().isTrainer
            } catch (_: IOException) {
                // More has everything else, and asks again when it is opened again.
            }
        }
    }
}
