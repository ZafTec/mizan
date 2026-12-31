package com.zaftech.mizan

import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.SemanticsMatcher
import androidx.compose.ui.test.assertIsNotEnabled
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasContentDescription
import androidx.compose.ui.test.hasScrollToNodeAction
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
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Before
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import java.time.LocalDate

@OptIn(ExperimentalTestApi::class)
@RunWith(RobolectricTestRunner::class)
class HistoryStoryTest {
    @get:Rule val compose = createComposeRule()
    private val mizan = FakeMizan()
    private val today = LocalDate.now()

    @Before fun openSignedIn() {
        mizan.ate(today, 640, 41, "InProgress")
        mizan.ate(today.minusDays(1), 2050, 151, "OnTarget")
        mizan.ate(today.minusDays(20), 2900, 90, "Over")
        mizan.measured("${today.minusDays(1)}", 78.5)
        mizan.measured("${today.minusDays(9)}", 80.0)
        mizan.gym.benched(today.minusDays(1), "Chest", 60.0, 10, 9)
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

    @Test fun `a person looks back over their days, and opens one in the diary`() {
        open("History")
        compose.waitUntilAtLeastOneExists(hasText("2 of 14"), WAIT)
        compose.onNodeWithContentDescription("Later two weeks").assertIsNotEnabled()
        compose.onNode(
            hasContentDescription("Calories by day, average 1,987 kcal, target 2,100 kcal"),
        ).assertExists()

        val yesterday = hasText("Yesterday") and hasClickAction()
        scrollTo(yesterday)
        compose.onNode(yesterday and hasText("On target · 151 g protein · 1 workout · 78.5 kg") and hasText("2,050 kcal")).performClick()

        compose.waitUntilAtLeastOneExists(hasText("1,240"), WAIT)
        compose.onNodeWithText("Yesterday").assertExists()
        assertTrue(mizan.requests("GET /api/Meals").isNotEmpty())
        compose.onNodeWithContentDescription("Back").performClick()
        compose.waitUntilAtLeastOneExists(yesterday, WAIT)
    }

    @Test fun `a person goes to earlier weeks and back`() {
        open("History")
        compose.waitUntilAtLeastOneExists(hasText("2 of 14"), WAIT)
        compose.onNodeWithContentDescription("Earlier two weeks").performClick()
        compose.waitUntilAtLeastOneExists(hasText("1 of 14"), WAIT)
        val over = hasText("Over target", substring = true) and hasClickAction()
        scrollTo(over)
        compose.onNode(over and hasText("2,900 kcal")).assertExists()

        scrollTo(hasContentDescription("Later two weeks"))
        compose.onNodeWithContentDescription("Later two weeks").performClick()
        compose.waitUntilAtLeastOneExists(hasText("2 of 14"), WAIT)
    }

    @Test fun `a person sees how a week and a month went, and goes on to their training`() {
        open("Progress")
        compose.waitUntilAtLeastOneExists(hasText("3 of 30"), WAIT)
        scrollTo(hasContentDescription("Protein by day, average 123 g, target 150 g"))
        scrollTo(hasContentDescription("Weight from 80 kg", substring = true))

        scrollTo(hasText("7 days"))
        compose.onNodeWithText("7 days").performClick()
        compose.waitUntilAtLeastOneExists(hasText("2 of 7"), WAIT)
        scrollTo(hasText("78.5 kg"))

        scrollTo(hasText("Training"))
        compose.onNodeWithText("Training").performClick()
        compose.waitUntilAtLeastOneExists(hasText("Workouts a week"), WAIT)
        assertEquals(1, mizan.requests("GET /api/Workouts/stats").size)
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
