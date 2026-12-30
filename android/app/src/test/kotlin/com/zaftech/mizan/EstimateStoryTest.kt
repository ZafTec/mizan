package com.zaftech.mizan

import android.app.Activity
import android.content.Intent
import android.graphics.Bitmap
import android.speech.RecognizerIntent
import androidx.activity.compose.LocalActivityResultRegistryOwner
import androidx.activity.result.ActivityResult
import androidx.activity.result.ActivityResultRegistry
import androidx.activity.result.ActivityResultRegistryOwner
import androidx.activity.result.contract.ActivityResultContract
import androidx.activity.result.contract.ActivityResultContracts.PickVisualMedia
import androidx.activity.result.contract.ActivityResultContracts.StartActivityForResult
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.SemanticsMatcher
import androidx.compose.ui.test.assertIsEnabled
import androidx.compose.ui.test.assertIsNotEnabled
import androidx.compose.ui.test.assertTextContains
import androidx.compose.ui.test.hasContentDescription
import androidx.compose.ui.test.hasScrollToNodeAction
import androidx.compose.ui.test.hasSetTextAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollToNode
import androidx.compose.ui.test.performTextInput
import androidx.compose.ui.test.performTextReplacement
import androidx.core.app.ActivityOptionsCompat
import androidx.core.net.toUri
import com.zaftech.mizan.auth.AuthRecord
import com.zaftech.mizan.auth.Tokens
import com.zaftech.mizan.ui.MizanRoot
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertTrue
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import java.io.File

@OptIn(ExperimentalTestApi::class)
@RunWith(RobolectricTestRunner::class)
class EstimateStoryTest {
    @get:Rule val compose = createComposeRule()
    private val mizan = FakeMizan()

    @After fun close() = mizan.close()

