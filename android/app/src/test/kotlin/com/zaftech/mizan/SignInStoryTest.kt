package com.zaftech.mizan

import com.zaftech.mizan.auth.Auth
import com.zaftech.mizan.auth.AuthRecord
import com.zaftech.mizan.auth.Session
import com.zaftech.mizan.auth.SignInException
import com.zaftech.mizan.auth.SignedOutException
import com.zaftech.mizan.auth.Tokens
import com.zaftech.mizan.auth.pkceChallenge
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.async
import kotlinx.coroutines.awaitAll
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.runBlocking
import okhttp3.HttpUrl.Companion.toHttpUrl
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Assert.assertThrows
import org.junit.Assert.assertTrue
import org.junit.Test
import java.net.URLEncoder
import java.time.LocalDate

class SignInStoryTest {
    private val mizan = FakeMizan()
    private val store = MemoryAuthStore()
    private val expired = AuthRecord(Tokens("access-0", "refresh-0", expiresAtMillis = 0))

    @After fun close() = mizan.close()

    private fun services() = Services(PUBLIC_ORIGIN, mizan.origin, store, workoutFile())

    private fun redirect(state: String?, issuer: String = "$PUBLIC_ORIGIN/api", rest: String = "code=c-1") =
        "${Auth.REDIRECT_URI}?$rest&state=$state&iss=${URLEncoder.encode(issuer, "UTF-8")}"

    @Test fun `a person signs in through the browser`() = runBlocking {
        val auth = services().auth
        val address = auth.begin().toHttpUrl()

        assertEquals("/api/oauth/authorize", address.encodedPath)
        assertEquals("mizan-android", address.queryParameter("client_id"))
        assertEquals("$PUBLIC_ORIGIN/api", address.queryParameter("resource"))
        assertEquals("S256", address.queryParameter("code_challenge_method"))
        val verifier = store.record.pending!!.verifier
        assertEquals(pkceChallenge(verifier), address.queryParameter("code_challenge"))

        auth.complete(redirect(address.queryParameter("state")))

        assertEquals(Session.SignedIn, auth.session.value)
        assertTrue(mizan.requests("POST /api/oauth/token").single().body.contains("code_verifier=$verifier"))
        assertNull("the verifier is used once", store.record.pending)
    }

    @Test fun `an answer for another sign-in, from another server, or a refusal does not sign in`() = runBlocking {
        val auth = services().auth
        auth.begin()
        assertThrows(SignInException::class.java) { runBlocking { auth.complete(redirect("someone-elses")) } }
        assertThrows(SignInException::class.java) {
            runBlocking { auth.complete(redirect(store.record.pending!!.state, issuer = "https://evil.example/api")) }
        }
        auth.begin()
        assertThrows(SignInException::class.java) {
            runBlocking { auth.complete(redirect(store.record.pending!!.state, rest = "error=access_denied")) }
        }

        assertEquals(Session.SignedOut, auth.session.first { it != Session.Loading })
        assertTrue(mizan.requests("POST /api/oauth/token").isEmpty())
    }

    @Test fun `requests that find the token expired together refresh it once`() = runBlocking {
        store.record = expired
        val api = services().api
        val today = LocalDate.of(2026, 12, 28)

        List(12) { async(Dispatchers.Default) { api.diary(today) } }.awaitAll()

        assertEquals(1, mizan.requests("POST /api/oauth/token").size)
        assertEquals("refresh-1", store.record.tokens!!.refresh)
    }

    @Test fun `a token the server ended early is replaced and the request sent again`() = runBlocking {
        store.record = AuthRecord(Tokens("ended", "refresh-0", Long.MAX_VALUE))
        services().api.diary(LocalDate.of(2026, 12, 28))
        assertEquals(listOf("Bearer ended", "Bearer access-1"), mizan.requests("GET /api/Meals").map { it.bearer })
    }

    @Test fun `a connection removed on the web returns the app to sign-in`() = runBlocking {
        store.record = AuthRecord(Tokens("access-0", "used-before", 0))
        val services = services()
        assertThrows(SignedOutException::class.java) { runBlocking { services.api.diary(LocalDate.now()) } }
        assertEquals(Session.SignedOut, services.auth.session.value)
        assertNull(store.record.tokens)
    }

    @Test fun `being offline does not sign a person out`() = runBlocking {
        store.record = expired
        val auth = services().auth
        auth.session.first { it == Session.SignedIn }
        mizan.close()
        assertThrows(java.io.IOException::class.java) { runBlocking { auth.accessToken() } }
        assertEquals(Session.SignedIn, auth.session.value)
        assertEquals("refresh-0", store.record.tokens!!.refresh)
    }

    @Test fun `signing out forgets the tokens and ends them on the server`() = runBlocking {
        store.record = expired
        val auth = services().auth
        auth.signOut()
        assertEquals(AuthRecord(), store.record)
        assertTrue(mizan.requests("POST /api/oauth/revoke").single().body.contains("token=refresh-0"))
    }

    private companion object {
        const val PUBLIC_ORIGIN = "http://pages.example"
    }
}
