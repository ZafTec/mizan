package com.zaftech.mizan

import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.ui.platform.LocalUriHandler
import androidx.compose.ui.platform.UriHandler
import androidx.compose.ui.semantics.SemanticsProperties
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.SemanticsMatcher
import androidx.compose.ui.test.assertIsOff
import androidx.compose.ui.test.assertIsOn
import androidx.compose.ui.test.hasAnyAncestor
import androidx.compose.ui.test.hasContentDescription
import androidx.compose.ui.test.hasScrollToNodeAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.isDialog
import androidx.compose.ui.test.isSelectable
import androidx.compose.ui.test.isToggleable
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.performScrollToNode
import androidx.compose.ui.test.performTouchInput
import androidx.compose.ui.test.swipeUp
import androidx.compose.ui.test.waitUntilAtLeastOneExists
import androidx.compose.ui.test.waitUntilDoesNotExist
import com.zaftech.mizan.auth.AuthRecord
import com.zaftech.mizan.auth.Tokens
import com.zaftech.mizan.ui.MizanRoot
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Before
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner

@OptIn(ExperimentalTestApi::class)
@RunWith(RobolectricTestRunner::class)
class ConnectionsStoryTest {
    @get:Rule val compose = createComposeRule()
    private val mizan = FakeMizan()
    private val opened = mutableListOf<String>()

    @Before fun openApp() {
        val services = Services(
            mizan.origin, mizan.origin,
            MemoryAuthStore(AuthRecord(Tokens("access-0", "refresh-0", Long.MAX_VALUE))),
            workoutFile(),
        )
        val links = object : UriHandler {
            override fun openUri(uri: String) {
                opened += uri
            }
        }
        compose.setContent {
            CompositionLocalProvider(LocalUriHandler provides links) {
                MizanRoot(services, google = { _, _ -> null }, openBrowser = { true })
            }
        }
        await(hasText("1,240"))
    }

    @After fun close() = mizan.close()

    @Test fun `a person takes access away from an assistant, then disconnects it`() {
        mizan.connections.assistant()
        mizan.households.home()
        open("Connected apps")
        await(hasText("Food and nutrition: read and change"))
        compose.onNodeWithText("Training: read").assertExists()
        compose.onNodeWithText("All households").assertExists()

        choose("Edit access")
        await(hasText("Save"))
        // It never held these, so they cannot be given here.
        compose.onNodeWithText("Body measurements").assertDoesNotExist()
        choose("Read", area = 0)
        choose("No access", area = 1)
        compose.onNode(isVertical).performTouchInput { swipeUp() }
        compose.onNodeWithText("Some households").performClick()
        await(hasText("Home"))
        compose.onNodeWithText("Home").performScrollTo().performClick()
        compose.onNodeWithText("Save").performClick()

        await(hasText("Food and nutrition: read"))
        gone(hasText("Training: read"))
        assertEquals(
            """{"scopes":["nutrition:read"],"householdMode":"selected","householdIds":["home"]}""",
            mizan.requests("PATCH /api/McpConnections/claude").single().body,
        )

        choose("Disconnect")
        answer("Disconnect")
        gone(hasText("Claude"))
    }

    @Test fun `an assistant keeps at least one permission`() {
        mizan.connections.assistant()
        open("Connected apps")
        choose("Edit access")
        await(hasText("Save"))
        choose("No access", area = 0)
        choose("No access", area = 1)
        compose.onNodeWithText("Keep at least one permission, or disconnect the app.").assertExists()
        compose.onNodeWithText("Save").performClick()
        assertEquals(0, mizan.requests("PATCH /api/McpConnections/claude").size)
    }

    @Test fun `the apps' use of the last month shows by tool`() {
        mizan.connections.assistant()
        open("Connected apps")
        await(hasText("Claude"))
        scrollTo(hasText("Usage"))
        compose.onNodeWithText("Usage").performClick()
        await(hasText("118 ms"))
        scrollTo(hasText("1 call"))
        compose.onNode(hasText("log_food") and hasText("1,040 calls")).assertExists()
    }

