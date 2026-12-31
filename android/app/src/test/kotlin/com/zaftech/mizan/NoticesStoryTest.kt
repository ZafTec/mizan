package com.zaftech.mizan

import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.SemanticsMatcher
import androidx.compose.ui.test.assertIsOff
import androidx.compose.ui.test.assertIsOn
import androidx.compose.ui.test.hasContentDescription
import androidx.compose.ui.test.hasScrollToNodeAction
import androidx.compose.ui.test.hasSetTextAction
import androidx.compose.ui.test.hasStateDescription
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.isToggleable
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.performScrollToNode
import androidx.compose.ui.test.performTextInput
import androidx.compose.ui.test.performTextReplacement
import com.zaftech.mizan.api.ChangeNoticeChoices
import com.zaftech.mizan.api.ChangeNoticeKind
import com.zaftech.mizan.api.ChangeReminder
import com.zaftech.mizan.api.MizanJson
import com.zaftech.mizan.api.NewReminder
import com.zaftech.mizan.api.ReminderSchedule
import com.zaftech.mizan.auth.AuthRecord
import com.zaftech.mizan.auth.Tokens
import com.zaftech.mizan.push.Place
import com.zaftech.mizan.ui.MizanRoot
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNotNull
import org.junit.Before
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner

@OptIn(ExperimentalTestApi::class)
@RunWith(RobolectricTestRunner::class)
class NoticesStoryTest {
    @get:Rule val compose = createComposeRule()
    private val mizan = FakeMizan()
    private lateinit var services: Services
    private val opened = mutableListOf<String>()

    @Before fun openSignedIn() {
        services = Services(
            mizan.origin, mizan.origin,
            MemoryAuthStore(AuthRecord(Tokens("access-0", "refresh-0", Long.MAX_VALUE))),
            workoutFile(),
        )
        compose.setContent { MizanRoot(services, google = { _, _ -> null }, openBrowser = { opened += it; true }) }
        await(hasText("1,240"))
    }

    @After fun close() = mizan.close()

    @Test fun `a person sees that something is new, and opens what it is about`() {
        await(hasContentDescription("Notifications, 2 unread"))
        compose.onNodeWithContentDescription("Notifications, 2 unread").performClick()
        val reached = hasText("Goal reached") and hasStateDescription("Unread")
        await(reached)
        compose.onNodeWithText("Protein: 150 g", useUnmergedTree = true).assertExists()
        compose.onNode(reached).performClick()

        await(hasText("Save goal"))
        await { mizan.requests("POST /api/Notifications/goal/read").size == 1 }
        compose.onNodeWithContentDescription("Back").performClick()
        await(hasText("Goal reached") and hasStateDescription("Read"))

        compose.onNodeWithContentDescription("Mark all read").performClick()
        await(hasText("A year for the price of ten months") and hasStateDescription("Read"))
        compose.onNodeWithContentDescription("Back").performClick()
        await(hasContentDescription("Notifications"))
    }

    @Test fun `a badge takes two lines, and those of one day share a row`() {
        mizan.notices.earns("2026-12-01T10:00:00Z", "first-meal" to "First Meal")
        mizan.notices.earns("2026-12-03T10:00:00Z", "century-club" to "Century Club", "gold-badge" to "Gold Badge")
        compose.onNodeWithContentDescription("Notifications", substring = true).performClick()
        val day = hasText("2 badges earned")
        await(day)
        compose.onNodeWithText("Gold Badge, Century Club", useUnmergedTree = true).assertExists()
        compose.onNodeWithText("Do what First Meal asks. · +10", useUnmergedTree = true).assertExists()
        compose.onNodeWithText("Nutrition", substring = true, useUnmergedTree = true).assertDoesNotExist()
        compose.onNodeWithText("First Meal").performClick()
        await(hasText("Fold it in paper"))
        compose.onNodeWithContentDescription("Back").performClick()

        await(day)
        compose.onNode(day).performClick()
        await(hasText("Badges earned"))
        await { listOf("first-meal", "century-club", "gold-badge").all { mizan.requests("POST /api/Notifications/$it/read").size == 1 } }
    }

    @Test fun `a page that the app lacks opens on the website`() {
        compose.runOnIdle { services.placeAsked.value = services.placeOf("/pricing") }
        await { opened == listOf("${mizan.origin}/pricing") }
    }

    @Test fun `a tapped notification opens the day of the plan`() {
        compose.runOnIdle { services.placeAsked.value = Place.Plan("week", null) }
        await(hasText("Cutting week"))
    }

    @Test fun `a person turns off news from the message itself`() {
        compose.onNodeWithContentDescription("Notifications", substring = true).performClick()
        val offer = "A year for the price of ten months"
        await(hasText(offer))
        scrollTo(hasText(offer))
        compose.onNodeWithContentDescription("Options for $offer").performClick()
        await(hasText("Turn off news and offers"))
        compose.onNodeWithText("Turn off news and offers").performClick()
        await(hasText("News and offers are off.", substring = true))
        val off = ChangeNoticeKind("marketing", inApp = false, telegram = false, push = false, email = false)
        assertEquals(listOf(off), sent<ChangeNoticeChoices>("PUT /api/Notifications/preferences").kinds)
    }

