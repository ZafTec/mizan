package com.zaftech.mizan

import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.SemanticsMatcher
import androidx.compose.ui.test.assertCountEquals
import androidx.compose.ui.test.hasAnyAncestor
import androidx.compose.ui.test.hasContentDescription
import androidx.compose.ui.test.hasScrollToNodeAction
import androidx.compose.ui.test.hasSetTextAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.isDialog
import androidx.compose.ui.test.isEnabled
import androidx.compose.ui.test.isNotSelected
import androidx.compose.ui.test.isSelected
import androidx.compose.ui.test.isToggleable
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.compose.ui.test.onAllNodesWithText
import androidx.compose.ui.test.onNodeWithContentDescription
import androidx.compose.ui.test.onNodeWithText
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollTo
import androidx.compose.ui.test.performScrollToNode
import androidx.compose.ui.test.performTextInput
import androidx.compose.ui.test.waitUntilAtLeastOneExists
import androidx.compose.ui.test.waitUntilDoesNotExist
import com.zaftech.mizan.auth.AuthRecord
import com.zaftech.mizan.auth.Tokens
import com.zaftech.mizan.ui.MizanRoot
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertTrue
import org.junit.Before
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner

@OptIn(ExperimentalTestApi::class)
@RunWith(RobolectricTestRunner::class)
class SocialStoryTest {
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

    @Test fun `a person joins, and shares by themselves from then on`() {
        openCircle()
        await(hasText("Share workouts with people you approve", substring = true))
        compose.onNodeWithText("Create a profile").performClick()
        await(hasText("Name"))
        compose.onNode(hasText("Name") and hasSetTextAction()).performTextInput("Sam")
        scrollToField(hasText("Share every workout"))
        compose.onNodeWithText("Save").performClick()
        await(hasText("No posts yet.", substring = true))
        assertEquals(listOf("{\"displayName\":\"Sam\",\"defaultPublishWorkouts\":true}"), mizan.requests("POST /api/Social/profile").map { it.body })
    }

    @Test fun `a person reacts to a post and takes it back`() {
        mizan.social.joined()
        openCircle()
        scrollTo(hasText("New best"))
        // In the row of the reactions, which scrolls by itself.
        compose.onNodeWithText("1 comment").performScrollTo()
        val fire = hasText("🔥 1") or hasText("🔥 2")
        compose.onNode(fire).performClick()
        await(hasText("🔥 2") and isSelected())
        compose.onNode(fire).performClick()
        await(hasText("🔥 1") and isNotSelected())

        compose.onNodeWithContentDescription("React to the post of Hana").performClick()
        compose.onNodeWithText("💪").performClick()
        await(hasText("💪 1") and isSelected())
    }

    @Test fun `a person comments once although the answer was lost`() {
        mizan.social.joined()
        mizan.social.older(count = 35)
        openCircle()
        scrollTo(hasText("Older posts"))
        compose.onNodeWithText("Older posts").performClick()
        scrollTo(hasText("Old post 35"))
        compose.onNodeWithText("Old post 35").performClick()
        await(hasText("No comments yet."))

        mizan.social.losesAnswers = true
        compose.onNode(hasSetTextAction()).performTextInput("Well done")
        compose.onNodeWithContentDescription("Send").performClick()
        await(hasText("Mizan could not be reached. Check your connection."))
        await(hasContentDescription("Send") and isEnabled())
        mizan.social.losesAnswers = false
        compose.onNodeWithContentDescription("Send").performClick()
        await(hasText("Write a comment"))
        scrollTo(hasText("Well done"))
        compose.onAllNodesWithText("Well done").assertCountEquals(1)
        assertEquals(1, mizan.requests("POST /api/Social/feed/old-35/comments").map { it.idempotencyKey }.distinct().size)

        scrollTo(hasContentDescription("Options for Sam"))
        compose.onNodeWithContentDescription("Options for Sam").performClick()
        compose.onNodeWithText("Delete comment").performClick()
        answer("Delete")
        gone(hasText("Well done"))
    }

