package com.zaftech.mizan

import androidx.activity.compose.LocalActivityResultRegistryOwner
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.SemanticsNodeInteraction
import androidx.compose.ui.test.assertIsOn
import androidx.compose.ui.test.assertTextContains
import androidx.compose.ui.test.hasScrollToNodeAction
import androidx.compose.ui.test.hasContentDescription
import androidx.compose.ui.test.hasSetTextAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.performScrollToNode
import androidx.compose.ui.test.performTextInput
import androidx.compose.ui.test.performTextReplacement
import com.zaftech.mizan.auth.AuthRecord
import com.zaftech.mizan.auth.Tokens
import com.zaftech.mizan.ui.MizanRoot
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNotEquals
import org.junit.Assert.assertTrue
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import java.time.ZoneId

@OptIn(ExperimentalTestApi::class)
@RunWith(RobolectricTestRunner::class)
class ChatStoryTest {
    @get:Rule val compose = createComposeRule()
    private val mizan = FakeMizan()

    @After fun close() = mizan.close()

    @Test fun `a person chooses what the assistant may use, asks, and reads what it did`() {
        mizan.chat.extras = ""","performed":[{"summary":"Logged two boiled eggs","succeeded":true}],"cards":[
            {"type":"shopping_list","data":{"itemCount":3,"needsReviewCount":1}},{"type":"from_the_future","data":{}}]"""
        openChat()
        await("What can the assistant use?")
        compose.onNodeWithText("Workouts").performScrollTo().performClick()
        compose.onNodeWithText("Allow and start").performClick()
        await("What would you like to know?")
        assertEquals(setOf("enabled", "shareNutrition", "allowWrites", "writeNutrition", "writeTraining", "writeBody"), mizan.chat.allowed())

        ask("What can I eat?")
        await("Two boiled eggs")
        find("Eggs fit your day:")
        find("3 items · 1 to check")
        find("Logged two boiled eggs")
    }

    @Test fun `a person who allows nothing can still ask, and allows one thing when an answer needs it`() {
        mizan.chat.extras = ""","consentRequired":[{"axis":"training","access":"read"}]"""
        openChat()
        await("What can the assistant use?")
        compose.onNodeWithText("Not now").performClick()
        await("I can't see your log yet. Allow access to get answers about your data.")
        ask("How was my last workout?")
        await("Permission needed")
        mizan.chat.extras = ""
        find("Allow workouts").performClick()
        await("Allowed")
        assertEquals(setOf("enabled", "shareTraining"), mizan.chat.allowed())
        find("Send again").performClick()
        compose.waitUntilDoesNotExist(hasText("The assistant is writing…"), WAIT)
        assertEquals(2, mizan.chat.asked)
        assertTrue("How was my last workout?" in mizan.requests("POST /api/Ai/chat").last().body)
    }

    @Test fun `the assistant counts days as the phone does, unless the account has a zone of its own`() {
        mizan.timeZone = null
        openChat()
        await("What can the assistant use?")
        assertEquals(ZoneId.systemDefault().id, mizan.timeZone)
        assertEquals(1, mizan.requests("PUT /api/Users/me").size)

        mizan.timeZone = "Africa/Addis_Ababa"
        compose.onNodeWithContentDescription("Chats").performClick()
        await("New chat")
        compose.onNodeWithText("New chat").performClick()
        await("What can the assistant use?")
        assertEquals("Africa/Addis_Ababa", mizan.timeZone)
    }

    @Test fun `a question whose answer was lost is asked once when the person sends it again`() {
        mizan.chat.allow("enabled", "shareNutrition")
        openChat()
        await("What would you like to know?")
        mizan.chat.losesAnswers = true
        ask("What can I eat?")
        await("Mizan could not be reached. Check your connection.")
        compose.onNode(hasSetTextAction()).assertTextContains("What can I eat?")

        mizan.chat.losesAnswers = false
        compose.onNodeWithContentDescription("Send").performClick()
        await("Two boiled eggs")
        assertEquals(1, mizan.chat.asked)
        assertEquals(1, mizan.requests("POST /api/Ai/chat").map { it.idempotencyKey }.distinct().size)
    }

    @Test fun `a person whose messages are used up reads so and keeps their question`() {
        mizan.chat.allow("enabled", "shareNutrition")
        mizan.chat.refusal = 429 to """{"errorCode":"ai_quota_exceeded","error":"You have used today's messages."}"""
        openChat()
        await("What would you like to know?")
        ask("What can I eat?")
        await("You have used today's messages.")
        compose.onNode(hasSetTextAction()).assertTextContains("What can I eat?")

        mizan.chat.refusal = null
        compose.onNodeWithContentDescription("Send").performClick()
        await("Two boiled eggs")
        val (refused, answered) = mizan.requests("POST /api/Ai/chat")
        assertNotEquals(refused.idempotencyKey, answered.idempotencyKey)
    }

    @Test fun `a person asks about a photo`() {
        mizan.chat.allow("enabled", "shareNutrition")
        openChat()
        await("What would you like to know?")
        compose.onNodeWithContentDescription("Choose a photo").performClick()
        compose.waitUntilAtLeastOneExists(hasContentDescription("Remove photo"), WAIT)
        compose.onNodeWithContentDescription("Send").performClick()
        await("Two boiled eggs")
        assertTrue("Content-Type: image/jpeg" in mizan.requests("POST /api/Ai/chat/image").single().body)
        compose.onNodeWithContentDescription("Remove photo").assertDoesNotExist()
    }