    @Test fun `a person reads how to add an assistant`() {
        open("Connected apps")
        await(hasText("No app is connected yet.", substring = true))
        compose.onNodeWithText("Add an app").performClick()
        await(hasText("${mizan.origin}/mcp"))
        compose.onNodeWithText("3. Sign in to Mizan when asked, and choose what Claude may do.").assertExists()
        compose.onNodeWithText("Claude Code").performScrollTo().performClick()
        await(hasText("claude mcp add --transport http mizan ${mizan.origin}/mcp"))
    }

    @Test fun `a chat in Telegram is connected, gets notifications and is disconnected`() {
        open("Telegram")
        await(hasText("Open Telegram"))
        compose.onNodeWithText("Open Telegram").performClick()
        await(hasText("Press Start in the chat", substring = true))
        await { opened == listOf("https://t.me/mizan_bot?start=c1") }

        mizan.connections.pressStart()
        await(hasText("Connected as @sara"))
        compose.onNodeWithText("Open Telegram").assertDoesNotExist()
        val notices = hasText("Notifications in Telegram") and isToggleable()
        compose.onNode(notices).assertIsOff().performClick()
        await { runCatching { compose.onNode(notices).assertIsOn() }.isSuccess }

        compose.onNodeWithText("Disconnect").performClick()
        answer("Disconnect")
        await(hasText("Open Telegram"))
        compose.onNodeWithText("Press Start in the chat", substring = true).assertDoesNotExist()
    }

    @Test fun `someone without Pro reads that the bot is part of it`() {
        mizan.connections.pro = false
        open("Telegram")
        await(hasText("Open Telegram"))
        compose.onNodeWithText("Open Telegram").performClick()
        await(hasText("The Telegram bot is part of Pro. Upgrade to connect a chat."))
        assertEquals(emptyList<String>(), opened)
    }

    private fun open(page: String) {
        compose.onNodeWithContentDescription("More").performClick()
        scrollTo(hasText("Settings"))
        compose.onNodeWithText("Settings").performClick()
        await(hasText("sara@example.test"))
        scrollTo(hasText(page))
        compose.onNodeWithText(page).performClick()
    }

    private fun choose(option: String) {
        await(hasContentDescription("Options for Claude"))
        compose.onNodeWithContentDescription("Options for Claude").performClick()
        await(hasText(option))
        compose.onNodeWithText(option).performClick()
    }

    /** Picks [level] in the first or second area. The choices scroll sideways, so what comes after them is brought up. */
    private fun choose(level: String, area: Int) {
        compose.onNodeWithText(if (area == 0) "Training" else "Households").performScrollTo()
        compose.onAllNodes(hasText(level) and isSelectable())[area].performClick()
    }

    /** Presses a button of the dialog, whose words the page may have as well. */
    private fun answer(button: String) = compose.onNode(hasText(button) and hasAnyAncestor(isDialog())).performClick()

    private fun scrollTo(matcher: SemanticsMatcher) {
        await(hasScrollToNodeAction())
        compose.waitUntil(WAIT) {
            runCatching { compose.onNode(hasScrollToNodeAction()).performScrollToNode(matcher) }.isSuccess
        }
    }

    private fun await(matcher: SemanticsMatcher) = compose.waitUntilAtLeastOneExists(matcher, WAIT)

    private fun await(condition: () -> Boolean) = compose.waitUntil(WAIT) {
        compose.waitForIdle()
        condition()
    }

    private fun gone(matcher: SemanticsMatcher) = compose.waitUntilDoesNotExist(matcher, WAIT)

    private companion object {
        const val WAIT = 10_000L
        val isVertical = SemanticsMatcher.keyIsDefined(SemanticsProperties.VerticalScrollAxisRange)
    }
}
