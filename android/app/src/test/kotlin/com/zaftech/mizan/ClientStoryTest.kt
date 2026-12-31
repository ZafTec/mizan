package com.zaftech.mizan

import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.SemanticsMatcher
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasContentDescription
import androidx.compose.ui.test.hasScrollToNodeAction
import androidx.compose.ui.test.hasSetTextAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.isEnabled
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollToNode
import androidx.compose.ui.test.performTextInput
import androidx.compose.ui.test.waitUntilAtLeastOneExists
import androidx.compose.ui.test.waitUntilDoesNotExist
import com.zaftech.mizan.auth.AuthRecord
import com.zaftech.mizan.auth.Tokens
import com.zaftech.mizan.push.Place
import com.zaftech.mizan.ui.MizanRoot
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Before
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner

/** Coaching from the coach's side. */
@OptIn(ExperimentalTestApi::class)
@RunWith(RobolectricTestRunner::class)
class ClientStoryTest {
    @get:Rule val compose = createComposeRule()
    private val mizan = FakeMizan()
    private lateinit var services: Services

    @Before fun openApp() {
        mizan.roles = """["user","trainer"]"""
        services = Services(
            mizan.origin, mizan.origin,
            MemoryAuthStore(AuthRecord(Tokens("access-0", "refresh-0", Long.MAX_VALUE))),
            workoutFile(),
        )
        compose.setContent { MizanRoot(services, google = { _, _ -> null }, openBrowser = { true }) }
        await(hasText("1,240"))
    }

    @After fun close() = mizan.close()

    @Test fun `a coach accepts someone, and sees only those they coach now`() {
        compose.onNodeWithContentDescription("More").performClick()
        compose.openTab("Training")
        await(hasText("Your clients"))
        compose.onNodeWithText("Your clients").performClick()
        await(hasText("Ruth asks you to coach them"))
        compose.onNodeWithText("Accept").performClick()
        gone(hasText("Ruth asks you to coach them"))
        scrollTo(hasText("Ruth"))
        scrollTo(hasText("Dawit"))
        compose.onNodeWithText("Noah").assertDoesNotExist()
        assertEquals("""{"relationshipId":"with-ruth","accept":true}""", mizan.requests("POST /api/Trainers/respond").single().body)
    }

    @Test fun `a request that was taken back goes away`() {
        go("/trainer")
        await(hasText("Decline"))
        mizan.clients.ruthWithdraws()
        compose.onNodeWithText("Decline").performClick()
        gone(hasText("Ruth asks you to coach them"))
    }

    @Test fun `a coach reads what a client shares`() {
        go("/trainer/clients/liya")
        await(hasText("2 servings", substring = true))
        compose.onNodeWithText("640 kcal", substring = true).assertExists()
        compose.onNodeWithContentDescription("Previous day").performClick()
        await(hasText("Nothing logged yet."))
        compose.openTab("Workouts")
        await(hasText("Leg day"))
        compose.onNodeWithText("Leg day").performClick()
        await(hasText("Back squat"))
    }

    @Test fun `what a client does not share is not asked for`() {
        go("/trainer/clients/dawit")
        await(hasText("They share no records with you.", substring = true))
        compose.onNodeWithText("Draft a meal plan").assertDoesNotExist()
        compose.onNodeWithContentDescription("Messages").assertDoesNotExist()
        assertTrue(mizan.requests("GET /api/Trainers/clients/dawit").isEmpty())
    }

    @Test fun `a coach drafts a plan for a client, and adds to it`() {
        go("/trainer/clients/liya/plan")
        await(hasText("Draft a meal plan"))
        compose.onNodeWithText("Draft a meal plan").performClick()
        await(hasText("The draft reaches Liya, to accept or decline."))
        compose.onNodeWithText("By the assistant").assertDoesNotExist()
        compose.onNode(hasText("Name, optional") and hasSetTextAction()).performTextInput("Lean week")
        compose.onNodeWithText("Create plan").performClick()

        await(hasText("Your client accepts or declines this draft.", substring = true))
        compose.onNodeWithText("Lean week").assertExists()
        compose.onNodeWithText("Make the shopping list").assertDoesNotExist()
        assertEquals(1, mizan.requests("POST /api/Trainers/clients/liya-id/meal-plans").size)
    }

    @Test fun `a coach starts a client's plan from a template`() {
        go("/trainer/clients/liya")
        await(hasText("Draft a meal plan"))
        compose.onNodeWithText("Draft a meal plan").performClick()
        await(hasText("From a template"))
        compose.onNodeWithText("From a template").performClick()
        await(hasText("Fasting week"))
        compose.onNodeWithText("Fasting week").performClick()
        compose.onNodeWithText("Create plan").performClick()
        await(hasText("Your client accepts or declines this draft.", substring = true))
        val sent = mizan.requests("POST /api/Trainers/clients/liya-id/meal-plans/from-template").single().body
        assertTrue(sent, "\"templateId\":\"mine\"" in sent)
    }

    @Test fun `a coach asks the assistant about a client`() {
        go("/trainer/clients/liya")
        await(hasContentDescription("Ask about Liya"))
        compose.onNodeWithContentDescription("Ask about Liya").performClick()
        ask("How was the week?")
        await(hasText("Saw: meals, workouts"))
        ask("Anything else?")
        await(hasText("Saw none of their records", substring = true))
        assertTrue("\"threadId\":\"on-liya\"" in mizan.requests("POST /api/Ai/clients/liya-id/ask").last().body)
    }

    @Test fun `only a trainer finds clients under More`() {
        mizan.roles = """["user"]"""
        compose.onNodeWithContentDescription("More").performClick()
        compose.openTab("Training")
        scrollTo(hasText("Coach"))
        await { mizan.requests("GET /api/Auth/me").isNotEmpty() }
        compose.onNodeWithText("Your clients").assertDoesNotExist()
    }

    @Test fun `links lead to the coach's pages`() {
        val places = listOf("/trainer", "/trainer/clients/liya", "/trainer/clients/liya/plan").map(services::placeOf)
        assertEquals(listOf(Place.Clients, Place.Client("liya"), Place.Client("liya")), places)
        assertTrue(services.placeOf("/trainer/templates/lean") is Place.Website)
    }

    private fun go(link: String) = compose.runOnIdle { services.placeAsked.value = services.placeOf(link) }

    private fun ask(question: String) {
        await(hasSetTextAction())
        compose.onNode(hasSetTextAction()).performTextInput(question)
        val send = hasContentDescription("Send") and hasClickAction() and isEnabled()
        await(send)
        compose.onNode(send).performClick()
    }

    private fun scrollTo(matcher: SemanticsMatcher) = compose.waitUntil(WAIT) {
        runCatching { compose.onNode(hasScrollToNodeAction()).performScrollToNode(matcher) }.isSuccess
    }

    private fun await(matcher: SemanticsMatcher) = compose.waitUntilAtLeastOneExists(matcher, WAIT)

    private fun await(condition: () -> Boolean) = compose.waitUntil(WAIT) {
        compose.waitForIdle()
        condition()
    }

    private fun gone(matcher: SemanticsMatcher) = compose.waitUntilDoesNotExist(matcher, WAIT)

    private companion object {
        const val WAIT = 30_000L
    }
}
