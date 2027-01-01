package com.zaftech.mizan

import android.Manifest
import android.app.AlarmManager
import android.app.Application
import android.app.NotificationManager
import android.content.Context
import android.content.Intent
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.assertIsNotEnabled
import androidx.compose.ui.test.getBoundsInRoot
import androidx.compose.ui.test.hasContentDescription
import androidx.compose.ui.test.hasScrollToNodeAction
import androidx.compose.ui.test.hasSetTextAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.compose.ui.test.onLast
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.performScrollToNode
import androidx.compose.ui.test.performTextInput
import androidx.compose.ui.test.performTextReplacement
import androidx.test.core.app.ApplicationProvider
import com.zaftech.mizan.auth.AuthRecord
import com.zaftech.mizan.auth.Tokens
import com.zaftech.mizan.cooking.CookAlert
import com.zaftech.mizan.cooking.CookReceiver
import com.zaftech.mizan.ui.MizanRoot
import java.io.File
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertTrue
import org.junit.Before
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.Shadows.shadowOf

@OptIn(ExperimentalTestApi::class)
@RunWith(RobolectricTestRunner::class)
class RecipesStoryTest {
    @get:Rule val compose = createComposeRule()
    private val app = ApplicationProvider.getApplicationContext<Application>()
    private val alarms = shadowOf(app.getSystemService(Context.ALARM_SERVICE) as AlarmManager)
    private val shown get() = shadowOf(app.getSystemService(NotificationManager::class.java)).allNotifications
    private val mizan = FakeMizan()
    private val kept = workoutFile()
    private val cooking = File(kept.path + "-cooking")
    private val io = oneAtATime()

    @Before fun allow() = shadowOf(app).grantPermissions(Manifest.permission.POST_NOTIFICATIONS)

    @After fun close() {
        CookAlert.watched = null
        mizan.close()
    }

    @Test fun `a person finds a recipe, pins it and logs a serving`() {
        openRecipes()
        field("Search by name or ingredient").performTextInput("muja")
        compose.waitUntilDoesNotExist(hasText("My stew"), WAIT)
        compose.onNodeWithText("Mujaddara").performClick()

        awaitIcon("Pin recipe")
        compose.onNodeWithContentDescription("Pin recipe").performClick()
        awaitIcon("Unpin recipe")
        scrollTo("For the top")
        scrollTo("Estimated, not in the source")
        scrollTo("food.example")
        compose.onNodeWithText("Log").performClick()

        await("195 kcal")
        assertTrue("mujaddara" in mizan.requests("POST /api/Meals/preview").last().body)
    }

    @Test fun `the page of a recipe stays still while its picture loads, and the title is under it`() {
        mizan.neverAnswers("GET /pictures/mujaddara.png")
        openRecipes()
        compose.onNodeWithText("Mujaddara").performClick()
        await("Lentils and rice under fried onions.")
        val place = compose.onNodeWithContentDescription("Loading").getBoundsInRoot()
        val title = compose.onNodeWithText("Mujaddara").getBoundsInRoot()
        assertTrue("$title is not under $place", title.top >= place.bottom)

        compose.waitUntil(WAIT) { compose.waitForIdle(); mizan.holds }
        mizan.letGo()
        compose.waitUntilDoesNotExist(hasContentDescription("Loading"), WAIT)
        assertEquals(title, compose.onNodeWithText("Mujaddara").getBoundsInRoot())
    }

    @Test fun `a picture that is gone stops loading and leaves the page as it was`() {
        mizan.recipes.pictureIsGone = true
        openRecipes()
        compose.onNodeWithText("Mujaddara").performClick()
        await("Lentils and rice under fried onions.")
        compose.waitUntilDoesNotExist(hasContentDescription("Loading"), WAIT)
        compose.onNodeWithText("Mujaddara").assertExists()
    }

    @Test fun `a person cooks a recipe, and its timer rings on a locked phone`() {
        val services = openRecipes()
        openCooking()
        await("Boil the lentils until they are soft.")
        compose.onNodeWithText("Step 1 of 3").assertExists()
        compose.onNodeWithText("Previous").assertIsNotEnabled()
        compose.onNodeWithText("Start a 20 min timer").performScrollTo().performClick()
        await("The 20 min timer runs")

        compose.onNodeWithText("Next").performClick()
        await("Step 2 of 3 · For the top")
        compose.onNodeWithContentDescription("Ingredients").performClick()
        await("Back to the step")
        compose.onNodeWithText("Brown lentils").assertExists()
        compose.onNodeWithText("Back to the step").performClick()

        // The phone is locked when the time comes.
        until { alarms.scheduledAlarms.size == 1 }
        val alarm = shadowOf(alarms.scheduledAlarms.single().operation).savedIntent
        ring(alarm)
        assertTrue(shown.isEmpty())
        CookAlert.watched = null
        ring(alarm)
        assertEquals("Time is up", shadowOf(shown.single()).contentTitle)
        assertEquals("20 min, Mujaddara", shadowOf(shown.single()).contentText)

        awaitIcon("Stop the timer of 20 min")
        compose.onNodeWithContentDescription("Stop the timer of 20 min").performClick()
        until { alarms.scheduledAlarms.isEmpty() }
        assertEquals(1, services.kitchen.state.value?.single()?.step)
    }

