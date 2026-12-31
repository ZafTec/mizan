package com.zaftech.mizan.cooking

import com.zaftech.mizan.api.RecipeDetails
import com.zaftech.mizan.api.RecipeStep
import com.zaftech.mizan.api.StepTimer
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Test

class CookingTest {
    private val simmer = StepTimer(600, "10 min")
    private fun recipe(steps: Int) =
        RecipeDetails(id = "r", slug = "r", title = "Soup", servings = 2, steps = List(steps) { RecipeStep("Step", timers = listOf(simmer)) })

    @Test fun `a place stays inside the recipe, also when its steps change`() {
        val cooking = Cooking(recipe(3))
        listOf(-1 to 0, 0 to 0, 2 to 2, 3 to 3, 9 to 3).forEach { (asked, step) -> assertEquals(step, cooking.goTo(asked).step) }
        assertEquals(2, cooking.goTo(2).of(recipe(2)).step)
        assertEquals(0, cooking.goTo(3).of(recipe(2)).step)
    }

    @Test fun `only a place in the middle or a timer is worth keeping`() {
        val cooking = Cooking(recipe(3))
        assertTrue(cooking.isIdle)
        assertFalse(cooking.goTo(1).isIdle)
        assertTrue(cooking.goTo(3).isIdle)
        assertFalse(cooking.goTo(3).start(0, simmer, 0).isIdle)
    }

    @Test fun `a step starts its timer once, and another step has one of its own`() {
        val cooking = Cooking(recipe(2)).start(0, simmer, 1000).start(0, simmer, 2000).start(1, simmer, 3000)
        assertEquals(listOf(1 to 601_000L, 2 to 603_000L), cooking.timers.map { it.step to it.endsAt })
        assertEquals(listOf(2), cooking.stop(cooking.timers.first().id).timers.map { it.step })
    }

    @Test fun `a minute more counts from the end, or from now once the timer rang`() {
        val cooking = Cooking(recipe(1)).start(0, simmer, 0)
        val id = cooking.timers.single().id
        val longer = cooking.addMinute(id, 1000).timers.single()
        assertEquals(660 to 660_000L, longer.seconds to longer.endsAt)
        val again = cooking.addMinute(id, 700_000).timers.single()
        assertEquals(60 to 760_000L, again.seconds to again.endsAt)
        assertEquals(60, again.secondsLeft(700_000))
        assertEquals(0, again.secondsLeft(900_000))
    }
}
