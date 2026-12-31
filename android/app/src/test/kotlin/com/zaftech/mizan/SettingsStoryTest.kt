package com.zaftech.mizan

import androidx.activity.compose.LocalActivityResultRegistryOwner
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.SemanticsMatcher
import androidx.compose.ui.test.assertIsNotEnabled
import androidx.compose.ui.test.assertIsSelected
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
import androidx.compose.ui.test.waitUntilAtLeastOneExists
import com.zaftech.mizan.auth.AuthRecord
import com.zaftech.mizan.auth.Tokens
import com.zaftech.mizan.ui.MizanRoot
import com.zaftech.mizan.ui.theme.Theme
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Before
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner

@OptIn(ExperimentalTestApi::class)
@RunWith(RobolectricTestRunner::class)
class SettingsStoryTest {
    @get:Rule val compose = createComposeRule()
    private val mizan = FakeMizan()
    private val phone = workoutFile()
    private lateinit var services: Services

    @Before fun openSettings() {
        services = openApp()
        compose.setContent {
            CompositionLocalProvider(LocalActivityResultRegistryOwner provides PhoneApps) {
                MizanRoot(services, google = { _, _ -> null }, openBrowser = { true })
            }
        }
        await(hasText("1,240"))
        compose.onNodeWithContentDescription("More").performClick()
        await(hasScrollToNodeAction())
        press("Settings")
        await(hasText("sara@example.test"))
    }

    @After fun close() = mizan.close()

    @Test fun `a person changes their name`() {
        compose.onNodeWithContentDescription("Change name").performClick()
        compose.onNode(hasSetTextAction()).performTextReplacement("Sara T.")
        compose.onNodeWithText("Save").performClick()
        await(hasText("Sara T."))
        assertEquals("""{"name":"Sara T."}""", mizan.requests("PUT /api/Users/me").single().body)
    }

    @Test fun `a person changes their photo`() {
        compose.onNodeWithContentDescription("Change photo").performClick()
        await { mizan.requests("PUT /api/Users/me").size == 1 }
        assertEquals("""{"image":"${mizan.origin}/avatars/1.jpg"}""", mizan.requests("PUT /api/Users/me").single().body)
    }

    @Test fun `a person says where their day starts and where they shop`() {
        press("Time zone")
        await(hasText("Search a city"))
        compose.onNodeWithText("Search a city").performTextInput("addis")
        await(hasText("Addis Ababa"))
        compose.onNodeWithText("Addis Ababa").performClick()
        await(hasText("sara@example.test"))
        assertEquals("Africa/Addis_Ababa", mizan.timeZone)

        press("Price region")
        await(hasText("Nairobi"))
        compose.onNodeWithText("Nairobi").performClick()
        await(hasText("sara@example.test"))
        scrollTo(hasText("Nairobi, in KES"))
    }

    @Test fun `the theme that a person chose is there the next time`() {
        scrollTo(hasText("Dark"))
        compose.onNodeWithText("Dark").performClick()
        compose.onNodeWithText("Dark").assertIsSelected()

        await { openApp().themeChoice.theme.value == Theme.Dark }
    }

    @Test fun `a person signs a browser out`() {
        press("Signed-in browsers")
        await(hasText("Edge on Windows"))
        compose.onNodeWithText("Unknown browser").assertExists()
        compose.onNodeWithContentDescription("Sign out Edge on Windows").performClick()
        compose.onNodeWithText("Sign out").performClick()

        await { mizan.requests("DELETE /api/Auth/sessions/laptop").size == 1 }
        compose.waitUntil(WAIT) { compose.onAllNodes(hasText("Edge on Windows")).fetchSemanticsNodes().isEmpty() }
    }

    @Test fun `a new password signs the phone out, a wrong one does not`() {
        press("Change password")
        await(hasText("Current password"))
        compose.onNodeWithText("Current password").performTextInput("a wrong one")
        compose.onNodeWithText("New password").performTextInput("a longer new one")
        save("Change password")
        await(hasText("Current password is incorrect."))

        compose.onNodeWithText("Current password").performTextReplacement("the old one")
        save("Change password")
        await(hasText("Continue with Google"))
    }

    @Test fun `a person takes their data with them`() {
        press("Download everything you logged")
        await(hasText("Your data is saved in the file."))
        assertEquals("""{"meals":[]}""", PhoneApps.document!!.readText())
    }

    @Test fun `an account is deleted only after the word is typed`() {
        press("Delete account")
        await(hasText("Delete account permanently"))
        compose.onNodeWithText("Delete account permanently").assertIsNotEnabled()
        compose.onNodeWithText("Type DELETE to confirm").performTextInput("delete")
        compose.onNodeWithText("Delete account permanently").performClick()

        await(hasText("Continue with Google"))
        assertEquals(1, mizan.requests("DELETE /api/Auth/account").size)
    }

    /** The app as this phone starts it, with what the phone kept. */
    private fun openApp() = Services(
        mizan.origin, mizan.origin,
        MemoryAuthStore(AuthRecord(Tokens("access-0", "refresh-0", Long.MAX_VALUE))),
        phone,
    )

    private fun press(link: String) {
        scrollTo(hasText(link))
        compose.onNodeWithText(link).performClick()
    }

    /** The button has the title's words, and comes after it. */
    private fun save(title: String) {
        val named = compose.onAllNodes(hasText(title))
        named[named.fetchSemanticsNodes().lastIndex].performClick()
    }

    /** A page that comes back shows its last answer until the new one is there. */
    private fun scrollTo(node: SemanticsMatcher) = compose.waitUntil(WAIT) {
        runCatching { compose.onNode(hasScrollToNodeAction()).performScrollToNode(node) }.isSuccess
    }

    private fun await(node: SemanticsMatcher) = compose.waitUntilAtLeastOneExists(node, WAIT)

    /** What the phone sends needs its main thread more than once. */
    private fun await(condition: () -> Boolean) = compose.waitUntil(WAIT) {
        compose.waitForIdle()
        condition()
    }

    private companion object {
        const val WAIT = 10_000L
    }
}
