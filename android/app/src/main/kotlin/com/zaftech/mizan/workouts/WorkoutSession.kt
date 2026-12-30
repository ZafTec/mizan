package com.zaftech.mizan.workouts

import android.util.Log
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.api.MizanJson
import kotlinx.coroutines.CoroutineDispatcher
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.channels.Channel
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.flow.updateAndGet
import kotlinx.coroutines.launch
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import kotlinx.coroutines.withContext
import kotlinx.serialization.Serializable
import java.io.File
import java.io.FileOutputStream
import java.io.IOException
import java.nio.file.Files
import java.nio.file.StandardCopyOption
import java.time.Instant

/** The newest known word on the session. No [draft] means it ended, which the server may not know yet. */
@Serializable
data class SessionRecord(
    val draft: WorkoutDraft? = null,
    val updatedAt: String,
    val synced: Boolean = false,
    /** What this phone last sent or read. While the server still holds it, nobody else changed the session. */
    val onServer: WorkoutDraft? = null,
)

data class SessionState(
    /** False until the phone and the server were asked. */
    val ready: Boolean = false,
    val record: SessionRecord? = null,
    /** What the server says about the weights it planned. Only the start of a workout needs it, so it is not saved. */
    val note: String? = null,
) {
    val draft get() = record?.draft
    val synced get() = record?.synced != false
}

/**
 * The one workout in progress. Every change is written to [file] at once and to the server soon after,
 * so a closed app, a flat battery or a gym without signal loses nothing, and the newest change wins
 * when the website holds a session too.
 */
class WorkoutSession(
    private val api: MizanApi,
    private val file: File,
    private val scope: CoroutineScope,
    private val io: CoroutineDispatcher,
) {
    private val _state = MutableStateFlow(SessionState())
    val state: StateFlow<SessionState> = _state.asStateFlow()

    private val disk = Mutex()
    private val refreshing = Mutex()
    private val toDisk = Channel<Unit>(Channel.CONFLATED)
    private val toServer = Channel<Unit>(Channel.CONFLATED)

    init {
        scope.launch { for (change in toDisk) write() }
        // One at a time, so an older change never lands on a newer one.
        scope.launch {
            for (change in toServer) {
                delay(SETTLE_MS)
                push()
            }
        }
    }

    /** Finds the session: on this phone first, then the server's if it is newer. */
    fun refresh() {
        // Not tied to a screen: closing one halfway must not leave the phone's own record unread.
        scope.launch { refreshing.withLock { find() } }
    }

    private suspend fun find() {
        if (!_state.value.ready) {
            val saved = read()
            _state.update { if (it.record == null) it.copy(record = saved) else it }
        }
        val before = _state.value.record
        try {
            val stored = api.workoutDraft()?.let { saved ->
                parseDraft(saved.payload)?.let { SessionRecord(it, saved.updatedAt, synced = true, onServer = it) }
            }
            // A change made meanwhile is newer than the answer.
            _state.update { if (it.record === before) it.copy(record = newest(before, stored)) else it }
            val _ = toDisk.trySend(Unit)
        } catch (e: IOException) {
            Log.i("Mizan", "The server's session is unknown for now: ${e.javaClass.simpleName}")
        }
        _state.update { it.copy(ready = true) }
        if (!_state.value.synced) {
            val _ = toServer.trySend(Unit)
        }
    }

    private fun newest(here: SessionRecord?, there: SessionRecord?): SessionRecord? = when {
        // The server had it and has it no more, so it was finished or discarded elsewhere.
        there == null -> here?.takeIf { !it.synced }
        here == null || here.synced -> there
        // The server's time is when it was saved, so it is later than a change made here just after sending.
        there.draft == here.onServer -> here
        Instant.parse(there.updatedAt) > Instant.parse(here.updatedAt) -> there
        else -> here
    }

    fun start(draft: WorkoutDraft, note: String? = null) = put(draft, note)

    fun update(change: (WorkoutDraft) -> WorkoutDraft) {
        _state.update { state ->
            val draft = state.draft ?: return@update state
            state.copy(record = SessionRecord(change(draft), Instant.now().toString(), onServer = state.record?.onServer))
        }
        announce()
    }

    /** The session is over: logged, or given up. */
    fun end() = put(null)

    private fun put(draft: WorkoutDraft?, note: String? = null) {
        _state.update { it.copy(record = SessionRecord(draft, Instant.now().toString(), onServer = it.record?.onServer), note = note) }
        announce()
    }

    private fun announce() {
        val _ = toDisk.trySend(Unit)
        val _ = toServer.trySend(Unit)
    }

    /** Sends what is not on the server yet. Without a connection it waits for the next change or [refresh]. */
    suspend fun push() {
        // Noted before it is sent: the answer may be lost after the server saved it.
        val record = _state.updateAndGet { state ->
            state.copy(record = state.record?.let { if (it.synced) it else it.copy(onServer = it.draft) })
        }.record
        if (record == null || record.synced) return
        try {
            if (record.draft == null) {
                api.deleteWorkoutDraft()
            } else {
                api.saveWorkoutDraft(MizanJson.encodeToString(record.draft))
            }
            _state.update { if (it.record === record) it.copy(record = record.copy(synced = true)) else it }
            val _ = toDisk.trySend(Unit)
        } catch (e: IOException) {
            Log.i("Mizan", "The session stays on the phone for now: ${e.javaClass.simpleName}")
        }
    }

    /** Leaves nothing for the next person who signs in on this phone. */
    suspend fun forget() = refreshing.withLock {
        _state.value = SessionState()
        write()
    }

    private suspend fun read(): SessionRecord? = withContext(io) {
        disk.withLock {
            try {
                MizanJson.decodeFromString<SessionRecord>(file.readText())
            } catch (_: IOException) {
                null
            } catch (e: IllegalArgumentException) {
                Log.w("Mizan", "The saved session could not be read: ${e.javaClass.simpleName}")
                null
            }
        }
    }

    private suspend fun write() = withContext(io) {
        disk.withLock {
            val record = _state.value.record
            try {
                if (record == null) {
                    val _ = Files.deleteIfExists(file.toPath())
                    return@withLock
                }
                // Beside it first, so that a phone that dies halfway still has the last one whole.
                val next = File(file.path + ".new")
                FileOutputStream(next).use { out ->
                    out.write(MizanJson.encodeToString(record).encodeToByteArray())
                    out.fd.sync()
                }
                val _ = Files.move(next.toPath(), file.toPath(), StandardCopyOption.ATOMIC_MOVE, StandardCopyOption.REPLACE_EXISTING)
            } catch (e: IOException) {
                Log.w("Mizan", "The session could not be saved on the phone: ${e.javaClass.simpleName}")
            }
        }
    }

    private companion object {
        const val SETTLE_MS = 600L
    }
}
