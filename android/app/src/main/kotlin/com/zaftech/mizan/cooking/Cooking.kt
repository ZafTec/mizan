package com.zaftech.mizan.cooking

import com.zaftech.mizan.api.RecipeDetails
import com.zaftech.mizan.api.StepTimer
import kotlinx.serialization.Serializable

/** A timer that a step started, [step] counted from 1. It stays after its end, until the person stops it. */
@Serializable
data class CookTimer(val id: String, val step: Int, val label: String, val seconds: Int, val endsAt: Long) {
    fun secondsLeft(now: Long): Int = if (endsAt <= now) 0 else ((endsAt - now + 999) / 1000).toInt()
}

/**
 * Where the person is in a recipe. It keeps the recipe itself, so that a kitchen without signal, or an app
 * that Android stopped, goes on where it was. One [step] past the last is the end of the recipe.
 */
@Serializable
data class Cooking(val recipe: RecipeDetails, val step: Int = 0, val timers: List<CookTimer> = emptyList()) {
    val isFinished: Boolean get() = step >= recipe.steps.size

    /** Nothing here is worth keeping. */
    val isIdle: Boolean get() = timers.isEmpty() && (step == 0 || isFinished)

    fun goTo(step: Int) = copy(step = step.coerceIn(0, recipe.steps.size))

    /** The recipe as it is now. A place outside of its steps goes back to the first. */
    fun of(recipe: RecipeDetails) = copy(recipe = recipe, step = step.takeIf { it <= recipe.steps.size } ?: 0)

    /** The timer that the step at [index] started for [timer], if it runs or rings. */
    fun running(index: Int, timer: StepTimer): CookTimer? = timers.find { it.step == index + 1 && it.label == timer.label }

    fun start(index: Int, timer: StepTimer, now: Long): Cooking = if (running(index, timer) != null) this else copy(
        timers = timers + CookTimer("${index + 1}-${timer.label}-$now", index + 1, timer.label, timer.seconds, now + timer.seconds * 1000L),
    )

    /** One that has ended runs again, for a minute. */
    fun addMinute(id: String, now: Long) = copy(
        timers = timers.map {
            if (it.id != id) return@map it
            it.copy(seconds = if (it.endsAt <= now) 60 else it.seconds + 60, endsAt = maxOf(it.endsAt, now) + 60_000)
        },
    )

    fun stop(id: String) = copy(timers = timers.filterNot { it.id == id })
}
