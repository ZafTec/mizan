package com.zaftech.mizan

import android.Manifest
import android.app.AlarmManager
import android.app.Application
import android.app.NotificationManager
import android.content.Context
import android.content.Intent
import androidx.compose.runtime.CompositionLocalProvider
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.lifecycle.Lifecycle
import androidx.lifecycle.LifecycleOwner
import androidx.lifecycle.LifecycleRegistry
import androidx.lifecycle.compose.LocalLifecycleOwner
import androidx.test.core.app.ApplicationProvider
import com.zaftech.mizan.ui.theme.MizanTheme
import com.zaftech.mizan.ui.workouts.SessionActions
import com.zaftech.mizan.ui.workouts.SessionEnd
import com.zaftech.mizan.ui.workouts.SessionScreen
import com.zaftech.mizan.workouts.RestTimer
import org.junit.Assert.assertNotNull
import org.junit.Assert.assertNull
import org.junit.Rule
import com.zaftech.mizan.auth.AuthRecord
import com.zaftech.mizan.auth.Tokens
import com.zaftech.mizan.workouts.DraftExercise
import com.zaftech.mizan.workouts.DraftSet
import com.zaftech.mizan.workouts.RestAlert
import com.zaftech.mizan.workouts.RestReceiver
import com.zaftech.mizan.workouts.emptyDraft
import com.zaftech.mizan.workouts.toggleSet
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Before
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import org.robolectric.Shadows.shadowOf
import java.time.Duration
import java.time.Instant

@RunWith(RobolectricTestRunner::class)
class RestAlertStoryTest {
    @get:Rule val compose = createComposeRule()
    private val app = ApplicationProvider.getApplicationContext<Application>()
    private val alarms = shadowOf(app.getSystemService(Context.ALARM_SERVICE) as AlarmManager)
    private val shown get() = shadowOf(app.getSystemService(NotificationManager::class.java)).allNotifications
    private val mizan = FakeMizan()
    private lateinit var services: Services

    @Before fun open() {
        shadowOf(app).grantPermissions(Manifest.permission.POST_NOTIFICATIONS)
        val alert = RestAlert(app).also { it.createChannel() }
        val store = MemoryAuthStore(AuthRecord(Tokens(mizan.access, "refresh-0", Long.MAX_VALUE)))
        services = Services(mizan.origin, mizan.origin, store, workoutFile(), restAlert = alert)
        val sets = listOf(DraftSet("a", targetReps = 8), DraftSet("b", targetReps = 8))
        val bench = DraftExercise("e", "bench", "Bench press", "Strength", restSecondsMax = 90, sets = sets)
        services.workouts.start(emptyDraft().copy(exercises = listOf(bench)))
    }

    @After fun close() {
        RestAlert.watched = false
        mizan.close()
    }

    @Test fun `a locked phone says that the rest is over and what comes next`() {
        val now = Instant.now()
        services.workouts.update { it.toggleSet("e", "a", now) }
        until { alarms.scheduledAlarms.size == 1 }
        assertEquals(now.plusSeconds(90).toEpochMilli(), alarms.scheduledAlarms.single().triggerAtMs)

        ring()
        val notification = shown.single()
        assertEquals("Rest is over", shadowOf(notification).contentTitle)
        assertEquals("Next: Bench press", shadowOf(notification).contentText)
    }

    @Test fun `a rest that is skipped alerts nobody`() {
        services.workouts.update { it.toggleSet("e", "a", Instant.now()) }
        until { alarms.scheduledAlarms.size == 1 }
        services.workouts.update { it.copy(restTimer = null) }
        until { alarms.scheduledAlarms.isEmpty() }
    }

    @Test fun `the workout on the screen needs no notification`() {
        RestAlert.watched = true
        ring()
        assertTrue(shown.isEmpty())
    }

    @Test fun `a rest that ends behind a locked screen stays until the person is back`() {
        val screen = object : LifecycleOwner {
            override val lifecycle = LifecycleRegistry(this)
        }
        // Long enough for the first drawing of the screen, which may take a second or two.
        val rest = RestTimer(Instant.now().toString(), 5)
        var draft by mutableStateOf(emptyDraft().copy(restTimer = rest))
        val actions = SessionActions({}, { draft = it(draft) }, {}, {}, {}, {}, {})
        screen.lifecycle.currentState = Lifecycle.State.RESUMED
        compose.setContent {
            CompositionLocalProvider(LocalLifecycleOwner provides screen) {
                MizanTheme { SessionScreen(draft, null, emptyMap(), SessionEnd(), actions) }
            }
        }
        compose.runOnIdle { screen.lifecycle.currentState = Lifecycle.State.CREATED }
        Thread.sleep(Duration.between(Instant.now(), rest.endsAt).toMillis().coerceAtLeast(0) + 100)
        compose.mainClock.advanceTimeBy(5000)
        compose.runOnIdle { assertNotNull(draft.restTimer) }

        compose.runOnIdle { screen.lifecycle.currentState = Lifecycle.State.RESUMED }
        compose.mainClock.advanceTimeBy(2000)
        compose.runOnIdle { assertNull(draft.restTimer) }
    }

    /** Does what the alarm does when its time comes. */
    private fun ring() {
        val intent = alarms.scheduledAlarms.firstOrNull()?.let { shadowOf(it.operation).savedIntent }
        RestReceiver().onReceive(app, intent ?: Intent())
    }

    private fun until(happened: () -> Boolean) {
        val end = System.nanoTime() + 10_000_000_000
        while (!happened()) {
            check(System.nanoTime() < end) { "It did not happen." }
            Thread.sleep(20)
        }
    }
}
