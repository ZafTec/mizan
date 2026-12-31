package com.zaftech.mizan

import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.getUnclippedBoundsInRoot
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
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Before
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.annotation.Config

@OptIn(ExperimentalTestApi::class)
@RunWith(RobolectricTestRunner::class)
class DiaryStoryTest {
    @get:Rule val compose = createComposeRule()
    private val mizan = FakeMizan()
    private val opened = mutableListOf<String>()

    @Before fun openSignedIn() {
        val services = Services(
            mizan.origin, mizan.origin,
            MemoryAuthStore(AuthRecord(Tokens("access-0", "refresh-0", Long.MAX_VALUE))),
            workoutFile(),
        )
        compose.setContent { MizanRoot(services, google = { _, _ -> null }, openBrowser = opened::add) }
        compose.waitUntilAtLeastOneExists(hasText("1,240"), WAIT)
    }

    @After fun close() = mizan.close()

    @Test fun `a person sees the day, with a recipe as one line`() {
        compose.onNodeWithText("of 2,100 kcal").assertExists()
        compose.onNodeWithText("80 of 150 g").assertExists()
        compose.onNodeWithText("Shiro").assertExists()
        compose.onNodeWithText("Chickpea flour").assertDoesNotExist()
    }

    @Test @Config(qualifiers = "w800dp-h1280dp") fun `on a tablet, a page keeps its bar, its content and its button in one column`() {
        compose.onNodeWithContentDescription("More").performClick()
        compose.waitUntilAtLeastOneExists(hasText("Measurements"), WAIT)
        compose.onNodeWithText("Measurements").performScrollTo().performClick()
        compose.waitUntilAtLeastOneExists(hasText("Add measurement"), WAIT)
        val button = compose.onNodeWithText("Add measurement").getUnclippedBoundsInRoot()
        val back = compose.onNodeWithContentDescription("Back").getUnclippedBoundsInRoot()
        assertEquals(100f, button.left.value, 1f)
        assertEquals(700f, button.right.value, 1f)
        assertEquals(88f, back.left.value, 1f)
    }

    @Test fun `a person logs a food by weight, and trying again after a lost answer logs it once`() {
        compose.onNodeWithText("Log entry").performClick()
        compose.waitUntilAtLeastOneExists(hasText("Search foods and recipes"), WAIT)
        compose.onNodeWithText("Lunch").performClick()
        compose.onNode(hasSetTextAction()).performTextInput("rice")
        compose.waitUntilAtLeastOneExists(hasText("White rice, cooked"), WAIT)
        compose.onNodeWithText("White rice, cooked").performClick()
        compose.onNode(hasSetTextAction()).performTextReplacement("150")
        compose.waitUntilAtLeastOneExists(hasText("195 kcal"), WAIT)

        mizan.losesLogAnswers = true
        compose.onNodeWithText("Log").performClick()
        compose.waitUntilAtLeastOneExists(hasText("Mizan could not be reached. Check your connection."), WAIT)
        mizan.losesLogAnswers = false
        compose.onNodeWithText("Log").performClick()

        // Back on Today, with the server's new total.
        compose.waitUntilAtLeastOneExists(hasText("1,370"), WAIT)
        val food = mizan.logged.single()
        assertTrue(food, """"foodId":"rice"""" in food && """"amountGrams":150""" in food && """"mealType":"LUNCH"""" in food)
        assertEquals(1, mizan.requests("POST /api/Nutrition/log").map { it.idempotencyKey }.distinct().size)
    }

    @Test fun `a person finds a recipe next to the foods and logs it by servings`() {
        search("rice")
        compose.onNodeWithText("Food · 130 kcal per 100 g").assertExists()
        compose.onNodeWithText("Recipe · 420 kcal per serving").assertExists()
        compose.onNodeWithText("Mujaddara").performClick()
        compose.onNodeWithText("Servings").assertExists()
        compose.onNode(hasSetTextAction()).performTextReplacement("2")
        compose.waitUntilAtLeastOneExists(hasText("195 kcal"), WAIT)
        compose.onNodeWithText("Log").performClick()

        compose.waitUntilAtLeastOneExists(hasText("1,370"), WAIT)
        val food = mizan.logged.single()
        assertTrue(food, """"recipeId":"mujaddara"""" in food && """"servings":2""" in food && "amountGrams" !in food)
    }

    @Test fun `foods still show when recipes cannot be searched, and trying again brings them`() {
        mizan.recipesFail = true
        search("rice")
        compose.onNodeWithText("Mujaddara").assertDoesNotExist()

        mizan.recipesFail = false
        compose.onNodeWithText("Try again").performClick()
        compose.waitUntilAtLeastOneExists(hasText("Mujaddara"), WAIT)
    }

    private fun search(term: String) {
        compose.onNodeWithText("Log entry").performClick()
        compose.waitUntilAtLeastOneExists(hasText("Search foods and recipes"), WAIT)
        compose.onNode(hasSetTextAction()).performTextInput(term)
        compose.waitUntilAtLeastOneExists(hasText("White rice, cooked"), WAIT)
    }

    @Test fun `a person adds water`() {
        val add = hasContentDescription("Add 250 ml of water")
        compose.onNode(hasScrollToNodeAction()).performScrollToNode(add)
        compose.onNode(add).performClick()
        compose.waitUntilAtLeastOneExists(hasText("250 of 2,000 ml"), WAIT)
    }

    @Test fun `a person finds the privacy policy and account deletion, signed in and signed out`() {
        compose.onNodeWithContentDescription("More").performClick()
        press("Settings")
        compose.waitUntilAtLeastOneExists(hasText("sara@example.test"), WAIT)
        press("Delete account")
        compose.waitUntilAtLeastOneExists(hasText("What is erased and what is kept"), WAIT)
        compose.onNodeWithText("What is erased and what is kept").performClick()
        repeat(2) { compose.onNodeWithContentDescription("Back").performClick() }
        press("Privacy policy")
        press("Sign out")
        compose.waitUntilAtLeastOneExists(hasText("Continue with Google"), WAIT)
        compose.onNodeWithText("Privacy policy").performScrollTo().performClick()

        val policy = "https://zaftech.co/privacy"
        assertEquals(listOf("${mizan.origin}/delete-account", policy, policy), opened)
    }

    private fun press(link: String) {
        compose.waitUntilAtLeastOneExists(hasScrollToNodeAction(), WAIT)
        compose.onNode(hasScrollToNodeAction()).performScrollToNode(hasText(link))
        compose.onNodeWithText(link).performClick()
    }

    private companion object {
        const val WAIT = 10_000L
    }
}
