package com.zaftech.mizan.ui.workouts

import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewModelScope
import com.zaftech.mizan.api.ExercisePerformance
import com.zaftech.mizan.api.IdempotencyKey
import com.zaftech.mizan.api.LogWorkout
import com.zaftech.mizan.api.LoggedWorkout
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.workouts.WorkoutDraft
import com.zaftech.mizan.workouts.WorkoutSession
import com.zaftech.mizan.workouts.finishSets
import com.zaftech.mizan.workouts.onlyDone
import com.zaftech.mizan.workouts.toLog
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.collectLatest
import kotlinx.coroutines.flow.distinctUntilChanged
import kotlinx.coroutines.flow.map
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch
import java.io.IOException

/** What becomes of the sets that are not ticked when a workout ends. */
enum class Undone { MarkDone, LeaveOut, KeepAsMissed }

data class SessionEnd(
    val busy: Boolean = false,
    val error: IOException? = null,
    /** The answer to a new workout. A changed one has none: its screen just closes. */
    val logged: LoggedWorkout? = null,
    val shared: Boolean = false,
)

/** What the person did before in the exercises of the session, by exercise. */
typealias Performance = Map<String, ExercisePerformance>

class SessionViewModel(private val api: MizanApi, private val session: WorkoutSession) : ViewModel() {
    private val _state = MutableStateFlow(SessionEnd())
    val state: StateFlow<SessionEnd> = _state.asStateFlow()

    private val _performance = MutableStateFlow<Performance>(emptyMap())
    val performance: StateFlow<Performance> = _performance.asStateFlow()

    private val logKey = IdempotencyKey<LogWorkout>()
    private val shareKey = IdempotencyKey<String?>()
    private var attempt: LogWorkout? = null

    init {
        viewModelScope.launch {
            session.state
                // Beside an earlier workout, "last time" would be a later one.
                .map { state -> state.draft?.takeIf { !it.isEdit }?.exercises.orEmpty().map { it.exerciseId }.toSet() }
                .distinctUntilChanged()
                .collectLatest(::lookBack)
        }
    }

    /** Asks until it has an answer for [ids]: a gym may have no signal, and the sets do not wait for it. */
    private suspend fun lookBack(ids: Set<String>) {
        val asked = ids - _performance.value.keys
        while (asked.isNotEmpty()) {
            try {
                val known = api.exercisePerformance(asked).associateBy { it.exerciseId }
                // One that was never done is known to be so.
                _performance.update { it + asked.associateWith { id -> known[id] ?: ExercisePerformance(id) } }
                return
            } catch (_: IOException) {
                delay(RETRY_MS)
            }
        }
    }

    fun change(change: (WorkoutDraft) -> WorkoutDraft) {
        // What is on its way to the server is what the person finished.
        if (!_state.value.busy) session.update(change)
    }

    fun discard() = session.end()

    fun finish(undone: Undone, unnamed: String) = work {
        if (undone == Undone.MarkDone) session.update(WorkoutDraft::finishSets)
        val draft = session.state.value.draft ?: return@work
        val body = (if (undone == Undone.LeaveOut) draft.onlyDone() else draft).toLog(unnamed)
        val workoutId = draft.workoutId
        if (workoutId != null) {
            api.changeWorkout(workoutId, body)
        } else {
            // A second try sends the first one's time, so the server knows it as the same workout.
            val sent = attempt?.takeIf { it.copy(completedAt = body.completedAt) == body } ?: body
            attempt = sent
            val logged = api.logWorkout(sent, logKey.of(sent))
            _state.update { it.copy(logged = logged) }
        }
        session.end()
    }

    fun share(caption: String) = work {
        val workout = _state.value.logged ?: return@work
        val text = caption.trim().ifEmpty { null }
        api.shareWorkout(workout.id, text, shareKey.of(text))
        _state.update { it.copy(shared = true) }
    }

    private fun work(task: suspend () -> Unit) {
        if (_state.value.busy) return
        _state.update { it.copy(busy = true, error = null) }
        viewModelScope.launch {
            try {
                task()
            } catch (e: IOException) {
                _state.update { it.copy(error = e) }
            } finally {
                _state.update { it.copy(busy = false) }
            }
        }
    }

    private companion object {
        const val RETRY_MS = 15_000L
    }
}
