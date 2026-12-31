package com.zaftech.mizan

import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.SemanticsMatcher
import androidx.compose.ui.test.hasContentDescription
import androidx.compose.ui.test.hasScrollToNodeAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollToNode
import com.zaftech.mizan.auth.AuthRecord
import com.zaftech.mizan.auth.Tokens
import com.zaftech.mizan.ui.MizanRoot
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import java.time.LocalDate

@OptIn(ExperimentalTestApi::class)
@RunWith(RobolectricTestRunner::class)
class PlanStoryTest {
    @get:Rule
    val compose = createComposeRule()

    private val mizan = FakeMizan()

    @After
    fun stop() = mizan.close()

    @Test
    fun `a person logs what they planned for today, all at once`() {
        mizan.plans.coversToday = true
        open()

        scrollTo("Planned")
        scrollTo("Coffee with Hana")
        scrollTo("Planned")
        compose.onNodeWithText("Log all").performClick()
        compose.waitUntilDoesNotExist(hasText("Log all"), WAIT)
        // The page says it at once, before Mizan has both.
        scrollTo("Logged 2 of 2", substring = true)
        eventually { mizan.plans.logged == mapOf("oats" to 1, "stew" to 1) }

        val sent = mizan.requests("POST /api/MealPlans/week/entries/oats/log").single()
        assertEquals("""{"date":"${LocalDate.now()}"}""", sent.body)
    }

    @Test
    fun `an entry whose answer was lost is offered again and is in the diary once`() {
        openPlan("Cutting week")
        mizan.plans.losesAnswer = true

        log("Oats")
        scrollTo("Mizan could not do that (503).")
        log("Oats")
        scrollTo("Logged · 80 g · 300 kcal")
        assertEquals(mapOf("oats" to 1), mizan.plans.logged)
    }

    @Test
    fun `an entry that Mizan refuses is taken back with the reason`() {
        openPlan("Cutting week")
        mizan.plans.refuses = "You can log up to tomorrow."

        log("Oats")
        scrollTo("You can log up to tomorrow.")
        scrollToAction("Log Oats")
    }

    @Test
    fun `a person reads a coach's draft and accepts it`() {
        openPlan("Lean bulk")
        scrollTo("Draft · 1 day · from Sara")
        scrollTo("Protein is 40 g under the target.")
        compose.onNodeWithContentDescription("Log Oats").assertDoesNotExist()
        compose.onNodeWithText("Accept").performClick()

        await("Make the shopping list")
        compose.onNodeWithContentDescription("Back").performClick()
        await("Active")
        compose.waitUntilDoesNotExist(hasText("Drafts"), WAIT)
    }

    @Test
    fun `a person shops for a plan, archives it and deletes it`() {
        openPlan("Cutting week")
        compose.onNodeWithText("Make the shopping list").performClick()
        await("Add item")
        assertEquals("""{"name":"Cutting week shopping"}""", mizan.requests("POST /api/MealPlans/week/shopping-list").single().body)
        compose.onNodeWithContentDescription("Back").performClick()
        await("Open the shopping list")

        option("Archive")
        await("Archived", substring = true)
        option("Delete plan")
        await("Delete Cutting week?")
        compose.onNodeWithText("Delete").performClick()
        await("Meal plans")
        await("Lean bulk")
        compose.waitUntilDoesNotExist(hasText("Cutting week"), WAIT)
    }

    @Test
    fun `a person archives a plan while its page is still refreshing`() {
        openPlan("Cutting week")
        compose.onNodeWithText("Make the shopping list").performClick()
        await("Add item")
        compose.onNodeWithContentDescription("Back").performClick()
        // The plan shows its list before an answer is held, so only a refresh can wait.
        await("Open the shopping list")
        mizan.neverAnswers("GET /api/MealPlans/week")
        compose.onNodeWithText("Open the shopping list").performClick()
        await("Add item")
        compose.onNodeWithContentDescription("Back").performClick()
        eventually { mizan.holds }

        option("Archive")

        await("Archived", substring = true)
    }

    @Test
    fun `a person archives a plan while the page still loads what the last change did`() {
        openPlan("Cutting week")
        mizan.neverAnswers("GET /api/MealPlans/week")
        compose.onNodeWithText("Make the shopping list").performClick()
        await("Add item")
        eventually { mizan.holds }
        compose.onNodeWithContentDescription("Back").performClick()

        option("Archive")

        await("Archived", substring = true)
    }

    private fun open() {
        val services = Services(
            mizan.origin, mizan.origin,
            MemoryAuthStore(AuthRecord(Tokens("access-0", "refresh-0", Long.MAX_VALUE))),
            workoutFile(),
        )
        compose.setContent { MizanRoot(services, google = { _, _ -> null }, openBrowser = { true }) }
        await("1,240")
    }

    private fun openPlan(name: String) {
        open()
        compose.openFromMore("Food", "Meal plans")
        await(name)
        compose.onNodeWithText(name).performClick()
        scrollTo("Breakfast")
    }

    private fun log(name: String) {
        scrollToAction("Log $name")
        compose.onNodeWithContentDescription("Log $name").performClick()
    }

    private fun option(name: String) {
        compose.onNodeWithContentDescription("Options for Cutting week").performClick()
        await(name)
        compose.onNodeWithText(name).performClick()
    }

    private fun scrollTo(text: String, substring: Boolean = false) = scroll(hasText(text, substring))
    private fun scrollToAction(description: String) = scroll(hasContentDescription(description))
    private fun scroll(to: SemanticsMatcher) = compose.waitUntil(WAIT) {
        runCatching { compose.onNode(hasScrollToNodeAction()).performScrollToNode(to) }.isSuccess
    }

    private fun await(text: String, substring: Boolean = false) =
        compose.waitUntilAtLeastOneExists(hasText(text, substring), WAIT)

    /** For what happens outside the screen, which Compose does not wait for. */
    private fun eventually(happened: () -> Boolean) = compose.waitUntil(WAIT) {
        compose.waitForIdle()
        happened()
    }

    private companion object {
        const val WAIT = 15_000L
    }
}
