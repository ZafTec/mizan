package com.zaftech.mizan

import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.assertIsEnabled
import androidx.compose.ui.test.assertIsNotEnabled
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasSetTextAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.isToggleable
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.performTextReplacement
import com.zaftech.mizan.ui.MizanRoot
import kotlinx.serialization.json.Json
import kotlinx.serialization.json.jsonObject
import kotlinx.serialization.json.jsonPrimitive
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Before
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import java.time.ZoneId

@OptIn(ExperimentalTestApi::class)
@RunWith(RobolectricTestRunner::class)
class EmailSignInStoryTest {
    @get:Rule val compose = createComposeRule()
    private val mizan = FakeMizan()
    private val opened = mutableListOf<String>()

    @Before fun open() {
        val services = Services("http://pages.example", mizan.origin, MemoryAuthStore(), workoutFile())
        compose.setContent { MizanRoot(services, google = { _, _ -> null }, openBrowser = opened::add) }
        shown("Use email")
    }

    @After fun close() = mizan.close()

    private fun shown(text: String) = compose.waitUntilAtLeastOneExists(hasText(text, substring = true), 10_000L)

    private fun button(text: String) = compose.onNode(hasText(text) and hasClickAction())

    private fun fill(field: String, text: String) =
        compose.onNode(hasText(field) and hasSetTextAction()).performScrollTo().performTextReplacement(text)

    private fun sent(line: String, field: String) = mizan.requests(line).map {
        Json.parseToJsonElement(it.body).jsonObject.getValue(field).jsonPrimitive.content
    }

    @Test fun `a person makes an account, confirms their email and lands on today`() {
        button("Create an account").performClick()
        shown("At least 10 characters.")
        fill("Email", " sam@example.test ")
        fill("Password", "too short")
        compose.onNode(isToggleable()).performScrollTo().performClick()
        button("Create an account").assertIsNotEnabled()
        fill("Password", PASSWORD)
        button("Create an account").assertIsEnabled().performClick()
        shown("We sent a link to sam@example.test.")
        assertEquals(listOf(ZoneId.systemDefault().id), sent("POST /api/Auth/register", "timeZoneId"))

        button("I've confirmed, sign in").performClick()
        shown("Confirm your email address before signing in.")
        button("Send the link again").performClick()
        shown("A new link is on its way.")
        assertEquals(listOf("sam@example.test"), sent("POST /api/Auth/resend-verification", "email"))

        mizan.unconfirmed.clear()
        button("I've confirmed, sign in").performClick()
        shown("1,240")
        assertTrue("no web page takes part", opened.isEmpty())
    }

    @Test fun `an account needs agreement to the terms, which open in the browser`() {
        button("Create an account").performClick()
        fill("Email", "sam@example.test")
        fill("Password", PASSWORD)
        button("Create an account").assertIsNotEnabled()
        button("Terms of Service").performScrollTo().performClick()
        compose.waitUntil(10_000L) { opened.isNotEmpty() }
        assertEquals("https://zaftech.co/terms", opened.single())
    }

    @Test fun `someone who already has an account is told so, and signs in with what they typed`() {
        mizan.accounts["sam@example.test"] = PASSWORD
        button("Create an account").performClick()
        fill("Email", "sam@example.test")
        fill("Password", PASSWORD)
        compose.onNode(isToggleable()).performScrollTo().performClick()
        button("Create an account").performClick()
        shown("An account with that email already exists.")

        button("I already have an account").performScrollTo().performClick()
        shown("Forgot your password?")
        button("Sign in").performClick()
        shown("1,240")
    }

    @Test fun `a wrong password is refused and can be put right`() {
        mizan.accounts["sam@example.test"] = PASSWORD
        button("Use email").performClick()
        button("Sign in").assertIsNotEnabled()
        fill("Email", "sam@example.test")
        fill("Password", "not the password")
        button("Sign in").performClick()
        shown("Email or password is incorrect.")

        fill("Password", PASSWORD)
        button("Sign in").performClick()
        shown("1,240")
        assertEquals(listOf("mizan-android", "mizan-android"), sent("POST /api/oauth/password", "clientId"))
    }

    @Test fun `someone who never confirmed their email gets a new link where they sign in`() {
        mizan.accounts["sam@example.test"] = PASSWORD
        mizan.unconfirmed += "sam@example.test"
        button("Use email").performClick()
        fill("Email", "sam@example.test")
        fill("Password", PASSWORD)
        button("Sign in").performClick()
        shown("Send the link again")
        button("Send the link again").performScrollTo().performClick()
        shown("A new link is on its way.")
        assertEquals(listOf("sam@example.test"), sent("POST /api/Auth/resend-verification", "email"))
    }

    @Test fun `a forgotten password is reset from the app, with the address already typed`() {
        button("Use email").performClick()
        fill("Email", "sam@example.test")
        button("Forgot your password?").performScrollTo().performClick()
        shown("We'll email you a link to set a new one.")
        button("Send reset link").performClick()
        shown("If sam@example.test has an account, a link to set a new password is on its way.")
        assertEquals(listOf("sam@example.test"), sent("POST /api/Auth/forgot-password", "email"))

        button("Back to sign in").performClick()
        shown("Forgot your password?")
        compose.onNodeWithContentDescription("Back").performClick()
        shown("Continue with Google")
    }

    private companion object {
        const val PASSWORD = "synthetic-long-password"
    }
}
