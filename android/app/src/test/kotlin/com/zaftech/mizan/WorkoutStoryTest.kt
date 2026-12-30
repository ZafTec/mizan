package com.zaftech.mizan

import androidx.compose.runtime.getValue
import androidx.compose.runtime.key
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.test.SemanticsMatcher
import androidx.compose.ui.test.assertIsOff
import androidx.compose.ui.test.assertIsOn
import androidx.compose.ui.test.hasAnyAncestor
import androidx.compose.ui.test.hasClickAction
import androidx.compose.ui.test.hasContentDescription
import androidx.compose.ui.test.hasScrollToNodeAction
import androidx.compose.ui.test.hasSetTextAction
import androidx.compose.ui.test.hasText
import androidx.compose.ui.test.isDialog
import androidx.compose.ui.test.isEnabled
import androidx.compose.ui.test.junit4.v2.createComposeRule
import androidx.compose.ui.test.performClick
import androidx.compose.ui.test.performScrollToNode
import androidx.compose.ui.test.performTextInput
import androidx.compose.ui.test.performTextReplacement
import com.zaftech.mizan.auth.AuthRecord
import com.zaftech.mizan.auth.Tokens
import com.zaftech.mizan.ui.MizanRoot
import com.zaftech.mizan.ui.signin.SignInViewModel
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.jsonArray
import kotlinx.serialization.json.jsonObject
import kotlinx.serialization.json.jsonPrimitive
import org.junit.After
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
import org.junit.Before
import org.junit.Rule
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.RobolectricTestRunner
import java.time.Instant
import java.time.LocalDate

@OptIn(ExperimentalTestApi::class)
@RunWith(RobolectricTestRunner::class)
class WorkoutStoryTest {
    @get:Rule val compose = createComposeRule()
    private val mizan = FakeMizan()
    private val gym = mizan.gym
    private val file = workoutFile()
    private var running by mutableStateOf<Pair<Services, SignInViewModel>?>(null)

    @Before fun openSignedIn() {
        compose.setContent {
            running?.let { (services, signIn) ->
                key(services) {
                    MizanRoot(services, signIn, google = { _, _ -> null }, openBrowser = { true })
                }
            }
        }
    }

    @After fun close() = mizan.close()

    /** Opens the app, or opens it again as after the phone closed it: only what is on the disk is left. */
    private fun open() {
        val services = Services(
            mizan.origin, mizan.origin, MemoryAuthStore(AuthRecord(Tokens(mizan.access, "refresh-0", Long.MAX_VALUE))), file,
        )
        running = services to SignInViewModel(services.auth)
        compose.waitForIdle()
    }

    private fun openWorkouts() {
        open()
        shows("1,240")
        tap("All workouts")
        shows("History")
    }

    @Test fun `a person trains without a plan, and sees their record and the workout in their history`() {
        openWorkouts()
        tap("Start an empty workout")
        tap("Add exercise")
        shows("Running")
        type("Search exercises", "bench")
        compose.waitUntilDoesNotExist(hasText("Running"), WAIT)
        tap("Bench press")

        shows("0 of 3 sets done")
        compose.onNode(cell("Weight (kg), set 1 of Bench press")).performTextReplacement("62,5")
        for (set in 1..3) {
            compose.onNode(cell("Reps, set $set of Bench press")).performTextInput("8")
            compose.onNode(done(set)).performClick()
        }
        shows("3 of 3 sets done")
        compose.waitUntilAtLeastOneExists(hasText("Rest 1:", substring = true), WAIT)
        tap("Finish workout")

        shows("Workout complete")
        shows("1 exercise · 3 sets")
        shows("62.5 kg · was 60 kg")
        val sets = gym.workouts.values.single().exercise(0).getValue("sets").jsonArray.map { it.jsonObject }
        assertEquals(listOf("8", "8", "8"), sets.map { it.text("reps") })
        assertEquals(listOf("62.5", "62.5", "62.5"), sets.map { it.text("weightKg") })

        type("Caption (optional)", "New best")
        tap("Share")
        shows("Shared.")
        assertEquals("""{"workoutId":"w1","caption":"New best","type":"WorkoutCompleted"}""", mizan.requests("POST /api/Social/feed").single().body)
        tap("Done")
        shows("Start an empty workout")
        shows("Workout")
        eventually { gym.draft == null }
    }

