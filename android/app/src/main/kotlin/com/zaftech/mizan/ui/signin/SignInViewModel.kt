package com.zaftech.mizan.ui.signin

import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewModelScope
import com.zaftech.mizan.auth.Auth
import com.zaftech.mizan.auth.GooglePicker
import com.zaftech.mizan.auth.Session
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.launch
import java.io.IOException
import java.time.ZoneId

data class SignInState(val busy: Boolean = false, val error: IOException? = null, val noBrowser: Boolean = false)

class SignInViewModel(private val auth: Auth) : ViewModel() {
    private val _state = MutableStateFlow(SignInState())
    val state: StateFlow<SignInState> = _state.asStateFlow()

    fun signInWithGoogle(picker: GooglePicker) {
        if (_state.value.busy) return
        _state.value = SignInState(busy = true)
        viewModelScope.launch {
            _state.value = try {
                auth.signInWithGoogle(picker, ZoneId.systemDefault().id)
                SignInState()
            } catch (e: IOException) {
                SignInState(error = e)
            }
        }
    }

    /** [open] shows the address in a browser and says whether one was found. */
    fun signIn(open: (String) -> Boolean) {
        viewModelScope.launch {
            val address = auth.begin()
            _state.value = SignInState(noBrowser = !open(address))
        }
    }

    fun onRedirect(address: String) {
        viewModelScope.launch {
            // An old link opened again must not disturb a sign-in that works.
            if (auth.session.first { it != Session.Loading } == Session.SignedIn) return@launch
            _state.value = SignInState(busy = true)
            _state.value = try {
                auth.complete(address)
                SignInState()
            } catch (e: IOException) {
                SignInState(error = e)
            }
        }
    }
}
