package com.zaftech.mizan

import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.assertIsNotEnabled
import androidx.compose.ui.test.assertTextContains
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
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertTrue
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner

@OptIn(ExperimentalTestApi::class)
@RunWith(RobolectricTestRunner::class)
class FoodsStoryTest {
    @get:Rule val compose = createComposeRule()
    private val mizan = FakeMizan()

    @After fun close() = mizan.close()

    @Test fun `a person looks a food up and reports its price`() {
        openFoods()
        compose.onNodeWithText("Name").performClick()
        await("White rice, cooked")
        field("Search foods").performTextInput("rice")
        compose.waitUntilDoesNotExist(hasText("House granola"), WAIT)
        compose.onNodeWithText("White rice, cooked").performClick()

        await("ETB 120.00 per kg")
        scrollTo("Reported · Shola market", substring = true)
        scrollTo("Report a wrong price")
        compose.onNodeWithText("Report a wrong price").performClick()
        await("Send report")
        compose.onNodeWithText("Send report").assertIsNotEnabled()
        field("Quantity").assertTextContains("5")
        type("Price (ETB)", "650")
        compose.onNodeWithText("Send report").performClick()

        await("Thanks, an administrator will check it.")
        val sent = mizan.requests("POST /api/Foods/rice/price-reports").single()
        assertEquals("""{"suggestedPrice":650.0,"quantity":5.0,"unit":"kg"}""", sent.body)
        assertNotNull(sent.idempotencyKey)
    }

    @Test fun `a person adds the food that their log search missed, and logs it`() {
        openToday()
        compose.onNodeWithText("Log entry").performClick()
        await("Search foods and recipes")
        field("Search foods and recipes").performTextInput("Kolo")
        await("No food or recipe matches “Kolo”.")
        scrollTo("Add a food")
        compose.onNodeWithText("Add a food").performClick()

        await("Save food")
        field("Name").assertTextContains("Kolo")
        compose.onNodeWithText("Save food").assertIsNotEnabled()
        type("Calories (kcal)", "400")
        type("Protein (g)", "12,5")
        type("Carbs (g)", "70")
        type("Fat (g)", "0")
        type("Sugar (g), optional", "a little")
        compose.onNodeWithText("Not a number").assertExists()
        compose.onNodeWithText("Save food").assertIsNotEnabled()
        field("Sugar (g), optional").performTextReplacement("")
        compose.onNodeWithText("Save food").performClick()

        // The log goes on with the new food chosen.
        await("195 kcal")
        assertTrue("new-food" in mizan.requests("POST /api/Meals/preview").last().body)
        val sent = mizan.requests("POST /api/Foods").single()
        assertEquals(
            """{"name":"Kolo","caloriesPer100g":400.0,"proteinPer100g":12.5,"carbsPer100g":70.0,"fatPer100g":0.0,""" +
                """"servingSize":100.0,"servingUnit":"g"}""",
            sent.body,
        )
        assertNotNull(sent.idempotencyKey)
    }

    @Test fun `a person changes their own food without losing what they did not touch, and deletes it`() {
        openFoods()
        compose.onNodeWithText("House granola").performClick()
        await("Log this food")
        compose.onNodeWithContentDescription("Change").performClick()
        await("Save food")
        field("Protein (g)").performScrollTo().performTextReplacement("11")
        compose.onNodeWithText("Save food").performClick()

        await("Log this food")
        assertEquals(
            """{"name":"House granola","caloriesPer100g":450.0,"proteinPer100g":11.0,"carbsPer100g":60.0,"fatPer100g":18.0,""" +
                """"sugarPer100g":21.5,"sodiumPer100g":120.0,"servingSize":40.0,"servingUnit":"g"}""",
            mizan.requests("PUT /api/Foods/granola").single().body,
        )

        mizan.foods.inPlan = "This food is in 1 meal plan. Remove it from that plan first."
        delete()
        await("This food is in 1 meal plan. Remove it from that plan first.")
        mizan.foods.inPlan = null
        delete()
        await("Search foods")
        compose.waitUntilDoesNotExist(hasText("House granola"), WAIT)
    }

    @Test fun `a person cannot change a food of the shared catalogue`() {
        openFoods()
        compose.onNodeWithText("White rice, cooked").performClick()
        await("ETB 120.00 per kg")
        scrollTo("Report a wrong price")
        compose.onNodeWithContentDescription("Change").assertDoesNotExist()
        compose.onNodeWithContentDescription("Delete").assertDoesNotExist()
    }

    private fun delete() {
        compose.onNodeWithContentDescription("Delete").performClick()
        await("Delete House granola?")
        // The dialog's button is the last one of that name.
        val buttons = compose.onAllNodes(hasText("Delete"))
        buttons[buttons.fetchSemanticsNodes().lastIndex].performClick()
    }

    private fun openFoods() {
        openToday()
        compose.onNodeWithContentDescription("More").performClick()
        await("Foods")
        compose.onNodeWithText("Foods").performScrollTo().performClick()
        await("White rice, cooked")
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

    private fun scrollTo(text: String, substring: Boolean = false) {
        compose.onNode(hasScrollToNodeAction()).performScrollToNode(hasText(text, substring = substring))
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