    @Test fun `a workout survives a closed app and a gym without signal`() {
        gym.planned("Push day")
        openWorkouts()
        tap("Start workout")
        shows("0 of 3 sets done")
        mizan.unreachable = true
        compose.onNode(done(1)).performClick()
        shows("1 of 3 sets done")
        eventually { file.exists() && "completedAt" in file.readText() }

        open()
        tap("Resume workout")
        shows("1 of 3 sets done")
        mizan.unreachable = false
        compose.onNode(done(1)).assertIsOn()
        compose.onNode(done(2)).assertIsOff()
        compose.onNode(done(2)).performClick()
        eventually { gym.draft?.contains("completedAt") == true }
    }

    @Test fun `a set done just after the last save is kept when the server's clock is ahead`() {
        gym.planned("Push day")
        openWorkouts()
        tap("Start workout")
        shows("0 of 3 sets done")
        compose.onNode(done(1)).performClick()
        eventually { gym.draft?.contains("completedAt") == true }
        gym.draftSavedAt = Instant.now().plusSeconds(60).toString()
        mizan.unreachable = true
        compose.onNode(done(2)).performClick()
        shows("2 of 3 sets done")
        eventually { file.readText().split("completedAt").size > 3 }
        mizan.unreachable = false

        open()
        tap("Resume workout")
        shows("2 of 3 sets done")
        eventually { gym.draft.orEmpty().split("completedAt").size == 3 }
    }

    @Test fun `a session from the website goes on here, and only what was done is kept`() {
        gym.draft = """{"name":"Legs","workoutDate":"2026-12-28","startedAt":"2026-12-28T10:00:00.000Z",
            "exercises":[{"uid":"e","exerciseId":"bench","name":"Bench press","category":"Strength","tracking":"WeightReps","supersetWithNext":false,
            "sets":[{"uid":"s1","targetReps":10,"weightKg":50,"completedAt":"2026-12-28T10:04:00.000Z","repsCompleted":10},{"uid":"s2","targetReps":10,"weightKg":50}]}]}"""
        open()
        shows("1,240")
        tap("Resume workout")
        shows("1 of 2 sets done")
        tap("Finish workout")
        shows("1 set not done")
        tap("Leave them out")

        shows("1 exercise · 1 set")
        assertEquals("Legs", gym.workouts.values.single().text("name"))
    }

    @Test fun `a workout whose answer was lost is not logged twice`() {
        gym.planned("Push day")
        openWorkouts()
        tap("Start workout")
        shows("0 of 3 sets done")
        gym.losesAnswers = true
        tap("Finish workout")
        tap("Mark them done")
        eventually { mizan.requests("POST /api/Workouts").isNotEmpty() }
        shows("3 of 3 sets done")
        gym.losesAnswers = false
        compose.waitForIdle()
        tap("Finish workout")

        shows("Workout complete")
        assertEquals(1, gym.workouts.size)
        assertEquals(1, mizan.requests("POST /api/Workouts").distinctBy { it.idempotencyKey to it.body }.size)
    }

    @Test fun `a person corrects an earlier workout, does it again and removes it`() {
        gym.benched(LocalDate.now().minusDays(3), "Chest", 60.0, 10, 9)
        openWorkouts()
        tap("Chest")
        tap("Change")
        shows("2 of 2 sets done")
        compose.onNode(cell("Reps, set 2 of Bench press")).performTextReplacement("7")
        tap("Save changes")
        shows("Do it again")
        val changed = gym.workouts.values.single()
        assertEquals("7", changed.exercise(0).getValue("sets").jsonArray[1].jsonObject.text("reps"))
        assertEquals(LocalDate.now().minusDays(3).toString(), changed.text("workoutDate"))

        tap("Do it again")
        shows("0 of 2 sets done")
        tap("Discard")
        compose.onNode(dialogButton("Discard")).performClick()
        shows("Do it again")
        tap("Remove")
        compose.onNode(dialogButton("Remove")).performClick()
        shows("No workouts logged.")
        assertTrue(gym.workouts.isEmpty())
    }