    @Test fun `a person deletes their own post and reports one of another`() {
        mizan.social.joined()
        openCircle()
        scrollTo(hasContentDescription("Options for Sam"))
        compose.onNodeWithContentDescription("Options for Sam").performClick()
        compose.onNodeWithText("Delete post").performClick()
        answer("Delete")
        gone(hasText("Push day"))

        scrollTo(hasContentDescription("Options for Hana"))
        compose.onNodeWithContentDescription("Options for Hana").performClick()
        compose.onNodeWithText("Report post").performClick()
        compose.onNode(hasSetTextAction()).performTextInput("Spam")
        answer("Report")
        await(hasText("Thanks, an administrator will check it."))
        assertEquals(
            listOf("{\"targetType\":\"FeedItem\",\"targetId\":\"hers\",\"reason\":\"Spam\"}"),
            mizan.requests("POST /api/Social/reports").map { it.body },
        )
    }

    @Test fun `a person accepts a follower, and later removes them`() {
        mizan.social.joined()
        openPeople()
        await(hasText("Abel wants to follow you"))
        compose.onNodeWithText("Accept").performClick()
        scrollTo(hasContentDescription("Remove Abel"))
        compose.onNodeWithContentDescription("Remove Abel").performClick()
        answer("Remove")
        await(hasText("Nobody follows you yet."))
    }

    @Test fun `a person follows someone from their private link`() {
        mizan.social.joined()
        openPeople()
        await(hasText("Follow someone"))
        compose.onNodeWithText("Follow someone").performClick()
        await(hasText("Ask to follow"))
        compose.onNode(hasSetTextAction()).performTextInput("Follow me on Mizan https://mizan.example/u/share?t=${FakeSocial.LIYA}")
        compose.onNodeWithText("Ask to follow").performClick()
        scrollTo(hasContentDescription("Take back the request to Liya"))
        compose.onNodeWithText("Waiting for an answer").assertExists()
        assertEquals(listOf("{\"shareToken\":\"${FakeSocial.LIYA}\"}"), mizan.requests("POST /api/Social/follows").map { it.body })

        compose.onNodeWithContentDescription("Take back the request to Liya").performClick()
        gone(hasText("Liya"))
    }

    @Test fun `a person changes their profile, its link, and deletes it`() {
        mizan.social.joined()
        openPeople()
        choose("Edit profile")
        await(hasText("About you, optional"))
        compose.onNode(hasText("About you, optional") and hasSetTextAction()).performTextInput("Runner")
        compose.onNodeWithText("Save").performClick()
        scrollTo(hasText("Runner"))
        // The app does not show the picture, and must not take it away.
        assertTrue(mizan.requests("POST /api/Social/profile").single().body.contains("\"avatarUrl\":\"/me.png\""))

        choose("New private link")
        answer("Make a new link")
        await { mizan.requests("POST /api/Social/profile/rotate-token").size == 1 }
        await(hasContentDescription("Options for Sam"))
        choose("Delete profile")
        answer("Delete")
        await(hasText("Create a profile"))
    }

    private fun openCircle() {
        compose.onNodeWithContentDescription("More").performClick()
        await(hasScrollToNodeAction())
        scrollTo(hasText("Training circle"))
        compose.onNodeWithText("Training circle").performClick()
    }

    /** As a notification about a follower does. */
    private fun openPeople() {
        compose.runOnIdle { services.placeAsked.value = services.placeOf("/social/profile") }
        await(hasText("Profile and followers"))
    }

    private fun choose(option: String) {
        await(hasContentDescription("Options for Sam"))
        compose.onNodeWithContentDescription("Options for Sam").performClick()
        compose.onNodeWithText(option).performClick()
    }

    private fun scrollToField(row: SemanticsMatcher) {
        compose.onNode(row and isToggleable()).performScrollTo().performClick()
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
        const val WAIT = 30_000L
    }
}
