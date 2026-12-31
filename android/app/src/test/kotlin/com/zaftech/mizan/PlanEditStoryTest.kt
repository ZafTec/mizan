package com.zaftech.mizan

import androidx.compose.ui.semantics.SemanticsActions
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.SemanticsMatcher
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasContentDescription
import androidx.compose.ui.test.hasScrollToNodeAction
import androidx.compose.ui.test.hasSetTextAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.compose.ui.test.onFirst
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.performScrollToNode
import androidx.compose.ui.test.performSemanticsAction
import androidx.compose.ui.test.performTextInput
import androidx.compose.ui.test.performTextReplacement
import com.zaftech.mizan.api.ApplyPlanTemplate
import com.zaftech.mizan.api.ChangeMealPlan
import com.zaftech.mizan.api.DraftMealPlan
import com.zaftech.mizan.api.MizanJson
import com.zaftech.mizan.api.NewMealPlan
import com.zaftech.mizan.api.NewPlanTemplate
import com.zaftech.mizan.api.SavePlanEntry
import com.zaftech.mizan.api.SavePrepSession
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
class PlanEditStoryTest {
    @get:Rule
    val compose = createComposeRule()

    private val mizan = FakeMizan()

    @After
    fun stop() = mizan.close()

    @Test
    fun `a person makes an empty plan with a budget that can pay for it`() {
        newPlan()
        type("Name, optional", "Fasting week")
        type("Days", "5")
        type("A week", "500")
        scrollFormTo("This budget is not enough.")
        press("Use ETB 900.00")
        scrollFormTo("This budget is enough.")
        press("Create plan")

        await("Add to this day")
        val new = sent<NewMealPlan>("POST /api/MealPlans")
        assertEquals(listOf("Fasting week", 5, 900.0), listOf(new.name, new.durationDays, new.rules.weeklyBudget))
    }

    @Test
    fun `a person shares a new plan with their household`() {
        mizan.households.home()
        newPlan()
        press("Share with Home")
        press("Create plan")
        await("Add to this day")
        assertEquals("home", sent<NewMealPlan>("POST /api/MealPlans").householdId)
    }

    @Test
    fun `a person starts a plan from a template and deletes one of their own`() {
        newPlan()
        press("From a template")
        await("Fasting week")
        compose.onNodeWithContentDescription("Options for First week").assertDoesNotExist()
        compose.onNodeWithContentDescription("Options for Fasting week").performScrollTo().performClick()
        await("Delete")
        compose.onNodeWithText("Delete").performClick()
        await("Delete Fasting week?")
        compose.onNodeWithText("Delete").performClick()
        compose.waitUntilDoesNotExist(hasText("Fasting week"), WAIT)

        press("First week")
        press("Create plan")
        await("Add to this day")
        assertEquals(1, sent<ApplyPlanTemplate>("POST /api/MealPlans/templates/theirs/apply").people)
    }

    @Test
    fun `the assistant drafts a plan, or says why it cannot`() {
        mizan.plans.cannotDraft = "Add a few foods first."
        newPlan()
        press("By the assistant")
        type("Your wishes, optional", "No fish")
        press("Write a draft")
        await("Add a few foods first.")

        mizan.plans.cannotDraft = null
        press("Write a draft")
        await("Your draft")
        val asked = mizan.requests("POST /api/MealPlans/generate").map { MizanJson.decodeFromString<DraftMealPlan>(it.body) }
        assertEquals(listOf("No fish", "No fish"), asked.map { it.preference })
    }

    @Test
    fun `a person changes the rules of a plan`() {
        openPlan()
        option("Cutting week", "Change plan")
        await("Save changes")
        type("Name, optional", "Lighter week")
        press("Keto")
        press("Cook in batches")
        await("Pick at least one cooking day.")
        press("Day 2")
        compose.onNodeWithContentDescription("Add to Forbidden foods").performScrollTo().performClick()
        find("White rice, cooked")
        scrollFormTo("White rice, cooked")
        press("Save changes")

        // The form shows the name too, and its button changes its words as soon as it saves.
        compose.waitUntilDoesNotExist(hasText("Name, optional"), WAIT)
        await("Lighter week")
        val change = sent<ChangeMealPlan>("PUT /api/MealPlans/week")
        assertEquals(
            listOf("Lighter week", "Keto", "Batch", listOf(1), listOf("rice")),
            with(change.rules) { listOf(change.name, macroMode, prepStyle, batchDays, forbiddenFoodIds) },
        )
    }

    @Test
    fun `a person adds a food to a day, changes it and removes it`() {
        openPlan()
        scrollTo("Add to this day")
        compose.onNodeWithText("Add to this day").performClick()
        await("Add to the plan")
        press("Pick a food or a recipe")
        find("White rice, cooked")
        type("Amount in grams", "150")
        press("Add to plan")

        scrollTo("Lunch")
        scrollTo("150 g", substring = true)
        val added = sent<SavePlanEntry>("POST /api/MealPlans/week/entries")
        assertEquals(SavePlanEntry(1, "LUNCH", "Food", foodId = "rice", grams = 150.0), added)

        option("White rice, cooked", "Change")
        await("Change entry")
        type("Amount in grams", "200")
        press("Save changes")
        scrollTo("200 g", substring = true)

        option("White rice, cooked", "Remove")
        await("Remove White rice, cooked?")
        compose.onNodeWithText("Remove").performClick()
        compose.waitUntilDoesNotExist(hasText("Remove White rice, cooked?"), WAIT)
        scrollTo("Dinner")
        compose.waitUntilDoesNotExist(hasText("White rice, cooked"), WAIT)
    }

