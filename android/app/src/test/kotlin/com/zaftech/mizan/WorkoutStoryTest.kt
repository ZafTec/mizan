package com.zaftech.mizan

import androidx.compose.runtime.getValue
import androidx.compose.runtime.key
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.compose.ui.test.ExperimentalTestApi
import androidx.compose.ui.semantics.SemanticsProperties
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
    private val io = oneAtATime()
    private var opened: String? = null
    private var running by mutableStateOf<Services?>(null)

    @Before fun openSignedIn() {
        compose.setContent {
            running?.let { services ->
                key(services) {
                    MizanRoot(
                        services,
                        google = { _, _ -> null },
                        openBrowser = { url ->
                            opened = url
                            true
                        },
                    )
                }
            }
        }
    }

    @After fun close() = mizan.close()

    /** Opens the app, or opens it again as after the phone closed it: only what is on the disk is left. */
    private fun open() {
        val services = Services(
            mizan.origin, mizan.origin, MemoryAuthStore(AuthRecord(Tokens(mizan.access, "refresh-0", Long.MAX_VALUE))), file, io = io,
        )
        running = services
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

        progress("0 of 3 sets done")
        scrollTo(cell("Weight (kg), set 1 of Bench press"))
        compose.onNode(cell("Weight (kg), set 1 of Bench press")).performTextReplacement("62,5")
        for (set in 1..3) {
            scrollTo(cell("Reps, set $set of Bench press"))
            compose.onNode(cell("Reps, set $set of Bench press")).performTextInput("7")
            tapDescribed("More: Reps")
            tap("Complete set")
        }
        progress("3 of 3 sets done")
        compose.waitUntilAtLeastOneExists(hasContentDescription("Rest 1:", substring = true), WAIT)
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
        progress("0 of 3 sets done")
        mizan.unreachable = true
        tapDescribed("Set 1 of Bench press done")
        progress("1 of 3 sets done")
        eventually { "completedAt" in file.textOn(io) }

        open()
        tap("Resume workout")
        progress("1 of 3 sets done")
        mizan.unreachable = false
        scrollTo(done(1))
        compose.onNode(done(1)).assertIsOn()
        scrollTo(done(2))
        compose.onNode(done(2)).assertIsOff()
        tapDescribed("Set 2 of Bench press done")
        eventually { gym.draft?.contains("completedAt") == true }
    }

    @Test fun `a set done just after the last save is kept when the server's clock is ahead`() {
        gym.planned("Push day")
        openWorkouts()
        tap("Start workout")
        progress("0 of 3 sets done")
        tapDescribed("Set 1 of Bench press done")
        eventually { gym.draft?.contains("completedAt") == true }
        gym.draftSavedAt = Instant.now().plusSeconds(60).toString()
        mizan.unreachable = true
        tapDescribed("Set 2 of Bench press done")
        progress("2 of 3 sets done")
        eventually { file.textOn(io).split("completedAt").size > 3 }
        mizan.unreachable = false

        open()
        // The day comes in above the workout and moves it.
        shows("1,240")
        tap("Resume workout")
        progress("2 of 3 sets done")
        eventually { gym.draft.orEmpty().split("completedAt").size == 3 }
    }

    @Test fun `a session from the website goes on here, and only what was done is kept`() {
        gym.draft = """{"name":"Legs","workoutDate":"2026-12-28","startedAt":"2026-12-28T10:00:00.000Z",
            "exercises":[{"uid":"e","exerciseId":"bench","name":"Bench press","category":"Strength","tracking":"WeightReps","supersetWithNext":false,
            "sets":[{"uid":"s1","targetReps":10,"weightKg":50,"completedAt":"2026-12-28T10:04:00.000Z","repsCompleted":10},{"uid":"s2","targetReps":10,"weightKg":50}]}]}"""
        open()
        shows("1,240")
        tap("Resume workout")
        progress("1 of 2 sets done")
        tapDescribed("All exercises")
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
        progress("0 of 3 sets done")
        gym.losesAnswers = true
        tapDescribed("All exercises")
        tap("Finish workout")
        tap("Mark them done")
        eventually { mizan.requests("POST /api/Workouts").isNotEmpty() }
        progress("3 of 3 sets done")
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
        tapDescribed("Change")
        progress("2 of 2 sets done")
        tap("Bench press")
        tap("60 kg × 9")
        scrollTo(cell("Reps, set 2 of Bench press"))
        compose.onNode(cell("Reps, set 2 of Bench press")).performTextReplacement("7")
        tap("Save changes")
        shows("Do it again")
        val changed = gym.workouts.values.single()
        assertEquals("7", changed.exercise(0).getValue("sets").jsonArray[1].jsonObject.text("reps"))
        assertEquals(LocalDate.now().minusDays(3).toString(), changed.text("workoutDate"))

        tap("Do it again")
        progress("0 of 2 sets done")
        tapDescribed("All exercises")
        tap("Discard")
        compose.onNode(dialogButton("Discard")).performClick()
        shows("Do it again")
        tapDescribed("Remove")
        compose.onNode(dialogButton("Remove")).performClick()
        shows("No workouts logged.")
        assertTrue(gym.workouts.isEmpty())
    }

    @Test fun `a person copies a template of Mizan's and makes it their own`() {
        gym.planned("Full body A", builtIn = true)
        openWorkouts()
        tap("Templates")
        tap("Full body A")
        tapDescribed("Copy")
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

    @Test fun `a person trains against last time, and a warm-up sets no record`() {
        gym.benched(LocalDate.parse("2026-12-20"), "Push day", 60.0, 10, 8)
        gym.planned("Push day")
        openWorkouts()
        tap("Start workout")
        shows("Last time, Dec 20, 2026: 60 kg × 10 · 60 kg × 8")
        shows("Record to beat: 60 kg")

        scrollTo(cell("Weight (kg), set 1 of Bench press"))
        compose.onNode(cell("Weight (kg), set 1 of Bench press")).performTextReplacement("70")
        tapDescribed("Type and effort of set 1 of Bench press")
        compose.onNode(dialogButton("Warm-up")).performClick()
        compose.onNode(dialogButton("Done")).performClick()
        tapDescribed("Set 1 of Bench press done")
        progress("1 of 3 sets done")
        shows("Record to beat: 60 kg")

        scrollTo(cell("Weight (kg), set 2 of Bench press"))
        compose.onNode(cell("Weight (kg), set 2 of Bench press")).performTextReplacement("62.5")
        tapDescribed("Type and effort of set 2 of Bench press")
        compose.onNode(dialogButton("9")).performClick()
        compose.onNode(dialogButton("Done")).performClick()
        tapDescribed("Set 2 of Bench press done")
        shows("New record: 62.5 kg")

        tapDescribed("Type and effort of set 3 of Bench press")
        compose.onNode(dialogButton("Remove set")).performClick()
        progress("2 of 2 sets done")
        tap("Finish workout")
        shows("Workout complete")
        val sets = gym.workouts.getValue("w2").exercise(0).getValue("sets").jsonArray.map { it.jsonObject }
        assertEquals("WarmUp", sets[0].text("kind"))
        assertEquals("9.0", sets[1].text("rpe"))
    }

    @Test fun `a person whose bench is taken trains something else first, and hangs the right plates`() {
        gym.planned("Push day")
        openWorkouts()
        tap("Start workout")
        tapDescribed("Plates")
        shows("20")
        compose.onNode(hasText("kg on each side") and hasAnyAncestor(isDialog())).assertExists()
        compose.onNode(dialogButton("Done")).performClick()

        tapDescribed("All exercises")
        tap("Add exercise")
        tap("Running")
        compose.waitUntilAtLeastOneExists(hasContentDescription("Exercise 2 of 2", substring = true), WAIT)
        tapDescribed("All exercises")
        tapDescribed("Options for Bench press")
        tap("Move down")
        eventually { gym.draft?.let { it.indexOf("Running") < it.indexOf("Bench press") } == true }

        tapDescribed("Options for Bench press")
        tap("Swap exercise")
        tap("Running")
        eventually { gym.draft?.contains("Bench press") == false }
    }

    @Test fun `a person reads how an exercise is done and how they did it before`() {
        for (day in 18..20) gym.benched(LocalDate.parse("2026-12-$day"), "Day $day", 40.0 + day, 5)
        gym.planned("Push day")
        openWorkouts()
        tap("Start workout")
        tapDescribed("How to and history")
        shows("Lower the bar to your chest.")
        tap("Watch a video")
        assertEquals("https://video.example/bench", opened)
        shows("76 kg")
        shows("Dec 20, 2026 · Day 20")
        assertTrue(compose.onAllNodes(hasText("Dec 18, 2026 · Day 18")).fetchSemanticsNodes().isEmpty())
        tap("Older workouts")
        shows("Dec 18, 2026 · Day 18")
        tapDescribed("Back")
        progress("0 of 3 sets done")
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
        progress("0 of 3 sets done")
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

    /** Read out on the page of one exercise, written in the list of all. */
    private fun progress(text: String) = compose.waitUntilAtLeastOneExists(hasText(text) or hasContentDescription(text, substring = true), WAIT)

    private val scrollingList = hasScrollToNodeAction() and SemanticsMatcher.keyIsDefined(SemanticsProperties.VerticalScrollAxisRange)

    private fun cell(description: String) = hasContentDescription(description) and hasSetTextAction()

    private fun done(set: Int) = hasContentDescription("Set $set of Bench press done")

    private fun dialogButton(text: String) =
        hasText(text) and hasClickAction() and hasAnyAncestor(isDialog())

    private fun type(field: String, text: String) {
        val node = hasText(field) and hasSetTextAction()
        compose.waitUntilAtLeastOneExists(node, WAIT)
        compose.onNode(node).performTextInput(text)
    }

    private fun tapDescribed(description: String) {
        val node = hasContentDescription(description) and isEnabled()
        find(node)
        if (compose.onAllNodes(node and hasAnyAncestor(scrollingList)).fetchSemanticsNodes().isNotEmpty()) scrollTo(node)
        compose.onNode(node).performClick()
    }

    /** Scrolls to [text] where it is not on screen yet. */
    private fun shows(text: String) = find(hasText(text))

    private fun tap(text: String) {
        val node = hasText(text) and hasClickAction() and isEnabled()
        find(node)
        // A list also holds rows that are just outside the screen, where a tap would miss.
        val listed = node and hasAnyAncestor(scrollingList)
        if (compose.onAllNodes(listed).fetchSemanticsNodes().isNotEmpty()) scrollTo(node)
        compose.onNode(node).performClick()
    }

    private fun find(node: SemanticsMatcher) = compose.waitUntil(WAIT) {
        fun there() = compose.onAllNodes(node).fetchSemanticsNodes().isNotEmpty()
        there() || (runCatching { scrollTo(node) }.isSuccess && there())
    }

    private fun scrollTo(node: SemanticsMatcher) = compose.onNode(scrollingList).performScrollToNode(node)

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
