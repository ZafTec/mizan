package com.zaftech.mizan

import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.assertIsNotEnabled
import androidx.compose.ui.test.assertTextContains
import androidx.compose.ui.test.hasSetTextAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.performTextInput
import androidx.compose.ui.test.performTextReplacement
import com.zaftech.mizan.auth.AuthRecord
import com.zaftech.mizan.auth.Tokens
import com.zaftech.mizan.ui.MizanRoot
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNotNull
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner

@OptIn(ExperimentalTestApi::class)
@RunWith(RobolectricTestRunner::class)
class GoalStoryTest {
    @get:Rule val compose = createComposeRule()
    private val mizan = FakeMizan()

    @After fun close() = mizan.close()

    @Test fun `a person without targets estimates their calories and sets them`() {
        mizan.goal = null
        openToday()
        compose.onNodeWithText("Set daily targets").performClick()

        await("Save goal")
        compose.onNodeWithText("Save goal").assertIsNotEnabled()
        compose.onNodeWithText("Estimate my calories", substring = true).performScrollTo().performClick()
        await("Biological sex")
        // The choices scroll sideways themselves, so the field under them brings them into view.
        type("Age (years)", "30")
        compose.onNodeWithText("Female").performClick()
        type("Weight (kg)", "70")
        type("Height (cm)", "175")
        await("Use 2,556 kcal")
        compose.onNodeWithText("Use 2,556 kcal").performScrollTo().performClick()
        assertEquals(
            """{"sex":"female","age":30.0,"weight":70.0,"weightUnit":"kg","heightCm":175.0,"activity":"moderate"}""",
            mizan.requests("POST /api/Goals/estimate").last().body,
        )
        compose.onNodeWithText("Save goal").performClick()

        await("of 2,556 kcal")
        val sent = mizan.requests("POST /api/Goals").last()
        assertEquals("""{"goalType":"general","targetCalories":2556,"weightUnit":"kg"}""", sent.body)
        assertNotNull(sent.idempotencyKey)
    }

    @Test fun `a person changes their goal and reads what Mizan thinks of it`() {
        mizan.goalWarnings = """["That is little protein."]"""
        openToday()
        compose.onNodeWithContentDescription("Goal").performClick()

        await("Protein 29% · Carbs 40% · Fat 30%")
        field("Fat (g)").assertTextContains("70.5")
        field("Target weight (kg)").assertTextContains("72")
        field("Body fat (%)").performScrollTo().performTextInput("75")
        compose.onNodeWithText("Between 1 and 60").assertExists()
        compose.onNodeWithText("Save goal").assertIsNotEnabled()
        field("Body fat (%)").performTextReplacement("")
        field("Protein (g)").performScrollTo().performTextReplacement("90,5")
        compose.onNodeWithText("Save goal").performClick()

        await("That is little protein.")
        assertEquals(
            """{"goalType":"weight_loss","targetCalories":2100,"targetProteinGrams":90.5,"targetCarbsGrams":210.0,""" +
                """"targetFatGrams":70.5,"targetWeight":72.0,"weightUnit":"kg"}""",
            mizan.requests("POST /api/Goals").single().body,
        )
        compose.onNodeWithText("Done").performClick()
        await("of 2,100 kcal")
    }

    @Test fun `a person removes a check-in, then the goal`() {
        openToday()
        compose.onNodeWithContentDescription("Goal").performClick()
        await("Protein 29% · Carbs 40% · Fat 30%")
        compose.onNodeWithText("2,040 kcal · 78.5 kg", substring = true).performScrollTo().performClick()
        compose.onNodeWithText("Delete").performClick()
        compose.waitUntilDoesNotExist(hasText("2,040 kcal · 78.5 kg"), WAIT)
        assertEquals(1, mizan.requests("DELETE /api/Goals/progress/check-1").size)

        compose.onNodeWithContentDescription("Delete goal").performClick()
        compose.onNodeWithText("Delete").performClick()
        await("Set daily targets")
    }

    private fun openToday() {
        val services = Services(
            mizan.origin, mizan.origin,
            MemoryAuthStore(AuthRecord(Tokens("access-0", "refresh-0", Long.MAX_VALUE))),
            workoutFile(),
        )
        compose.setContent { MizanRoot(services, google = { _, _ -> null }, openBrowser = { true }) }
        await("1,240")
    }

    private fun await(text: String) = compose.waitUntilAtLeastOneExists(hasText(text), WAIT)

    private fun field(label: String) = compose.onNode(hasSetTextAction() and hasText(label))

    private fun type(label: String, text: String) {
        field(label).performScrollTo().performTextInput(text)
    }

    private companion object {
        const val WAIT = 15_000L
    }
}
