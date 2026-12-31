package com.zaftech.mizan

import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.assertIsOff
import androidx.compose.ui.test.assertIsOn
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasScrollToNodeAction
import androidx.compose.ui.test.hasSetTextAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.isToggleable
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
import org.junit.Assert.assertNotNull
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner

@OptIn(ExperimentalTestApi::class)
@RunWith(RobolectricTestRunner::class)
class ShoppingStoryTest {
    @get:Rule
    val compose = createComposeRule()

    private val mizan = FakeMizan()

    @After
    fun stop() = mizan.close()

    @Test
    fun `a tick without a connection shows at once and is sent when the connection is back`() {
        openList()
        mizan.shopping.offline = true

        row("Red lentils").performClick()
        await("No connection. Your ticks are kept and sent when it is back.")
        scrollTo("Red lentils")
        row("Red lentils").assertIsOn()

        mizan.shopping.offline = false
        compose.waitUntilDoesNotExist(hasText("No connection. Your ticks are kept and sent when it is back."), WAIT)
        compose.onNodeWithContentDescription("Back").performClick()
        await("1 left of 2")
    }

    @Test
    fun `what is left to pay follows a tick, also when the signal drops in between`() {
        openList()
        mizan.shopping.lostReads = 1

        row("Red lentils").performClick()
        scrollTo("ETB 390.00")
    }

    @Test
    fun `a tick that Mizan refuses is taken back with the reason`() {
        openList()
        mizan.shopping.refuses = "onions"

        scrollTo("Onions")
        row("Onions").performClick()
        await("This item is not on the list any more.")
        scrollTo("Onions")
        row("Onions").assertIsOff()
    }

    @Test
    fun `a person makes a list, fills it, says what they paid and clears the basket`() {
        openLists()
        compose.onNodeWithText("New list").performClick()
        await("Create list")
        field("Name").performTextInput("Friday dinner")
        compose.onNodeWithText("Create list").performClick()

        await("Unit")
        add("Tomatoes")
        add("Bread")
        assertNotNull(mizan.requests("POST /api/ShoppingLists/list-1/items").first().idempotencyKey)
        compose.onNodeWithContentDescription("Back").performClick()

        await("Friday dinner")
        option("Tomatoes", "Enter what you paid")
        await("Paid for Tomatoes")
        field("You paid (ETB)").performTextInput("45")
        compose.onNodeWithText("Save price").performClick()
        await("Friday dinner")
        scrollTo("Bread")
        row("Bread").performClick()
        await("Everything is in the basket.")

        option("Friday dinner", "Clear the basket")
        await("What you entered a price for stays.", substring = true)
        compose.onNodeWithText("Clear").performClick()
        compose.waitUntilDoesNotExist(hasText("Bread"), WAIT)
        scrollTo("Tomatoes")
        row("Tomatoes").assertIsOn()
        assertEquals("""{"price":45.0}""", mizan.requests("PUT /api/ShoppingLists/items/item-0/paid").single().body)
    }

    private fun openLists() {
        val services = Services(
            mizan.origin, mizan.origin,
            MemoryAuthStore(AuthRecord(Tokens("access-0", "refresh-0", Long.MAX_VALUE))),
            workoutFile(),
        )
        compose.setContent { MizanRoot(services, google = { _, _ -> null }, openBrowser = { true }) }
        await("1,240")
        compose.onNodeWithContentDescription("More").performClick()
        await("Recipes")
        scrollTo("Shopping lists")
        compose.onNodeWithText("Shopping lists").performScrollTo().performClick()
        await("This week")
    }

    private fun openList() {
        openLists()
        compose.onNodeWithText("This week").performClick()
        await("Add item")
        scrollTo("Red lentils")
    }

    private fun add(name: String) {
        field("Name").performTextInput(name)
        compose.onNode(hasText("Add item") and hasClickAction()).performClick()
        await("Added: $name")
    }

    private fun option(of: String, name: String) {
        compose.onNodeWithContentDescription("Options for $of").performClick()
        await(name)
        compose.onNodeWithText(name).performClick()
    }

    private fun row(name: String) = compose.onNode(isToggleable() and hasText(name))
    private fun field(label: String) = compose.onNode(hasSetTextAction() and hasText(label))
    private fun scrollTo(text: String) {
        compose.waitUntil(WAIT) {
            runCatching { compose.onNode(hasScrollToNodeAction()).performScrollToNode(hasText(text)) }.isSuccess
        }
    }

    private fun await(text: String, substring: Boolean = false) =
        compose.waitUntilAtLeastOneExists(hasText(text, substring = substring), WAIT)

    private companion object {
        const val WAIT = 15_000L
    }
}
