package com.zaftech.mizan

import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.SemanticsMatcher
import androidx.compose.ui.test.hasScrollToNodeAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollToNode
import androidx.compose.ui.test.waitUntilAtLeastOneExists
import com.zaftech.mizan.api.MySubscription
import com.zaftech.mizan.auth.AuthRecord
import com.zaftech.mizan.auth.Tokens
import com.zaftech.mizan.ui.MizanRoot
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner

@OptIn(ExperimentalTestApi::class)
@RunWith(RobolectricTestRunner::class)
class SubscriptionStoryTest {
    @get:Rule val compose = createComposeRule()
    private val mizan = FakeMizan()
    private val opened = mutableListOf<String>()

    @After fun close() = mizan.close()

    @Test fun `a person on Free sees what is free and what is left today`() {
        open(FakeBilling.FREE)
        await(hasText("Logging, recipes, meal plans, shopping lists and households are free."))
        scrollTo(hasText("4 of 50"))
        gone("Cancel subscription")
        assertEquals(0, mizan.requests("GET /api/Subscriptions/transactions").size)
    }

    @Test fun `a subscriber cancels Pro and changes their mind`() {
        open(FakeBilling.MONTHLY)
        await(hasText("USD 4.99 a month"))
        compose.onNodeWithText("Renews Jan 5, 2027.").assertExists()

        press("Cancel subscription")
        compose.onNodeWithText("Keep Pro").performClick()
        assertEquals(0, mizan.requests("POST /api/Subscriptions/cancel").size)

        press("Cancel subscription")
        await(hasText("Nothing more is charged. You keep Pro until Jan 5, 2027,", substring = true))
        val buttons = compose.onAllNodes(hasText("Cancel subscription"))
        buttons[buttons.fetchSemanticsNodes().lastIndex].performClick()
        await(hasText("Ends Jan 5, 2027. You keep Pro until then, and nothing more is charged."))

        press("Keep my subscription")
        await(hasText("Renews Jan 5, 2027."))
    }

    @Test fun `a subscriber opens an invoice`() {
        open(FakeBilling.MONTHLY)
        scrollTo(hasText("No invoice, payment failed"))
        press("Invoice 325-10002")
        compose.waitUntil(WAIT) {
            compose.waitForIdle()
            opened == listOf(FakeBilling.INVOICE)
        }
    }

    @Test fun `a payment that failed says what to do, also while the payments cannot be read`() {
        mizan.billing.down = true
        open(FakeBilling.MONTHLY.copy(status = MySubscription.UNPAID))
        await(hasText("The last payment did not go through. Change your card on the website to keep Pro."))
        scrollTo(hasText("Your payments cannot be shown now. Try again in a moment."))
    }

    private fun open(mine: MySubscription) {
        mizan.billing.mine = mine
        val services = Services(
            mizan.origin, mizan.origin,
            MemoryAuthStore(AuthRecord(Tokens("access-0", "refresh-0", Long.MAX_VALUE))),
            workoutFile(),
        )
        compose.setContent { MizanRoot(services, google = { _, _ -> null }, openBrowser = { opened.add(it) }) }
        await(hasText("1,240"))
        compose.openFromMore("Account", "Subscription")
    }

    private fun press(text: String) {
        scrollTo(hasText(text))
        compose.onNodeWithText(text).performClick()
    }

    private fun scrollTo(node: SemanticsMatcher) = compose.waitUntil(WAIT) {
        runCatching { compose.onNode(hasScrollToNodeAction()).performScrollToNode(node) }.isSuccess
    }

    private fun gone(text: String) = compose.onNodeWithText(text).assertDoesNotExist()

    private fun await(node: SemanticsMatcher) = compose.waitUntilAtLeastOneExists(node, WAIT)

    private companion object {
        const val WAIT = 10_000L
    }
}
