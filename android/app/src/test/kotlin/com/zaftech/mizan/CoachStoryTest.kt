package com.zaftech.mizan

import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.SemanticsMatcher
import androidx.compose.ui.test.assertCountEquals
import androidx.compose.ui.test.assertIsOff
import androidx.compose.ui.test.hasAnyAncestor
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasContentDescription
import androidx.compose.ui.test.hasScrollToNodeAction
import androidx.compose.ui.test.hasSetTextAction
import androidx.compose.ui.test.hasStateDescription
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.isDialog
import androidx.compose.ui.test.isEnabled
import androidx.compose.ui.test.isOff
import androidx.compose.ui.test.isOn
import androidx.compose.ui.test.isToggleable
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.compose.ui.test.onAllNodesWithText
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollToNode
import androidx.compose.ui.test.performTextInput
import androidx.compose.ui.test.waitUntilAtLeastOneExists
import androidx.compose.ui.test.waitUntilDoesNotExist
import com.zaftech.mizan.auth.AuthRecord
import com.zaftech.mizan.auth.Tokens
import com.zaftech.mizan.ui.MizanRoot
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Before
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner

@OptIn(ExperimentalTestApi::class)
@RunWith(RobolectricTestRunner::class)
class CoachStoryTest {
    @get:Rule val compose = createComposeRule()
    private val mizan = FakeMizan()
    private lateinit var services: Services

    @Before fun openApp() {
        services = Services(
            mizan.origin, mizan.origin,
            MemoryAuthStore(AuthRecord(Tokens("access-0", "refresh-0", Long.MAX_VALUE))),
            workoutFile(),
        )
        compose.setContent { MizanRoot(services, google = { _, _ -> null }, openBrowser = { true }) }
        await(hasText("1,240"))
    }

    @After fun close() = mizan.close()

    @Test fun `a person asks a coach`() {
        openCoach()
        await(hasText("You have no coach.", substring = true))
        compose.onNodeWithText("Find a coach").performClick()
        await(hasText("4 clients"))
        compose.onNode(hasSetTextAction()).performTextInput("abe")
        gone(hasText("4 clients"))
        compose.onNodeWithContentDescription("Ask Abel to coach you").performClick()
        await(hasText("Asked"))

        compose.onNodeWithContentDescription("Back").performClick()
        await(hasText("Waiting for an answer"))
        compose.onNodeWithText("Abel").assertExists()
    }

    @Test fun `a person chooses what the coach sees, and ends it`() {
        mizan.coaching.hana(count = 0)
        compose.runOnIdle { services.placeAsked.value = services.placeOf("/trainers/my-trainer") }
        val meals = hasText("Meals and nutrition") and isToggleable()
        await(meals)
        compose.onNode(meals).assertIsOff().performClick()
        await(meals and isOn())
        assertEquals(listOf("{\"canViewNutrition\":true}"), mizan.requests(SHARING).map { it.body })

        scrollTo(hasText("End coaching"))
        compose.onNodeWithText("End coaching").performClick()
        answer("End coaching")
        await(hasText("You have no coach.", substring = true))
    }

    @Test fun `a person and the coach write to each other`() {
        mizan.coaching.hana(count = 5)
        openCoach()
        openMessages()
        await(hasText("Note 5"))
        compose.onNodeWithText("Note 2").assertDoesNotExist()
        scrollTo(hasText("Show earlier messages"))
        compose.onNodeWithText("Show earlier messages").performClick()
        gone(hasText("Show earlier messages"))
        scrollTo(hasText("Note 1") and hasStateDescription("Hana"))

        // The message arrives without an answer: sent again, it is still one message.
        mizan.coaching.losesAnswers = true
        compose.onNode(hasSetTextAction()).performTextInput("Thank you")
        compose.onNodeWithContentDescription("Send").performClick()
        await(hasText("Mizan could not be reached. Check your connection."))
        await(hasContentDescription("Send") and isEnabled())
        mizan.coaching.losesAnswers = false
        compose.onNodeWithContentDescription("Send").performClick()
        await(hasText("Thank you") and hasStateDescription("You"))
        assertEquals(1, mizan.requests(SENDING).map { it.idempotencyKey }.distinct().size)
        await(hasText("Write a message"))
        compose.onAllNodesWithText("Thank you").assertCountEquals(1)

        mizan.coaching.writes("See you on Monday")
        compose.mainClock.advanceTimeBy(ASKS_AGAIN)
        await(hasText("See you on Monday"))
    }

    @Test fun `a notice about a message opens the conversation, which is then read`() {
        mizan.coaching.hana(count = 1)
        compose.runOnIdle { services.placeAsked.value = services.placeOf("/messaging?with=hana-of-addis") }
        await(hasText("Note 1"))
        compose.onNodeWithText("Hana").assertExists()
        await { mizan.requests(LOOKING).size == 1 }
        compose.mainClock.advanceTimeBy(ASKS_AGAIN)
        await { mizan.requests(LOOKING).size == 2 }

        compose.onNodeWithContentDescription("Back").performClick()
        await(hasText("1,240"))
        compose.mainClock.advanceTimeBy(2 * ASKS_AGAIN)
        compose.waitForIdle()
        assertEquals(2, mizan.requests(LOOKING).size)
    }

    @Test fun `with messages off a person only reads them`() {
        mizan.coaching.hana(count = 1)
        openCoach()
        val messages = hasText("Messages") and isToggleable()
        scrollTo(messages)
        compose.onNode(messages).performClick()
        await(messages and isOff())
        openMessages()
        await(hasText("Note 1"))
        compose.onNodeWithText("Messages are off.", substring = true).assertExists()
        compose.onNode(hasSetTextAction()).assertDoesNotExist()
    }

    private fun openCoach() {
        compose.openFromMore("Training", "Coach")
    }

    private fun openMessages() {
        val open = hasText("Messages") and hasClickAction() and !isToggleable()
        await(open)
        compose.onNode(open).performClick()
    }

    /** Presses a button of the dialog, whose words the page may have as well. */
    private fun answer(button: String) = compose.onNode(hasText(button) and hasAnyAncestor(isDialog())).performClick()

    private fun scrollTo(matcher: SemanticsMatcher) {
        await(hasScrollToNodeAction())
        compose.waitUntil(WAIT) {
            runCatching { compose.onNode(hasScrollToNodeAction()).performScrollToNode(matcher) }.isSuccess
        }
    }

    private fun await(matcher: SemanticsMatcher) = compose.waitUntilAtLeastOneExists(matcher, WAIT)

    private fun await(condition: () -> Boolean) = compose.waitUntil(WAIT) {
        compose.waitForIdle()
        condition()
    }

    private fun gone(matcher: SemanticsMatcher) = compose.waitUntilDoesNotExist(matcher, WAIT)

    private companion object {
        const val WAIT = 30_000L
        const val ASKS_AGAIN = 16_000L
        const val SHARING = "PATCH /api/Trainers/relationships/with-hana/grants"
        const val LOOKING = "POST /api/Chat/with-hana/look"
        const val SENDING = "POST /api/Chat/send"
    }
}
