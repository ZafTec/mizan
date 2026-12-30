package com.zaftech.mizan

import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.SemanticsMatcher
import androidx.compose.ui.test.assertIsNotEnabled
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasContentDescription
import androidx.compose.ui.test.hasScrollToNodeAction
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
import com.zaftech.mizan.ui.signin.SignInViewModel
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNotNull
import org.junit.Before
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import java.time.LocalDate

@OptIn(ExperimentalTestApi::class)
@RunWith(RobolectricTestRunner::class)
class MeasurementStoryTest {
    @get:Rule val compose = createComposeRule()
    private val mizan = FakeMizan()

    @Before fun openSignedIn() {
        mizan.measured("2026-01-01", 80.0)
        mizan.measured("2026-01-15", 78.5)
        val services = Services(
            mizan.origin, mizan.origin,
            MemoryAuthStore(AuthRecord(Tokens("access-0", "refresh-0", Long.MAX_VALUE))),
            workoutFile(),
        )
        val signIn = SignInViewModel(services.auth)
        compose.setContent { MizanRoot(services, signIn, google = { _, _ -> null }, openBrowser = { true }) }
        compose.waitUntilAtLeastOneExists(hasText("1,240"), WAIT)
    }

    @After fun close() = mizan.close()

    @Test fun `a person logs a weight and a waist from the day they are on, and sees them there`() {
        compose.onNodeWithContentDescription("Previous day").performClick()
        compose.waitUntilAtLeastOneExists(hasText("Yesterday"), WAIT)
        compose.waitUntilAtLeastOneExists(hasText("1,240"), WAIT)
        tapOnToday("Add measurement")

        compose.waitUntilAtLeastOneExists(hasText("Weight (kg)"), WAIT)
        val weight = compose.onNode(hasSetTextAction() and hasText("Weight (kg)"))
        weight.performTextInput("7,4,2")
        compose.onNodeWithText("Log measurement").assertIsNotEnabled()
        weight.performTextReplacement("77,4")
        compose.onNode(hasSetTextAction() and hasText("Waist (cm)")).performScrollTo().performTextInput("82")
        compose.onNodeWithText("Log measurement").performClick()

        compose.waitUntilAtLeastOneExists(hasText("77.4 kg"), WAIT)
        compose.onNodeWithText("Waist 82 cm").assertExists()
        val sent = mizan.requests("POST /api/BodyMeasurements").single()
        assertEquals("""{"date":"${LocalDate.now().minusDays(1)}","weightKg":77.4,"waistCm":82.0}""", sent.body)
        assertNotNull(sent.idempotencyKey)
    }

    @Test fun `a person sees their weight over time and removes a measurement`() {
        tapOnToday("All measurements")
        compose.waitUntilAtLeastOneExists(hasText("Latest weight"), WAIT)
        compose.onNode(hasContentDescription("Weight from 80 kg on Jan 1, 2026 to 78.5 kg on Jan 15, 2026")).assertExists()

        val row = hasText("Jan 15, 2026") and hasClickAction()
        scrollTo(row)
        compose.onNode(row).performClick()
        compose.onNodeWithText("Remove").performClick()

        compose.waitUntilAtLeastOneExists(hasText("A second weight draws the first line."), WAIT)
        compose.onNode(row).assertDoesNotExist()
        assertEquals(1, mizan.requests("DELETE /api/BodyMeasurements/2026-01-15").size)
    }

    @Test fun `a person goes back past the first hundred days, and a removal there keeps their place`() {
        val oldest = LocalDate.of(2024, 1, 1)
        repeat(120) { mizan.measured(oldest.plusDays(it.toLong()).toString(), 90.0) }
        tapOnToday("All measurements")
        compose.waitUntilAtLeastOneExists(hasText("Latest weight"), WAIT)
        scrollTo(hasText("Show older"))
        compose.onNodeWithText("Show older").performClick()
        compose.waitUntilDoesNotExist(hasText("Show older"), WAIT)

        val row = hasText("Jan 1, 2024") and hasClickAction()
        scrollTo(row)
        compose.onNode(row).performClick()
        compose.onNodeWithText("Remove").performClick()

        compose.waitUntilDoesNotExist(row, WAIT)
        compose.onNode(hasText("Jan 2, 2024") and hasClickAction()).assertExists()
    }

    private fun scrollTo(node: SemanticsMatcher) =
        compose.onNode(hasScrollToNodeAction()).performScrollToNode(node)

    private fun tapOnToday(button: String) {
        scrollTo(hasText(button))
        compose.onNodeWithText(button).performClick()
    }

    private companion object {
        const val WAIT = 10_000L
    }
}
