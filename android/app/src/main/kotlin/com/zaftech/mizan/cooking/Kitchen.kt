package com.zaftech.mizan.cooking

import android.util.Log
import com.zaftech.mizan.api.MizanJson
import com.zaftech.mizan.api.RecipeDetails
import com.zaftech.mizan.replaceWith
import kotlinx.coroutines.CoroutineDispatcher
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.channels.Channel
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.filterNotNull
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch
import kotlinx.coroutines.withContext
import java.io.File
import java.io.IOException

/** The recipes being cooked, the last opened first. They are kept in [file], on this phone only. */
class Kitchen(private val file: File, private val scope: CoroutineScope, private val io: CoroutineDispatcher) {
    private val _state = MutableStateFlow<List<Cooking>?>(null)

    /** Null until the file is read. */
    val state: StateFlow<List<Cooking>?> = _state.asStateFlow()

    private val toDisk = Channel<Unit>(Channel.CONFLATED)

    init {
        scope.launch {
            _state.value = read()
            for (change in toDisk) write(_state.value.orEmpty())
        }
    }

    /** Goes on with [recipe] where the person left it, or begins it. */
    fun open(recipe: RecipeDetails) = change { all ->
        val cooking = all.find { it.recipe.id == recipe.id && !it.isIdle } ?: Cooking(recipe)
        val others = all.filterNot { it.recipe.id == recipe.id || it.isIdle }
        // What was left halfway long ago is not picked up again; a timer that runs always stays.
        listOf(cooking.of(recipe)) + others.filterIndexed { index, it -> index < MOST_KEPT || it.timers.isNotEmpty() }
    }

    fun update(recipeId: String, change: (Cooking) -> Cooking) = change { all ->
        all.map { if (it.recipe.id == recipeId) change(it) else it }
    }

    /** The person signed out. */
    fun forget() = change { emptyList() }

    private fun change(task: (List<Cooking>) -> List<Cooking>) {
        if (_state.value != null) return apply(task)
        scope.launch {
            _state.filterNotNull().first()
            apply(task)
        }
    }

    private fun apply(task: (List<Cooking>) -> List<Cooking>) {
        _state.update { task(it.orEmpty()) }
        val _ = toDisk.trySend(Unit)
    }

    private suspend fun read(): List<Cooking> = withContext(io) {
        if (!file.exists()) return@withContext emptyList()
        try {
            MizanJson.decodeFromString<List<Cooking>>(file.readText())
        } catch (e: IOException) {
            unreadable(e)
        } catch (e: IllegalArgumentException) {
            unreadable(e)
        }
    }

    private fun unreadable(e: Exception): List<Cooking> {
        Log.w("Mizan", "The recipe being cooked could not be read: ${e.javaClass.simpleName}")
        return emptyList()
    }

    private suspend fun write(all: List<Cooking>) = withContext(io) {
        try {
            file.replaceWith(MizanJson.encodeToString(all))
        } catch (e: IOException) {
            Log.w("Mizan", "The recipe being cooked could not be saved: ${e.javaClass.simpleName}")
        }
    }

    private companion object {
        const val MOST_KEPT = 5
    }
}