    @Test fun `a person goes back to a conversation, renames it, deletes it and starts another`() {
        mizan.chat.allow("enabled", "shareNutrition")
        mizan.chat.has("breakfasts", "Breakfast ideas", true to "Breakfast?", false to "Try kinche.")
        mizan.chat.has("runs", "Longer runs", true to "How far?", false to "Five kilometres.")
        openChat()
        await("Five kilometres.")
        compose.onNodeWithContentDescription("Chats").performClick()
        await("Breakfast ideas")
        compose.onNodeWithText("Breakfast ideas").performClick()
        await("Try kinche.")

        compose.onNodeWithContentDescription("Chats").performClick()
        await("Breakfast ideas")
        compose.onNodeWithContentDescription("Options for Breakfast ideas").performClick()
        compose.onNodeWithText("Rename").performClick()
        compose.onNode(hasSetTextAction()).performTextReplacement("Fasting breakfasts")
        compose.onNodeWithText("Rename").performClick()
        await("Fasting breakfasts")

        compose.onNodeWithContentDescription("Options for Fasting breakfasts").performClick()
        compose.onNodeWithText("Delete").performClick()
        await("Delete this conversation?")
        compose.onNodeWithText("Delete").performClick()
        compose.waitUntilDoesNotExist(hasText("Fasting breakfasts"), WAIT)
        assertEquals(1, mizan.requests("DELETE /api/Ai/threads/breakfasts").size)
        compose.onNodeWithText("New chat").performClick()
        await("What would you like to know?")
    }

    @Test fun `a person reports an answer, and what they wrote stays when it could not be sent`() {
        mizan.chat.allow("enabled", "shareNutrition")
        mizan.chat.has("runs", "Longer runs", true to "How far?", false to "Fifty kilometres.")
        openChat()
        await("Fifty kilometres.")
        compose.onNodeWithContentDescription("Report this answer").performClick()
        await("Send report")
        compose.onNode(hasSetTextAction() and hasText("What is wrong with it? (optional)")).performTextInput("Too far")
        mizan.chat.reportsFail = true
        compose.onNodeWithText("Send report").performClick()
        await("Mizan could not do that (503).")

        mizan.chat.reportsFail = false
        compose.onNodeWithText("Send report").performClick()
        await("Thanks, an administrator will check it.")
        compose.onNodeWithContentDescription("Report this answer").assertDoesNotExist()
        assertEquals("""{"reason":"Too far"}""", mizan.requests("PUT /api/Ai/messages/m2/report").last().body)
    }

    @Test fun `a person changes what the assistant can use`() {
        mizan.chat.allow("enabled", "shareNutrition", "allowWrites", "writeNutrition")
        openChat()
        await("What would you like to know?")
        compose.onNodeWithContentDescription("Chats").performClick()
        await("What the assistant can use")
        compose.onNodeWithText("What the assistant can use").performClick()
        await("Body measurements")
        find("Log and plan when I ask").assertIsOn()
        find("Body measurements").performClick()
        compose.onNodeWithText("Save changes").performClick()
        await("New chat")
        // Logging workouts stays off: the person did not touch that switch.
        assertEquals(setOf("enabled", "shareNutrition", "shareBody", "allowWrites", "writeNutrition"), mizan.chat.allowed())
    }

    @Test fun `while the assistant works, a screen reader hears one sentence and not the words that change`() {
        openChat()
        await("What can the assistant use?")
        compose.onNodeWithText("Not now").performClick()
        await("I can't see your log yet. Allow access to get answers about your data.")
        mizan.neverAnswers("POST /api/Ai/chat")
        ask("What can I eat?")
        await("The assistant is writing…")
        compose.onNodeWithText("Thinking…").assertDoesNotExist()
        compose.mainClock.advanceTimeBy(6_000)
        compose.onNodeWithText("The assistant is writing…").assertExists()
    }

    private fun ask(question: String) {
        compose.onNode(hasSetTextAction()).performTextInput(question)
        compose.onNodeWithContentDescription("Send").performClick()
    }

    private fun find(text: String): SemanticsNodeInteraction {
        compose.onNode(hasScrollToNodeAction()).performScrollToNode(hasText(text))
        // A long answer is one row of the list, so its end may still be below the screen.
        return compose.onNodeWithText(text).performScrollTo()
    }

    private fun openChat() {
        val services = Services(
            mizan.origin, mizan.origin,
            MemoryAuthStore(AuthRecord(Tokens("access-0", "refresh-0", Long.MAX_VALUE))),
            workoutFile(),
        )
        compose.setContent {
            CompositionLocalProvider(LocalActivityResultRegistryOwner provides PhoneApps) {
                MizanRoot(services, google = { _, _ -> null }, openBrowser = { true })
            }
        }
        await("1,240")
        compose.onNodeWithContentDescription("Ask").performClick()
    }

    private fun await(text: String) = compose.waitUntilAtLeastOneExists(hasText(text), WAIT)

    private companion object {
        const val WAIT = 15_000L
    }
}
