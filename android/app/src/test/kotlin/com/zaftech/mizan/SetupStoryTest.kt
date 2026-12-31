package com.zaftech.mizan

import androidx.activity.compose.LocalActivityResultRegistryOwner
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.hasContentDescription
import androidx.compose.ui.test.hasScrollToNodeAction
import androidx.compose.ui.test.hasSetTextAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.isEnabled
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.performScrollToNode
import androidx.compose.ui.test.performTextInput
import com.zaftech.mizan.auth.AuthRecord
import com.zaftech.mizan.auth.Tokens
import com.zaftech.mizan.ui.MizanRoot
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner

@OptIn(ExperimentalTestApi::class)
@RunWith(RobolectricTestRunner::class)
class SetupStoryTest {
    @get:Rule val compose = createComposeRule()
    private val mizan = FakeMizan()

    @After fun close() = mizan.close()

    @Test fun `a new person sets targets by talking, and later goes on where they stopped`() {
        mizan.goal = null
        mizan.chat.recorded = """[{"tool":"set_targets","summary":"Set 2,000 kcal a day","succeeded":true}]"""
        openToday()
        scrollTo("Talk it through")
        compose.onNodeWithText("Talk it through").performClick()

        await("Allow and start")
        compose.onNodeWithText("Allow and start").performClick()
        await("What do you want from tracking?")
        assertTrue("writeNutrition" in mizan.chat.allowed())
        scrollTo("Lose weight")
        compose.onNodeWithText("Lose weight").performClick()
        await("Set 2,000 kcal a day")
        assertTrue("I want to lose weight." in mizan.requests("POST /api/Ai/onboarding").single().body)

        compose.onNodeWithContentDescription("Back").performClick()
        await("Talk it through")
        compose.onNodeWithText("Talk it through").performClick()
        await("How much do you weigh now?")
        compose.onNode(hasSetTextAction()).performTextInput("82 kg")
        compose.onNodeWithContentDescription("Send").performClick()
        await("82 kg")
        compose.waitUntil(WAIT) {
            compose.waitForIdle()
            mizan.requests("POST /api/Ai/onboarding").size == 2
        }
        assertTrue("setup-1" in mizan.requests("POST /api/Ai/onboarding").last().body)
    }

    @Test fun `a person gets ideas for the rest of the day and logs from them`() {
        mizan.chat.ideas = """{"note":"Light on fat.","suggestions":[
            {"title":"Shiro","description":"On your plan for lunch today.","reason":"Planned.","calories":410,"protein":20,"carbs":50,"fat":12,
             "recipeId":"recipe-1","servings":1,"planEntryId":"entry-1","planId":"week","overTarget":false},
            {"title":"Rice, cooked","description":"","reason":"Fills your carbs.","calories":195,"protein":4,"carbs":42,"fat":0,
             "foodId":"food-1","grams":150,"overTarget":true}]}"""
        openToday()
        compose.onNodeWithContentDescription("Meal ideas").performClick()
        await("Allow meals and meal plans")
        assertEquals(0, mizan.requests("POST /api/Ai/suggestions").size)
        compose.onNodeWithText("Allow meals and meal plans").performClick()
        await("Shiro")
        assertEquals(setOf("enabled", "shareNutrition"), mizan.chat.allowed())

        compose.onNodeWithContentDescription("Log Shiro").performClick()
        compose.waitUntil(WAIT) {
            compose.waitForIdle()
            mizan.requests("POST /api/MealPlans/week/entries/entry-1/log").size == 1
        }
        compose.onNodeWithContentDescription("Log Shiro").assertDoesNotExist()

        scrollTo("Over today's carb limit")
        compose.onNode(hasScrollToNodeAction()).performScrollToNode(hasContentDescription("Log Rice, cooked"))
        compose.onNodeWithContentDescription("Log Rice, cooked").performClick()
        await("Amount in grams")
        compose.waitUntilAtLeastOneExists(hasText("Log") and isEnabled(), WAIT)
        compose.onNodeWithText("Log").performClick()
        await("Meal ideas")
        val logged = mizan.requests("POST /api/Nutrition/log").single()
        assertTrue("\"amountGrams\":150" in logged.body)
        // Coming back asks for nothing: every answer costs the person some of their allowance.
        assertEquals(1, mizan.requests("POST /api/Ai/suggestions").size)
    }

    @Test fun `an assistant that refuses says why, and the person can ask again`() {
        mizan.chat.allow("enabled", "shareNutrition")
        mizan.chat.refusal = 429 to """{"errorCode":"ai_limit_reached","error":"You have used today's allowance."}"""
        openToday()
        compose.onNodeWithContentDescription("Meal ideas").performClick()
        await("You have used today's allowance.")
        mizan.chat.refusal = null
        compose.onNodeWithText("Try again").performClick()
        await("No ideas that fit right now.")
    }

    private fun openToday() {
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
    }

    private fun scrollTo(text: String) {
        compose.onNode(hasScrollToNodeAction()).performScrollToNode(hasText(text))
        compose.onNodeWithText(text).performScrollTo()
    }

    private fun await(text: String) = compose.waitUntilAtLeastOneExists(hasText(text), WAIT)

    private companion object {
        const val WAIT = 15_000L
    }
}