    @Test
    fun `a person adds a cooking session and removes it`() {
        openPlan()
        scrollToAction("Add a cooking session")
        compose.onNodeWithContentDescription("Add a cooking session").performClick()
        type("Title", "Bread")
        press("Add to plan")
        scrollTo("Bread")
        assertEquals(SavePrepSession(1, "Bread", null), sent<SavePrepSession>("POST /api/MealPlans/week/prep-sessions"))

        option("Bread", "Remove")
        await("Remove Bread?")
        compose.onNodeWithText("Remove").performClick()
        compose.waitUntilDoesNotExist(hasText("Bread"), WAIT)
        scrollTo("Stew for the week")
    }

    @Test
    fun `a plan over its budget offers a cheaper food, which can be taken back`() {
        mizan.plans.overBudget = true
        openPlan()
        scrollTo("Rice for Oats")
        compose.onNodeWithText("Swap").performClick()
        scrollTo("Oats is now Rice.")
        compose.onNodeWithText("Undo").performClick()
        scrollTo("Rice for Oats")

        val back = MizanJson.decodeFromString<SavePlanEntry>(mizan.requests("PUT /api/MealPlans/week/entries/oats").last().body)
        assertEquals(SavePlanEntry(1, "BREAKFAST", "Food", foodId = "food-1", grams = 80.0, prepSessionId = "batch"), back)
    }

    @Test
    fun `a trainer saves a plan as a template`() {
        mizan.roles = """["user","trainer"]"""
        openPlan()
        option("Cutting week", "Save as template")
        await("Save template")
        compose.onNodeWithText("Save template").performClick()
        await("Saved as the template “Cutting week”.")

        val template = sent<NewPlanTemplate>("POST /api/MealPlans/templates")
        assertEquals(listOf("Stew for the week"), template.prepSessions.map { it.title })
        assertEquals(
            mapOf("recipe-1" to null, "food-1" to 0, "Coffee with Hana" to null),
            template.entries.associate { (it.recipeId ?: it.foodId ?: it.text) to it.prepSessionIndex },
        )
    }

    private inline fun <reified T> sent(request: String): T = MizanJson.decodeFromString(mizan.requests(request).first().body)

    private fun plans() {
        val services = Services(
            mizan.origin, mizan.origin,
            MemoryAuthStore(AuthRecord(Tokens("access-0", "refresh-0", Long.MAX_VALUE))),
            workoutFile(),
        )
        compose.setContent { MizanRoot(services, google = { _, _ -> null }, openBrowser = { true }) }
        await("1,240")
        compose.onNodeWithContentDescription("More").performClick()
        await("Recipes")
        scrollTo("Meal plans")
        compose.onNodeWithText("Meal plans").performClick()
        await("Cutting week")
    }

    private fun newPlan() {
        plans()
        compose.onNodeWithText("New plan").performClick()
        await("Create plan")
    }

    private fun openPlan() {
        plans()
        compose.onNodeWithText("Cutting week").performClick()
        scrollTo("Breakfast")
    }

    private fun option(of: String, name: String) {
        if (of != "Cutting week") scrollToAction("Options for $of")
        compose.onNodeWithContentDescription("Options for $of").performClick()
        await(name)
        compose.onNode(hasText(name) and hasClickAction()).performClick()
    }

    private fun find(food: String) {
        await("Search foods", substring = true)
        compose.onNode(hasSetTextAction()).performTextInput(food)
        compose.waitUntilAtLeastOneExists(hasText(food) and hasSetTextAction().not(), WAIT)
        compose.onAllNodes(hasText(food) and hasSetTextAction().not()).onFirst().performClick()
    }

    private fun type(field: String, text: String) {
        val node = hasSetTextAction() and hasText(field)
        compose.waitUntilAtLeastOneExists(node, WAIT)
        compose.onNode(node).performScrollTo().performTextReplacement(text)
    }

    /** By its action, because a button of the bottom bar can lie over what was scrolled to. */
    private fun press(text: String) {
        val node = hasText(text) and hasClickAction()
        compose.waitUntilAtLeastOneExists(node, WAIT)
        compose.onNode(node).performSemanticsAction(SemanticsActions.OnClick)
    }

    private fun scrollFormTo(text: String) {
        await(text)
        compose.onNodeWithText(text).performScrollTo()
    }

    private fun scrollTo(text: String, substring: Boolean = false) = scroll(hasText(text, substring))
    private fun scrollToAction(description: String) = scroll(hasContentDescription(description))
    private fun scroll(to: SemanticsMatcher) = compose.waitUntil(WAIT) {
        runCatching { compose.onNode(hasScrollToNodeAction()).performScrollToNode(to) }.isSuccess
    }

    private fun await(text: String, substring: Boolean = false) =
        compose.waitUntilAtLeastOneExists(hasText(text, substring), WAIT)

    private companion object {
        const val WAIT = 15_000L
    }
}
