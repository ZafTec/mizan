package com.zaftech.mizan

import com.zaftech.mizan.auth.Auth
import com.zaftech.mizan.auth.AuthRecord
import com.zaftech.mizan.auth.Session
import com.zaftech.mizan.auth.SignedOutException
import com.zaftech.mizan.auth.Tokens
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.async
import kotlinx.coroutines.awaitAll
import kotlinx.coroutines.flow.first
import kotlinx.coroutines.runBlocking
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Assert.assertThrows
import org.junit.Assert.assertTrue
import org.junit.Test
import java.time.LocalDate

class SignInStoryTest {
    private val mizan = FakeMizan()
    private val store = MemoryAuthStore()
    private val expired = AuthRecord(Tokens("access-0", "refresh-0", expiresAtMillis = 0))

    @After fun close() = mizan.close()

    private fun services() = Services("http://pages.example", mizan.origin, store, workoutFile())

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
}
