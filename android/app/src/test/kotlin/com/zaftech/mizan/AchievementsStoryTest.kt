package com.zaftech.mizan

import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.SemanticsMatcher
import androidx.compose.ui.test.assertIsNotSelected
import androidx.compose.ui.test.assertIsSelected
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasScrollToNodeAction
import androidx.compose.ui.test.hasStateDescription
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.performScrollToNode
import com.zaftech.mizan.auth.AuthRecord
import com.zaftech.mizan.auth.Tokens
import com.zaftech.mizan.ui.MizanRoot
import org.junit.After
import org.junit.Assert.assertTrue
import org.junit.Before
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.shadows.ShadowMediaPlayer

@OptIn(ExperimentalTestApi::class)
@RunWith(RobolectricTestRunner::class)
class AchievementsStoryTest {
    @get:Rule val compose = createComposeRule()
    private val mizan = FakeMizan()

    @Before fun openSignedIn() {
        ShadowMediaPlayer.setMediaInfoProvider { ShadowMediaPlayer.MediaInfo(40_000, 0) }
        val services = Services(
            mizan.origin, mizan.origin,
            MemoryAuthStore(AuthRecord(Tokens("access-0", "refresh-0", Long.MAX_VALUE))),
            workoutFile(),
        )
        compose.setContent { MizanRoot(services, google = { _, _ -> null }, openBrowser = { true }) }
        compose.waitUntilAtLeastOneExists(hasText("1,240"), WAIT)
        compose.onNodeWithContentDescription("More").performClick()
    }

    @After fun close() = mizan.close()

    @Test fun `a person sees what today still asks for, and logs a meal from there`() {
        open("Habits")
        compose.waitUntilAtLeastOneExists(hasText("5 days in a row", substring = true), WAIT)
        compose.onNodeWithText("Log a meal before midnight to keep it.", substring = true).assertExists()
        compose.onNodeWithText("2 of 5").assertExists()
        scrollTo(hasText("Breakfast") and hasStateDescription("Done"))
        scrollTo(hasText("1,240 of 2,100 kcal") and hasStateDescription("Not done yet"))

        val lunch = hasText("Lunch") and hasStateDescription("Not done yet")
        scrollTo(lunch)
        compose.onNode(lunch).performClick()
        compose.waitUntilAtLeastOneExists(hasText("Lunch", substring = true) and !hasStateDescription("Not done yet"), WAIT)
    }

    @Test fun `a person looks at their badges, and folds an earned one in paper`() {
        open("Achievements")
        compose.waitUntilAtLeastOneExists(hasText("Bronze"), WAIT)
        compose.onNodeWithText("90 to Silver").assertExists()
        compose.waitUntil(WAIT) { mizan.requests("GET /pictures/level").isNotEmpty() }
        scrollTo(hasText("1 of 3"))
        scrollTo(hasText("Century Club") and hasText("40 of 100"))

        val earned = hasText("First Meal") and hasClickAction()
        scrollTo(earned)
        compose.onNode(earned).performClick()
        compose.waitUntilAtLeastOneExists(hasText("10 points", substring = true), WAIT)
        compose.waitUntil(WAIT) { mizan.requests("GET /pictures/first-meal/large").isNotEmpty() }
        scrollTo(hasText("Fold it in paper"))
        compose.onNodeWithText("Fold it in paper").performClick()

        compose.waitUntilAtLeastOneExists(hasText("Traditional model. You need one square sheet."), WAIT)
        val step = hasText("Open it again.") and hasClickAction()
        compose.onNode(hasScrollToNodeAction()).performScrollToNode(step)
        compose.onNode(step).assertIsNotSelected()
        compose.onNode(step).performClick()
        compose.waitUntil(WAIT) { runCatching { compose.onNode(step).assertIsSelected() }.isSuccess }
        compose.onNodeWithContentDescription("Pause how to fold: Bowl").assertExists()
    }

    @Test fun `a badge that is not earned yet keeps its folding for later`() {
        open("Achievements")
        val locked = hasText("Gold Badge") and hasClickAction()
        compose.waitUntilAtLeastOneExists(hasText("Bronze"), WAIT)
        scrollTo(locked)
        compose.onNode(locked).performClick()
        compose.waitUntilAtLeastOneExists(hasText("0 of 100"), WAIT)
        scrollTo(hasText("Earn it to see how to fold it in paper."))
        compose.onNodeWithText("Fold it in paper").assertDoesNotExist()
        // It stands still until it is earned.
        compose.waitUntil(WAIT) { mizan.requests("GET /pictures/gold-badge/large").isNotEmpty() }
        assertTrue(mizan.requests("GET /pictures/gold-badge/folding").isEmpty())
    }

    private fun open(page: String) {
        compose.waitUntilAtLeastOneExists(hasText(page), WAIT)
        compose.onNodeWithText(page).performScrollTo().performClick()
    }

    private fun scrollTo(node: SemanticsMatcher) =
        compose.onNode(hasScrollToNodeAction()).performScrollToNode(node)

    private companion object {
        const val WAIT = 10_000L
    }
}
