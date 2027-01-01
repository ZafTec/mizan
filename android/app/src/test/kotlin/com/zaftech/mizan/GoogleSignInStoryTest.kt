package com.zaftech.mizan

import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.assertIsEnabled
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.credentials.exceptions.GetCredentialCancellationException
import com.zaftech.mizan.auth.GooglePicker
import com.zaftech.mizan.auth.GoogleUnavailableException
import com.zaftech.mizan.auth.NoGoogleAccountException
import com.zaftech.mizan.auth.pkceChallenge
import com.zaftech.mizan.auth.signInFailure
import com.zaftech.mizan.ui.MizanRoot
import okhttp3.HttpUrl.Companion.toHttpUrl
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import java.time.ZoneId
import java.util.concurrent.atomic.AtomicInteger

@OptIn(ExperimentalTestApi::class)
@RunWith(RobolectricTestRunner::class)
class GoogleSignInStoryTest {
    @get:Rule val compose = createComposeRule()
    private val mizan = FakeMizan()
    private val opened = mutableListOf<String>()

    @After fun close() = mizan.close()

    private fun open(google: GooglePicker) {
        val services = Services("http://pages.example", mizan.origin, MemoryAuthStore(), workoutFile())
        compose.setContent { MizanRoot(services, google, openBrowser = opened::add) }
        shown("Continue with Google")
    }

    private fun shown(text: String) = compose.waitUntilAtLeastOneExists(hasText(text), WAIT)

    /** For what is not on the screen: the app's main thread runs only while the test waits for it. */
    private fun eventually(happened: () -> Boolean) = compose.waitUntil(WAIT) {
        compose.waitForIdle()
        happened()
    }

    @Test fun `a person picks their Google account and lands on today`() {
        val asked = mutableListOf<Pair<String, String>>()
        open { client, nonce ->
            asked += client to nonce
            "google-id-token"
        }
        compose.onNodeWithText("Continue with Google").performClick()
        shown("1,240")

        val (client, nonce) = asked.single()
        val form = "http://form/?${mizan.requests("POST /api/oauth/token").single().body}".toHttpUrl()
        assertEquals("web-client", client)
        assertEquals("mizan-android", form.queryParameter("client_id"))
        assertEquals("google-id-token", form.queryParameter("assertion"))
        assertEquals("the server can tell the token was made for this sign-in", nonce, pkceChallenge(form.queryParameter("code_verifier")!!))
        assertEquals(ZoneId.systemDefault().id, form.queryParameter("time_zone"))
        assertTrue("no web page takes part", opened.isEmpty())
    }

    @Test fun `closing the account sheet leaves the sign-in screen as it was`() {
        val asked = AtomicInteger()
        open { _, _ ->
            asked.incrementAndGet()
            null
        }
        compose.onNodeWithText("Continue with Google").performClick()
        eventually { asked.get() == 1 }
        shown("Continue with Google")

        compose.onNodeWithText("Continue with Google").assertIsEnabled()
        assertTrue(mizan.requests("POST /api/oauth/token").isEmpty())
    }

    @Test fun `without Google the person is pointed to their email, which the app takes itself`() {
        open { _, _ -> throw GoogleUnavailableException("no Play services") }
        compose.onNodeWithText("Continue with Google").performClick()
        shown(UNAVAILABLE)

        compose.onNodeWithText("Use email").performClick()
        shown("Password")
        assertTrue("no web page takes part", opened.isEmpty())
    }

    @Test fun `an app that Google does not accept says so, although Google calls it cancelled`() {
        open { _, _ -> throw signInFailure(GetCredentialCancellationException("[16] Account reauth failed."))!! }
        compose.onNodeWithText("Continue with Google").performClick()
        shown(UNAVAILABLE)
    }

    @Test fun `a person who closes the sheet is told nothing`() {
        for (words in listOf("activity is cancelled by the user.", "[16] Cancelled by user.", "User canceled the selector", null)) {
            assertNull(words, signInFailure(GetCredentialCancellationException(words)))
        }
    }

    @Test fun `a phone without a Google account is told so`() {
        open { _, _ -> throw NoGoogleAccountException() }
        compose.onNodeWithText("Continue with Google").performClick()
        shown("This phone has no Google account. Add one in Android's settings, or use email.")
    }

    @Test fun `Google switched off on the server is said before any account is asked for`() {
        mizan.googleClientId = null
        open { _, _ -> error("must not be asked") }
        compose.onNodeWithText("Continue with Google").performClick()
        shown(UNAVAILABLE)
    }

    private companion object {
        const val WAIT = 10_000L
        const val UNAVAILABLE = "Google sign-in is not available on this phone right now. Use email instead."
    }
}