    @Test fun `a person chooses what reaches the phone, and when it stays quiet`() {
        compose.onNodeWithContentDescription("Notifications", substring = true).performClick()
        await(hasContentDescription("Notification settings"))
        compose.onNodeWithContentDescription("Notification settings").performClick()
        val reminders = hasText("Reminders") and isToggleable()
        await(hasText("Push"))
        scrollTo(reminders)
        compose.onNode(reminders).assertIsOn().performClick().assertIsOff()
        await { mizan.requests("PUT /api/Notifications/preferences").size == 1 }
        assertEquals(listOf(ChangeNoticeKind("reminders", push = false)), sent<ChangeNoticeChoices>("PUT /api/Notifications/preferences").kinds)

        val quiet = hasText("Keep quiet at night")
        scrollTo(quiet)
        compose.onNode(quiet).performClick()
        await { mizan.requests("PUT /api/Notifications/preferences").size == 2 }
        val hours = MizanJson.decodeFromString<ChangeNoticeChoices>(mizan.requests("PUT /api/Notifications/preferences").last().body)
        assertEquals("22:00" to "07:00", hours.quietHoursStart to hours.quietHoursEnd)
        scrollTo(hasText("Until"))
    }

    @Test fun `a person asks to be reminded of something`() {
        openReminders()
        compose.onNodeWithText("Reminders on: 1 of 3. Pro keeps more on.").assertExists()
        compose.onNodeWithText("Add a reminder").performClick()
        await(hasText("Set reminder"))
        press("Something else")
        press("Set reminder")
        await(hasText("Write what to remind you about."))
        compose.onNode(hasSetTextAction() and hasText("What to remind you about")).performScrollTo().performTextInput("Take creatine")
        press("On some days")
        // The days scroll sideways, so what is under them brings them into view.
        compose.onNodeWithText("At").performScrollTo()
        press("Sat")
        press("Telegram")
        press("Set reminder")

        await(hasText("Take creatine") and isToggleable())
        assertEquals(
            NewReminder(
                "custom", "Take creatine",
                schedule = ReminderSchedule("days", "07:00", listOf("mon", "tue", "wed", "thu", "fri", "sat")),
                channels = listOf("inApp", "push", "email"),
            ),
            sent<NewReminder>("POST /api/Reminders"),
        )
        assertNotNull(mizan.requests("POST /api/Reminders").single().idempotencyKey)
    }

    @Test fun `a person changes a reminder, turns it off and deletes it`() {
        openReminders()
        option("Log lunch", "Change")
        await(hasText("Save changes"))
        compose.onNode(hasSetTextAction() and hasText("Log lunch")).performTextReplacement("Log my lunch")
        press("Save changes")
        val lunch = hasText("Log my lunch") and isToggleable()
        await(lunch)
        // The time did not change, so it is not set again.
        assertEquals(ChangeReminder("Log my lunch", "", channels = listOf("inApp", "push")), sent<ChangeReminder>("PUT /api/Reminders/lunch"))

        compose.onNode(lunch).performClick()
        await(hasText("Every day at 13:00. Off."))
        option("Log my lunch", "Delete")
        await(hasText("Delete this reminder?"))
        compose.onNodeWithText("Delete").performClick()
        await(hasText("No reminders yet."))
    }

    @Test fun `a person is reminded to train from the workouts page`() {
        compose.openFromMore("Training", "Workouts")
        await(hasContentDescription("Remind me"))
        compose.onNodeWithContentDescription("Remind me").performClick()
        await(hasText("Set reminder"))
        press("Set reminder")
        await(hasText("Time to train") and isToggleable())
        assertEquals("workout", sent<NewReminder>("POST /api/Reminders").kind)
        compose.onNodeWithContentDescription("Back").performClick()
        await(hasContentDescription("Remind me"))
    }

    @Test fun `a person is reminded of a cooking session of a plan`() {
        compose.runOnIdle { services.placeAsked.value = Place.Plan("week", null) }
        await(hasText("Cutting week"))
        scrollTo(hasText("Stew for the week"))
        option("Stew for the week", "Remind me")
        await(hasText("Set reminder"))
        press("Set reminder")
        await { mizan.requests("POST /api/Reminders").size == 1 }
        val new = sent<NewReminder>("POST /api/Reminders")
        assertEquals(listOf("pre_cook", "week", "batch", "18:00", 60), listOf(new.kind, new.mealPlanId, new.prepSessionId, new.prepTime, new.leadMinutes))
        assertEquals(null, new.schedule)
    }

    private fun openReminders() {
        compose.onNodeWithContentDescription("Notifications", substring = true).performClick()
        compose.openTab("Reminders")
        await(hasText("Log lunch") and isToggleable())
    }

    private fun option(of: String, option: String) {
        compose.onNodeWithContentDescription("Options for $of").performClick()
        await(hasText(option))
        compose.onNodeWithText(option).performClick()
    }

    /** The button at the bottom does not scroll. */
    private fun press(text: String) {
        val node = compose.onNodeWithText(text)
        if (!text.startsWith("Set") && !text.startsWith("Save")) node.performScrollTo()
        node.performClick()
    }

    private inline fun <reified T> sent(request: String): T = MizanJson.decodeFromString(mizan.requests(request).first().body)

    private fun scrollTo(node: SemanticsMatcher) = compose.onNode(hasScrollToNodeAction()).performScrollToNode(node)

    private fun await(node: SemanticsMatcher) = compose.waitUntilAtLeastOneExists(node, WAIT)

    private fun await(condition: () -> Boolean) = compose.waitUntil(WAIT) {
        compose.waitForIdle()
        condition()
    }

    private companion object {
        const val WAIT = 10_000L
    }
}
