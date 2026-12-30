package com.zaftech.mizan.workouts

import com.zaftech.mizan.api.WorkoutSet
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Test
import java.time.Instant

class WorkoutDraftTest {
    private val now = Instant.parse("2026-12-28T10:00:00Z")

    private fun draft(tracking: Tracking, vararg sets: DraftSet, superset: Boolean = false, workoutId: String? = null) = WorkoutDraft(
        name = "",
        workoutDate = "2026-12-28",
        workoutId = workoutId,
        startedAt = "2026-12-28T09:00:00Z",
        exercises = listOf(
            DraftExercise("e", "x", "X", "Strength", tracking = tracking, supersetWithNext = superset, restSecondsMax = 90, sets = sets.toList()),
        ),
    )

    private fun WorkoutDraft.sent() = toLog("Workout", now).exercises.single().sets.single()

    @Test fun `a done set records the plan where nothing was typed, and only what its exercise measures`() {
        val planned = DraftSet("s", targetReps = 10, weightKg = 40.0, targetSeconds = 30, targetDistanceMeters = 500.0)
        val at = now.toString()
        val expected = mapOf(
            Tracking.WeightReps to WorkoutSet(reps = 10, weightKg = 40.0, completedAt = at, completed = true),
            Tracking.Reps to WorkoutSet(reps = 10, completedAt = at, completed = true),
            Tracking.Time to WorkoutSet(durationSeconds = 30, completedAt = at, completed = true),
            Tracking.Distance to WorkoutSet(durationSeconds = 30, distanceMeters = 500.0, completedAt = at, completed = true),
        )
        expected.forEach { (tracking, set) -> assertEquals(tracking.name, set, draft(tracking, planned).toggleSet("e", "s", now).sent()) }
    }

    @Test fun `finishing a set starts a rest, but not within a superset or for an earlier workout`() {
        val set = DraftSet("s", targetReps = 10)
        val rest = { draft: WorkoutDraft -> draft.toggleSet("e", "s", now).restTimer?.seconds }
        assertEquals(90, rest(draft(Tracking.Reps, set)))
        assertNull(rest(draft(Tracking.Reps, set, superset = true)))
        assertNull(rest(draft(Tracking.Reps, set, workoutId = "w")))
    }

    @Test fun `a weight moves on the set that comes next, and stays within what can be logged`() {
        val done = DraftSet("a", weightKg = 40.0, completedAt = now.toString())
        val exercise = draft(Tracking.WeightReps, done, DraftSet("b", weightKg = 1.0), DraftSet("c", weightKg = 40.0)).exercises.single()
        assertEquals(listOf(40.0, 0.0, 40.0), exercise.changeWeight(-2.5).sets.map { it.weightKg })
        assertEquals(listOf(40.0, 3.5, 3.5), exercise.changeWeight(2.5).spreadWeight().sets.map { it.weightKg })
    }

    @Test fun `a typed weight goes to the later sets that had the same one, and not to a warm-up or a done set`() {
        val done = DraftSet("a", weightKg = 0.0, completedAt = now.toString())
        val sets = arrayOf(done, DraftSet("b", weightKg = 0.0), DraftSet("c", weightKg = 0.0), DraftSet("d", weightKg = 20.0))
        val changed = listOf(6.0, null, 60.0).fold(draft(Tracking.WeightReps, *sets)) { draft, kg ->
            draft.changeSet("e", "b") { it.copy(weightKg = kg) }
        }
        assertEquals(listOf(0.0, 60.0, 60.0, 20.0), changed.exercises.single().sets.map { it.weightKg })
    }

    @Test fun `what the website saved is read, and anything else is no session`() {
        val saved = """{"name":"A","workoutDate":"2026-12-28","startedAt":"2026-12-28T09:00:00.000Z",
            "somethingNew":1,"exercises":[{"uid":"e","exerciseId":"x","name":"X","category":"Cardio","sets":[{"uid":"s","targetSeconds":1800.0}]}]}"""
        val exercise = parseDraft(saved)?.exercises?.single()
        assertEquals(Tracking.Distance, exercise?.tracking)
        assertEquals(1800, exercise?.sets?.single()?.targetSeconds)
        listOf("", "{}", "nonsense", saved.replace("2026-12-28T09:00:00.000Z", "yesterday")).forEach { assertNull(it, parseDraft(it)) }
    }
}
