package com.zaftech.mizan

import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.SemanticsMatcher
import androidx.compose.ui.test.assertIsSelected
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasSetTextAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.isSelectable
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performImeAction
import androidx.compose.ui.test.performTextInput
import androidx.compose.ui.test.performTextReplacement
import androidx.compose.ui.test.waitUntilAtLeastOneExists
import com.zaftech.mizan.auth.AuthRecord
import com.zaftech.mizan.auth.Tokens
import com.zaftech.mizan.ui.MizanRoot
import org.junit.After
import org.junit.Before
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner

@OptIn(ExperimentalTestApi::class)
@RunWith(RobolectricTestRunner::class)
class MoreStoryTest {
    @get:Rule val compose = createComposeRule()
    private val mizan = FakeMizan()

    @Before fun openMore() {
        val services = Services(
            mizan.origin, mizan.origin,
            MemoryAuthStore(AuthRecord(Tokens("access-0", "refresh-0", Long.MAX_VALUE))),
            workoutFile(),
        )
        compose.setContent { MizanRoot(services, google = { _, _ -> null }, openBrowser = { true }) }
        await(hasText("1,240"))
        compose.onNodeWithContentDescription("More").performClick()
        await(hasText("Food") and isSelectable())
    }

    @After fun close() = mizan.close()

    @Test fun `a person finds a page in its tab, and comes back to that tab`() {
        row("Recipes").assertExists()
        row("Goal").assertDoesNotExist()
        compose.openTab("Progress")
        row("Recipes").assertDoesNotExist()
        row("Goal").performClick()
        await(hasText("Save goal"))
        compose.onNodeWithContentDescription("Back").performClick()
        await(hasText("Trends") and hasClickAction())
        compose.onNode(hasText("Progress") and isSelectable()).assertIsSelected()
    }

    @Test fun `a person searches for a page by another word for it, with a typing error`() {
        val search = compose.onNode(hasSetTextAction())
        search.performTextInput("wieght")
        row("Measurements").assertExists()
        row("Recipes").assertDoesNotExist()

        search.performTextReplacement("zzzz")
        compose.onNodeWithText("No page like that.").assertExists()
        compose.onNodeWithContentDescription("Clear the search").performClick()
        row("Recipes").assertExists()

        // What has no row of its own is found too, and the keyboard opens the first.
        search.performTextInput("remindr")
        search.performImeAction()
        await(hasText("Add a reminder"))
        compose.onNode(hasText("Reminders") and isSelectable()).assertIsSelected()
    }

    private fun row(name: String) = compose.onNode(hasText(name) and hasClickAction() and !isSelectable() and !hasSetTextAction())

    private fun await(node: SemanticsMatcher) = compose.waitUntilAtLeastOneExists(node, 10_000L)
}