    @Test fun `cooking goes on where it was after Android stopped the app`() {
        openRecipes()
        openCooking()
        await("Boil the lentils until they are soft.")
        compose.onNodeWithText("Next").performClick()
        await("Step 2 of 3 · For the top")
        until { """"step":1""" in cooking.textOn(io) }

        // What a new process reads, and what its tapped notification opens.
        val again = services()
        until { again.kitchen.state.value?.singleOrNull()?.step == 1 }
        assertEquals("mujaddara", again.kitchen.state.value?.single()?.recipe?.id)
    }

    @Test fun `a tapped timer opens its recipe at the stove`() {
        val services = openRecipes()
        openCooking()
        await("Boil the lentils until they are soft.")
        compose.onNodeWithText("Next").performClick()
        await("Step 2 of 3 · For the top")
        compose.onNodeWithContentDescription("Back").performClick()
        await("Keep cooking")

        services.cookAsked.value = "mujaddara"
        await("Step 2 of 3 · For the top")
    }

    @Test fun `a person writes a recipe from a pasted method`() {
        openRecipes()
        compose.onNodeWithText("New recipe").performClick()
        await("Save recipe")
        type("Name", "Rice and salt")
        ingredient("rice", "White rice, cooked")
        type("g", "300")
        ingredient("Salt to taste", "Add “Salt to taste” as it is")
        scrollTo("Add a step")
        compose.onNodeWithText("Add a step").performClick()
        scrollToField("Step 1")
        field("Step 1").performTextInput("Boil the rice.\nTo finish:\nAdd the salt.")
        compose.onNodeWithText("Save recipe").performClick()

        await("Rice and salt")
        val sent = mizan.requests("POST /api/Recipes").single()
        assertNotNull(sent.idempotencyKey)
        listOf(
            """"foodId":"rice","ingredientText":"300 g White rice, cooked","amount":300.0,"unit":"g"""",
            """"ingredientText":"Salt to taste"""",
            """"text":"Add the salt.","section":"To finish"""",
            """"isPublic":false""",
        ).forEach { assertTrue("$it is not in ${sent.body}", it in sent.body) }
    }

    @Test fun `a person changes their recipe, weighs a batch of it and deletes it`() {
        openRecipes()
        compose.onNodeWithText("My stew").performClick()
        option("Change")
        await("Save recipe")
        field("Servings").performScrollTo().performTextReplacement("3")
        compose.onNodeWithText("Save recipe").performClick()
        await("3 servings")
        val sent = mizan.requests("PUT /api/Recipes/stew").single().body
        listOf(""""servings":3""", """"ingredientText":"300 g beef, cubed"""", """"text":"Brown the beef."""").forEach {
            assertTrue("$it is not in $sent", it in sent)
        }
        assertTrue("statedNutritionPerServing" !in sent && "clearStatedNutrition" !in sent)

        option("Use as ingredient")
        await("Finished batch (g)")
        field("Finished batch (g)").performTextInput("900")
        compose.onNodeWithText("Save ingredient").performClick()
        await("Saved as an ingredient. Find it by name when you log a meal.")
        assertEquals("""{"yieldGrams":900.0}""", mizan.requests("POST /api/Recipes/stew/preparation").single().body)

        option("Delete")
        await("Delete this recipe?")
        compose.onAllNodes(hasText("Delete")).onLast().performClick()
        await("Mujaddara")
        compose.waitUntilDoesNotExist(hasText("My stew"), WAIT)
    }

    private fun option(name: String) {
        awaitIcon("Options for My stew")
        compose.onNodeWithContentDescription("Options for My stew").performClick()
        await(name)
        compose.onNodeWithText(name).performClick()
    }

    private fun ingredient(search: String, choice: String) {
        scrollTo("Add an ingredient")
        compose.onNodeWithText("Add an ingredient").performClick()
        await("Search foods")
        field("Search foods").performTextInput(search)
        await(choice)
        compose.onNodeWithText(choice).performClick()
        await("Save recipe")
    }

    private fun openCooking() {
        compose.onNodeWithText("Mujaddara").performClick()
        await("Cook")
        compose.onNodeWithText("Cook").performClick()
    }

    /** Does what the alarm does when its time comes. */
    private fun ring(alarm: Intent) = CookReceiver().onReceive(app, alarm)

    private fun services() = Services(
        mizan.origin, mizan.origin,
        MemoryAuthStore(AuthRecord(Tokens("access-0", "refresh-0", Long.MAX_VALUE))),
        kept,
        io = io,
        cookAlert = CookAlert(app).also { it.createChannel() },
    )

    private fun openRecipes(): Services {
        val services = services()
        compose.setContent { MizanRoot(services, google = { _, _ -> null }, openBrowser = { true }) }
        await("1,240")
        compose.openFromMore("Food", "Recipes")
        await("My stew")
        return services
    }

    private fun scrollTo(text: String) = compose.onNode(hasScrollToNodeAction()).performScrollToNode(hasText(text))
    private fun scrollToField(label: String) =
        compose.onNode(hasScrollToNodeAction()).performScrollToNode(hasSetTextAction() and hasText(label))

    private fun await(text: String) = compose.waitUntilAtLeastOneExists(hasText(text), WAIT)
    private fun awaitIcon(name: String) = compose.waitUntilAtLeastOneExists(hasContentDescription(name), WAIT)
    private fun field(label: String) = compose.onNode(hasSetTextAction() and hasText(label))
    private fun type(label: String, text: String) {
        scrollToField(label)
        field(label).performTextInput(text)
    }

    private fun until(happened: () -> Boolean) {
        val end = System.nanoTime() + 10_000_000_000
        while (!happened()) {
            check(System.nanoTime() < end) { "It did not happen." }
            Thread.sleep(20)
        }
    }

    private companion object {
        const val WAIT = 15_000L
    }
}
