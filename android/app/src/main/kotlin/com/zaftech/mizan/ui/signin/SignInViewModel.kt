package com.zaftech.mizan.ui.signin

import androidx.lifecycle.SavedStateHandle
import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewModelScope
import com.zaftech.mizan.api.ApiException
import com.zaftech.mizan.auth.Auth
import com.zaftech.mizan.auth.GooglePicker
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch
import java.io.IOException
import java.time.ZoneId

/** What the signed-out screens share, so that an address typed on one is there on the next. */
data class SignInState(
    val email: String = "",
    val password: String = "",
    val agreed: Boolean = false,
    val busy: Boolean = false,
    val error: IOException? = null,
    /** The account exists and waits for its email to be confirmed. */
    val registered: Boolean = false,
    /** The email this screen can send is on its way. */
    val sent: Boolean = false,
) {
    val canSignIn get() = !busy && email.isNotEmpty() && password.isNotEmpty()
    val canRegister get() = !busy && email.isNotEmpty() && password.length >= MIN_PASSWORD_LENGTH && agreed
    val canSend get() = !busy && email.isNotEmpty()
    val isUnconfirmed get() = (error as? ApiException)?.code == "email_not_verified"

    companion object {
        /** The API refuses a shorter one, and `password_hint` names it. */
        const val MIN_PASSWORD_LENGTH = 10
    }
}

/** The address outlives the app being ended while the person reads their mail; the password is never saved. */
class SignInViewModel(private val auth: Auth, private val saved: SavedStateHandle) : ViewModel() {
    private val _state = MutableStateFlow(SignInState(email = saved[EMAIL] ?: ""))
    val state: StateFlow<SignInState> = _state.asStateFlow()

    /** An address holds no spaces; keyboards and pasted text add them. */
    fun setEmail(text: String) {
        val email = text.filterNot(Char::isWhitespace)
        saved[EMAIL] = email
        _state.update { it.copy(email = email, error = null, sent = false) }
    }

    fun setPassword(password: String) = _state.update { it.copy(password = password, error = null) }

    fun setAgreed(agreed: Boolean) = _state.update { it.copy(agreed = agreed) }

    /** Another screen opens: what the last one said does not belong there. */
    fun turnPage() = _state.update { it.copy(error = null, registered = false, sent = false) }

    fun signInWithGoogle(picker: GooglePicker) = work {
        if (auth.signInWithGoogle(picker, ZoneId.systemDefault().id)) forget()
    }

    fun signIn() {
        if (_state.value.canSignIn) work {
            auth.signInWithEmail(it.email, it.password)
            forget()
        }
    }

    fun register() {
        if (_state.value.canRegister) work {
            auth.register(it.email, it.password, ZoneId.systemDefault().id)
            _state.update { now -> now.copy(registered = true) }
        }
    }

    fun resendConfirmation() = send(auth::resendConfirmation)

    fun requestPasswordReset() = send(auth::requestPasswordReset)

    private fun send(message: suspend (String) -> Unit) {
        if (_state.value.canSend) work {
            message(it.email)
            _state.update { now -> now.copy(sent = true) }
        }
    }

    private fun forget() {
        saved.remove<String>(EMAIL)
        _state.value = SignInState()
    }

    /** One request at a time. */
    private fun work(request: suspend (SignInState) -> Unit) {
        val start = _state.value
        if (start.busy) return
        _state.update { it.copy(busy = true, error = null, sent = false) }
        viewModelScope.launch {
            try {
                request(start)
            } catch (e: IOException) {
                _state.update { it.copy(error = e) }
            } finally {
                _state.update { it.copy(busy = false) }
            }
        }
    }

    private companion object {
        const val EMAIL = "email"
    }
}
