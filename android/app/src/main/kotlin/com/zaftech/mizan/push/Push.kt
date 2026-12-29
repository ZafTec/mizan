package com.zaftech.mizan.push

import android.util.Log
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.auth.Auth
import com.zaftech.mizan.auth.Session
import kotlinx.coroutines.CoroutineDispatcher
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.NonCancellable
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.collectLatest
import kotlinx.coroutines.flow.combine
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import kotlinx.coroutines.withTimeoutOrNull
import java.io.File
import java.io.IOException

/** The address the push provider gives this phone. Both calls throw [IOException] when it is out of reach. */
interface PushTokens {
    suspend fun current(): String
    suspend fun delete()
}

/** [record] is a file that exists while a token of this phone may be registered; it holds the device's id. */
class PushSetup(val tokens: PushTokens, val record: File, val deviceName: String)

/**
 * Registers this phone while someone is signed in, and makes its token useless once nobody is, however
 * the sign-in ended: the next person on this phone must not read the last one's notifications.
 */
class Push(
    private val setup: PushSetup,
    private val api: MizanApi,
    auth: Auth,
    scope: CoroutineScope,
    private val io: CoroutineDispatcher,
) {
    private val renewals = MutableStateFlow(0)

    init {
        scope.launch {
            combine(auth.session, renewals) { session, _ -> session }.collectLatest { session ->
                try {
                    when (session) {
                        Session.Loading -> Unit
                        Session.SignedIn -> register()
                        Session.SignedOut -> withContext(NonCancellable) { forget() }
                    }
                } catch (e: IOException) {
                    // The next start of the app tries again.
                    Log.w("Mizan", "Push is not up to date: ${e.javaClass.simpleName}")
                }
            }
        }
    }

    /** The provider replaced the token. */
    fun renew() = renewals.update { it + 1 }

    /** Tells the server before a sign-out, while it still knows this phone. Offline, [forget] is enough. */
    suspend fun unregister() {
        val id = withContext(io) { if (setup.record.exists()) setup.record.readText() else "" }
        if (id.isEmpty()) return
        try {
            withTimeoutOrNull(UNREGISTER_MILLIS) { api.unregisterDevice(id) }
        } catch (e: IOException) {
            Log.w("Mizan", "The phone is still registered: ${e.javaClass.simpleName}")
        }
    }

    private suspend fun register() {
        withContext(io) { if (!setup.record.exists()) setup.record.writeText("") }
        val device = api.registerDevice(setup.tokens.current(), setup.deviceName)
        withContext(io) { setup.record.writeText(device.id) }
    }

    private suspend fun forget() {
        if (!withContext(io) { setup.record.exists() }) return
        setup.tokens.delete()
        withContext(io) { setup.record.delete() }
    }

    private companion object {
        const val UNREGISTER_MILLIS = 3_000L
    }
}