    @Test fun `a person copies a template of Mizan's and makes it their own`() {
        gym.planned("Full body A", builtIn = true)
        openWorkouts()
        tap("Templates")
        tap("Full body A")
        tap("Copy")
        shows("New template")
        compose.waitUntilAtLeastOneExists(hasText("Your templates"), WAIT)
        eventually { gym.templates.size == 2 }

        tap("New template")
        type("Name", "Cardio")
        tap("Add exercise")
        tap("Running")
        compose.waitUntilAtLeastOneExists(cell("Distance (km), Running"), WAIT)
        scrollTo(cell("Distance (km), Running"))
        compose.onNode(cell("Distance (km), Running")).performTextReplacement("3.5")
        tap("Save template")
        eventually { gym.templates.size == 3 }

        val row = gym.templates.values.last().exercise(0)
        assertEquals("Distance", row.text("targetType"))
        assertEquals("3500.0", row.text("targetDistanceMeters"))
        assertNull(row["repsPerSet"])
    }

    @Test fun `a person makes an exercise that the catalogue does not have`() {
        openWorkouts()
        tap("Start an empty workout")
        tap("Add exercise")
        type("Search exercises", "Tibetan row")
        shows("Nothing matches that.")
        tap("Create exercise")
        tap("Back")
        tap("Create and add")
        shows("0 of 3 sets done")
        assertEquals(
            """{"name":"Tibetan row","category":"Strength","muscleGroup":"Back","equipment":"Bodyweight"}""",
            mizan.requests("POST /api/Exercises").single().body,
        )
    }

    @Test fun `a person sees their progress by muscle and by exercise`() {
        openWorkouts()
        tap("Progress")
        shows("12,450 kg")
        shows("Chest")
        shows("Latest 62.5 kg · best 65 kg")
        tap("30 days")
        eventually { mizan.requests("GET /api/Workouts/stats").size == 2 }
    }

    private fun cell(description: String) = hasContentDescription(description) and hasSetTextAction()

    private fun done(set: Int) = hasContentDescription("Set $set of Bench press done")

    private fun dialogButton(text: String) =
        hasText(text) and hasClickAction() and hasAnyAncestor(isDialog())

    private fun type(field: String, text: String) {
        val node = hasText(field) and hasSetTextAction()
        compose.waitUntilAtLeastOneExists(node, WAIT)
        compose.onNode(node).performTextInput(text)
    }

    /** Scrolls to [text] where it is not on screen yet. */
    private fun shows(text: String) = find(hasText(text))

    private fun tap(text: String) {
        val node = hasText(text) and hasClickAction() and isEnabled()
        find(node)
        // A list also holds rows that are just outside the screen, where a tap would miss.
        val listed = node and hasAnyAncestor(hasScrollToNodeAction())
        if (compose.onAllNodes(listed).fetchSemanticsNodes().isNotEmpty()) scrollTo(node)
        compose.onNode(node).performClick()
    }

    private fun find(node: SemanticsMatcher) = compose.waitUntil(WAIT) {
        fun there() = compose.onAllNodes(node).fetchSemanticsNodes().isNotEmpty()
        there() || (runCatching { scrollTo(node) }.isSuccess && there())
    }

    private fun scrollTo(node: SemanticsMatcher) = compose.onNode(hasScrollToNodeAction()).performScrollToNode(node)

    /** For what happens outside the screen, which Compose does not wait for. */
    private fun eventually(happened: () -> Boolean) = compose.waitUntil(WAIT) {
        compose.waitForIdle()
        happened()
    }

    private fun JsonObject.text(name: String) = getValue(name).jsonPrimitive.content

    private fun JsonObject.exercise(index: Int) = getValue("exercises").jsonArray[index].jsonObject

    private companion object {
        const val WAIT = 10_000L
    }
}