    @Test fun `a person says what they ate, corrects the estimate and logs it`() {
        openLog()
        compose.onNodeWithText("Speak").performClick()
        await("two eggs, shiro and water")
        assertTrue(mizan.requests("POST /api/Nutrition/ai").isEmpty())
        compose.onNodeWithText("Work it out for me").performClick()

        await("Estimated from your words, 72% sure. Check the amounts.")
        assertEquals("""{"description":"two eggs, shiro and water"}""", mizan.requests("POST /api/Nutrition/ai/analyze-text").single().body)
        compose.onNodeWithText("Dinner").performClick()
        // Nobody said how much water it was.
        compose.onNodeWithText("Log").assertIsNotEnabled()
        amount("Boiled egg, amount in g").performTextReplacement("120")
        scrollTo(hasText("Glass, 250 ml"))
        compose.onNodeWithText("Glass, 250 ml").performClick()
        await("195 kcal")
        compose.onNodeWithText("Log").assertIsEnabled().performClick()

        await("Log entry")
        val egg = mizan.requests("POST /api/Meals").single { it.line == "POST /api/Meals" }
        assertTrue(egg.body, """"name":"Boiled egg"""" in egg.body && """"mealType":"DINNER","amountGrams":120.0,""" in egg.body)
        assertTrue(egg.body, """"per100g":{"calories":155.0,"proteinGrams":13.0,"carbsGrams":1.1,"fatGrams":11.0}""" in egg.body)
        val shiro = mizan.requests("POST /api/Nutrition/log").single()
        assertTrue(shiro.body, """"recipeId":"shiro","servings":1.0""" in shiro.body)
        val water = mizan.requests("POST /api/Hydration/drinks").single()
        assertTrue(water.body, """"volumeMl":250""" in water.body && """"name":"Water"""" in water.body)
        listOf(egg, shiro, water).forEach { assertNotNull(it.idempotencyKey) }
    }

    @Test fun `a meal whose answer was lost is logged once when the person tries again`() {
        openLog()
        describe("two eggs, shiro and water")
        await("Estimated from your words, 72% sure. Check the amounts.")
        scrollTo(hasContentDescription("Remove Water"))
        compose.onNodeWithContentDescription("Remove Water").performClick()
        mizan.losesLogAnswers = true
        compose.onNodeWithText("Log").assertIsEnabled().performClick()
        await("Mizan could not be reached. Check your connection.")

        mizan.losesLogAnswers = false
        compose.onNodeWithText("Log").performClick()
        await("Log entry")
        assertEquals(2, mizan.logged.size)
    }

    @Test fun `a person sends a photo of a meal and deletes the photo from Mizan`() {
        openLog()
        compose.onNodeWithText("Photos").performClick()
        await("Estimated from your photo, 72% sure. Check the amounts.")
        assertTrue("Content-Type: image/jpeg" in mizan.requests("POST /api/Nutrition/ai/analyze-image").single().body)

        compose.onNodeWithText("Delete it now").performClick()
        await("Photo deleted.")
        assertEquals(1, mizan.requests("DELETE /api/Nutrition/ai/photo").size)
    }

    @Test fun `a person whose estimates are used up goes back to searching`() {
        mizan.assistant.refusal = 429 to """{"errorCode":"ai_quota_exceeded","error":"You have used today's estimates."}"""
        openLog()
        describe("rice with shiro")
        await("You have used today's estimates.")
        compose.onNodeWithText("Try again").assertDoesNotExist()
        compose.onNodeWithText("Search instead").performClick()
        await("Search foods and recipes")
        search().assertTextContains("rice with shiro")
    }

    @Test fun `a person is told when the assistant is out, and can ask again`() {
        mizan.assistant.refusal = 503 to """{"errorCode":"unavailable"}"""
        openLog()
        describe("rice with shiro")
        await("The assistant is not answering right now. You can still search for what you ate.")
        mizan.assistant.refusal = null
        compose.onNodeWithText("Try again").performClick()
        await("Estimated from your words, 72% sure. Check the amounts.")
    }

    private fun describe(words: String) {
        search().performTextInput(words)
        await("Work it out for me")
        compose.onNodeWithText("Work it out for me").performClick()
    }

    private fun search() = compose.onNode(hasSetTextAction() and hasText("Search foods and recipes"))

    private fun amount(description: String) = hasContentDescription(description).let {
        scrollTo(it)
        compose.onNode(it)
    }

    private fun scrollTo(node: SemanticsMatcher) {
        compose.onNode(hasScrollToNodeAction()).performScrollToNode(node)
    }

    private fun openLog() {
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
        compose.onNodeWithText("Log entry").performClick()
        await("Search foods and recipes")
    }

    private fun await(text: String) = compose.waitUntilAtLeastOneExists(hasText(text), WAIT)

    /** The phone's own apps: one that hears a meal, and one with a photo of it. */
    private object PhoneApps : ActivityResultRegistryOwner {
        override val activityResultRegistry = object : ActivityResultRegistry() {
            override fun <I, O> onLaunch(requestCode: Int, contract: ActivityResultContract<I, O>, input: I, options: ActivityOptionsCompat?) {
                when (contract) {
                    is StartActivityForResult -> {
                        val heard = Intent().putStringArrayListExtra(RecognizerIntent.EXTRA_RESULTS, arrayListOf("two eggs, shiro and water"))
                        dispatchResult(requestCode, ActivityResult(Activity.RESULT_OK, heard))
                    }
                    is PickVisualMedia -> {
                        val photo = File.createTempFile("meal", ".png").apply { deleteOnExit() }
                        photo.outputStream().use {
                            Bitmap.createBitmap(40, 30, Bitmap.Config.ARGB_8888).compress(Bitmap.CompressFormat.PNG, 100, it)
                        }
                        dispatchResult(requestCode, photo.toUri())
                    }
                    else -> error("Unexpected $contract")
                }
            }
        }
    }

    private companion object {
        const val WAIT = 15_000L
    }
}
