package com.zaftech.mizan

import com.zaftech.mizan.auth.AuthRecord
import com.zaftech.mizan.auth.Tokens
import com.zaftech.mizan.push.Place
import com.zaftech.mizan.push.PushSetup
import com.zaftech.mizan.push.PushTokens
import com.zaftech.mizan.push.placeOf
import kotlinx.coroutines.delay
import kotlinx.coroutines.runBlocking
import kotlinx.coroutines.withTimeout
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Before
import org.junit.Rule
import org.junit.Test
import org.junit.rules.TemporaryFolder
import java.io.File
import java.io.IOException

class PushStoryTest {
    @get:Rule val folder = TemporaryFolder()

    private val mizan = FakeMizan()
    private val phone = FakePhone()
    private val store = MemoryAuthStore(AuthRecord(Tokens("access-0", "refresh-0", Long.MAX_VALUE)))
    private lateinit var record: File

    @Before fun open() {
        record = File(folder.root, "push")
    }

    @After fun close() = mizan.close()

    private fun services() = Services("http://pages.example", mizan.origin, store, File(folder.root, "workout"), PushSetup(phone, record, "Pixel 9"))

    @Test fun `a signed-in phone registers, and again when its token is replaced`() = runBlocking {
        val services = services()
        until { registered().size == 1 }
        assertEquals("""{"token":"token-1","platform":"android","deviceName":"Pixel 9"}""", registered().single().body)

        phone.token = "token-2"
        services.push!!.renew()

        until { registered().size == 2 }
        assertTrue("token-2" in registered().last().body)
    }

    @Test fun `signing out stops the notifications of this account`() = runBlocking {
        val services = services()
        until { record.exists() && record.readText() == "phone-1" }

        services.signOut().join()

        until { !record.exists() }
        assertEquals(1, mizan.requests("DELETE /api/Devices/phone-1").size)
        assertNull("the token is useless to whoever still has it", phone.token)
    }

    @Test fun `a sign-in that ended while the phone was offline still ends the token, at the next start`() = runBlocking {
        phone.offline = true
        record.writeText("phone-1")
        store.record = AuthRecord()
        services()
        until { phone.refused > 0 }
        assertTrue(record.exists())

        phone.offline = false
        services()

        until { !record.exists() }
        assertNull(phone.token)
    }

    @Test fun `a phone nobody signed in on never asks for a token`() = runBlocking {
        store.record = AuthRecord()
        services().signOut().join()
        assertEquals(0, phone.asked)
        assertFalse(record.exists())
        assertTrue(registered().isEmpty())
    }

    @Test fun `a notification opens its page of Mizan and nothing else`() {
        val home = "https://mizan.example"
        val cases = mapOf(
            "/today" to Place.Today,
            "/" to Place.Today,
            "/meals/add" to Place.LogMeal,
            "$home/goal" to Place.Goal,
            "/achievements" to Place.Achievements,
            "/achievements?badge=first-meal" to Place.Badge("first-meal"),
            "/workouts" to Place.Workouts,
            "/body-measurements" to Place.Measurements,
            "/meal-plan/week-1?day=2026-12-29" to Place.Plan("week-1", "2026-12-29"),
            "/meal-plan/week-1" to Place.Plan("week-1", null),
            "/ingredients/teff" to Place.Food("teff"),
            "/recipes/shiro" to Place.Recipe("shiro"),
            "/recipes/add" to Place.Website("$home/recipes/add"),
            "/recipes/shiro/edit" to Place.Website("$home/recipes/shiro/edit"),
            "/meal-plan/shopping-list" to Place.Website("$home/meal-plan/shopping-list"),
            "/profile/household" to Place.Household,
            "/billing" to Place.Subscription,
            null to null,
            "https://evil.example/goal" to null,
            "//evil.example/goal" to null,
            "http://mizan.example/goal" to null,
            "https://mizan.example@evil.example/" to null,
            "javascript:alert(1)" to null,
            "intent://goal#Intent;end" to null,
        )
        cases.forEach { (link, place) -> assertEquals(link, place, placeOf(link, home)) }
    }

    private fun registered() = mizan.requests("POST /api/Devices")

    private suspend fun until(condition: () -> Boolean) = withTimeout(10_000) {
        while (!condition()) delay(10)
    }

    private class FakePhone : PushTokens {
        @Volatile var token: String? = "token-1"
        @Volatile var offline = false
        @Volatile var refused = 0
        @Volatile var asked = 0

        override suspend fun current(): String {
            asked++
            reach()
            return checkNotNull(token)
        }

        override suspend fun delete() {
            reach()
            token = null
        }

        private fun reach() {
            if (offline) {
                refused++
                throw IOException("offline")
            }
        }
    }
}
