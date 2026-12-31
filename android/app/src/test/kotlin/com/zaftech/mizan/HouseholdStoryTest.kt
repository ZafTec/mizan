package com.zaftech.mizan

import androidx.compose.ui.semantics.SemanticsProperties
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.SemanticsMatcher
import androidx.compose.ui.test.assertIsSelected
import androidx.compose.ui.test.hasAnyAncestor
import androidx.compose.ui.test.hasContentDescription
import androidx.compose.ui.test.hasScrollToNodeAction
import androidx.compose.ui.test.hasSetTextAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.isDialog
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollToNode
import androidx.compose.ui.test.performTextInput
import androidx.compose.ui.test.performTextReplacement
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
class HouseholdStoryTest {
    @get:Rule val compose = createComposeRule()
    private val mizan = FakeMizan()
    private lateinit var services: Services

    @Before fun openApp() {
        services = Services(
            mizan.origin, mizan.origin,
            MemoryAuthStore(AuthRecord(Tokens("access-0", "refresh-0", Long.MAX_VALUE))),
            workoutFile(),
        )
        compose.setContent { MizanRoot(services, google = { _, _ -> null }, openBrowser = { true }) }
        await(hasText("1,240"))
    }

    @After fun close() = mizan.close()

    @Test fun `an invited person joins from the notification`() {
        mizan.households.invitation()
        compose.runOnIdle { services.placeAsked.value = services.placeOf("/profile/household") }
        await(hasText("Join Parents?"))
        compose.onNodeWithText("Invited by Hana. Your role: Member").assertExists()
        compose.onNodeWithText("Join").performClick()

        await(hasText("2 members"))
        gone(hasText("Join Parents?"))
        // A member who runs nothing gets no buttons for it.
        compose.onNodeWithText("Invite someone").assertDoesNotExist()
        compose.onNodeWithContentDescription("Remove Hana").assertDoesNotExist()
    }

    @Test fun `someone who runs a household says who is in it`() {
        mizan.households.home()
        openHouseholds()
        await(hasText("Sara (you)"))
        compose.onNodeWithText("Invite someone").performClick()
        await(hasText("Email"))
        compose.onNode(hasSetTextAction()).performTextInput("lia@example.test")
        compose.onNodeWithText("Admin").performClick()
        compose.onNodeWithText("Send invitation").performClick()
        await(hasText("No registered user with that email. They must sign up first."))
        compose.onNode(hasSetTextAction()).performTextReplacement("liya@example.test")
        compose.onNodeWithText("Send invitation").performClick()

        val revoke = hasContentDescription("Revoke the invitation to Liya")
        scrollTo(revoke)
        compose.onNodeWithText("Admin · Until", substring = true).assertExists()
        compose.onNode(revoke).performClick()
        answer("Revoke")
        gone(revoke)

        scrollTo(hasContentDescription("Remove Abel"))
        compose.onNodeWithContentDescription("Remove Abel").performClick()
        answer("Remove")
        await(hasText("1 member"))
    }

    @Test fun `a person goes from one household to the other, and leaves it`() {
        mizan.households.home()
        mizan.households.parents()
        openHouseholds()
        await(hasText("Sara (you)"))
        compose.onNodeWithText("Parents").performClick()
        await(hasContentDescription("Options for Parents"))
        compose.onNode(hasText("Parents") and !isHeading).assertIsSelected()

        choose("Parents", "Leave")
        answer("Leave")
        await(hasContentDescription("Options for Home"))
        compose.onNodeWithText("Parents").assertDoesNotExist()
    }

    @Test fun `a household is deleted as its owner last saw it`() {
        openHouseholds()
        await(hasText("You are in no household yet.", substring = true))
        compose.onNodeWithText("Create household").performClick()
        compose.onNode(hasSetTextAction()).performTextInput("Flat 12")
        answer("Create household")
        await(hasContentDescription("Options for Flat 12"))

        mizan.households.addPlan()
        choose("Flat 12", "Delete")
        answer("Delete")
        await(hasText("This household changed after you opened the confirmation. Review it again."))
        await { mizan.requests("GET /api/Households/new/deletion").size > 1 }
        choose("Flat 12", "Delete")
        await(hasText("1 shared meal plan is deleted."))
        answer("Delete")
        await(hasText("You are in no household yet.", substring = true))
        assertEquals(listOf("v0", "v1"), mizan.requests("DELETE /api/Households/new").map { it.body.substringAfter("\"version\":\"").take(2) })
    }

    @Test fun `a household with others in it says why it stays`() {
        mizan.households.home()
        openHouseholds()
        await(hasText("Sara (you)"))
        choose("Home", "Delete")
        await(hasText("Remove the 1 other member before deleting this household."))
        compose.onNodeWithText("Delete").assertDoesNotExist()
        answer("Close")
    }

    private fun openHouseholds() {
        compose.onNodeWithContentDescription("More").performClick()
        await(hasScrollToNodeAction())
        scrollTo(hasText("Household"))
        compose.onNodeWithText("Household").performClick()
    }

    private fun choose(household: String, option: String) {
        compose.onNodeWithContentDescription("Options for $household").performClick()
        await(hasText(option))
        compose.onNodeWithText(option).performClick()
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
        val isHeading = SemanticsMatcher.keyIsDefined(SemanticsProperties.Heading)
    }
}
