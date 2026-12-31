package com.zaftech.mizan.ui.ideas

import androidx.lifecycle.ViewModel
import androidx.lifecycle.viewModelScope
import com.zaftech.mizan.api.AiPermission
import com.zaftech.mizan.api.ApiException
import com.zaftech.mizan.api.IdempotencyKey
import com.zaftech.mizan.api.MealIdea
import com.zaftech.mizan.api.MealIdeas
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.api.askAssistant
import kotlinx.coroutines.Job
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch
import java.io.IOException
import java.time.LocalDate

data class IdeasState(
    /** Null until the assistant has answered. */
    val ideas: MealIdeas? = null,
    /** The assistant may not see the meals, so it has nothing to go by. */
    val needsPermission: Boolean = false,
    val asking: Boolean = false,
    /** The planned meals that were logged here, and those on their way. */
    val logged: Set<String> = emptySet(),
    val error: IOException? = null,
)

/** Asks once when it opens and then only when the person does, because every answer counts against their allowance. */
class IdeasViewModel(private val api: MizanApi, private val today: () -> LocalDate = LocalDate::now) : ViewModel() {
    private val _state = MutableStateFlow(IdeasState())
    val state: StateFlow<IdeasState> = _state.asStateFlow()

    private var asking: Job? = null
    private val question = IdempotencyKey<Unit>()
    private val keys = mutableMapOf<String, IdempotencyKey<String>>()

    init {
        ask()
    }

    fun ask() = work {
        if (api.consent().allows(Meals)) answer() else _state.update { it.copy(needsPermission = true) }
    }

    fun allow() = work {
        api.saveConsent(api.consent().allowing(Meals))
        _state.update { it.copy(needsPermission = false) }
        answer()
    }

    /** Logs a meal of the plan as that planned meal. */
    fun log(idea: MealIdea) {
        val plan = idea.planId ?: return
        val entry = idea.planEntryId ?: return
        if (entry in _state.value.logged) return
        _state.update { it.copy(logged = it.logged + entry, error = null) }
        viewModelScope.launch {
            val date = today().toString()
            val key = keys.getOrPut(entry) { IdempotencyKey() }
            try {
                api.logPlanEntry(plan, entry, date, key.of(date))
            } catch (e: IOException) {
                if (e is ApiException) key.done()
                _state.update { it.copy(logged = it.logged - entry, error = e) }
            }
        }
    }

    private suspend fun answer() {
        // A lost answer is asked for with the same key, so it is not paid for twice.
        val ideas = try {
            askAssistant { api.mealIdeas(question.of(Unit)) }
        } catch (e: IOException) {
            if (e is ApiException) question.done()
            throw e
        }
        question.done()
        _state.update { it.copy(ideas = ideas, needsPermission = false) }
    }

    private fun work(task: suspend () -> Unit) {
        if (asking?.isActive == true) return
        _state.update { it.copy(asking = true, error = null) }
        asking = viewModelScope.launch {
            try {
                task()
            } catch (e: IOException) {
                _state.update { it.copy(error = e) }
            } finally {
                _state.update { it.copy(asking = false) }
            }
        }
    }

    private companion object {
        val Meals = AiPermission("nutrition", "read")
    }
}
