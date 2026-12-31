package com.zaftech.mizan.workouts

import com.zaftech.mizan.api.Exercise
import com.zaftech.mizan.api.ExercisePerformance
import com.zaftech.mizan.api.ExerciseRecord
import com.zaftech.mizan.api.ExerciseSession
import com.zaftech.mizan.api.WorkoutSet
import org.junit.Assert.assertEquals
import org.junit.Assert.assertNull
import org.junit.Assert.assertTrue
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

    @Test fun `the weight of the set that comes next goes to the sets that are left`() {
        val done = DraftSet("a", weightKg = 40.0, completedAt = now.toString())
        val exercise = draft(Tracking.WeightReps, done, DraftSet("b", weightKg = 1.0), DraftSet("c", weightKg = 40.0)).exercises.single()
        assertEquals(listOf(40.0, 1.0, 1.0), exercise.spreadWeight().sets.map { it.weightKg })
    }

    @Test fun `a superset goes round its exercises until their sets are done, and no further`() {
        fun exercise(uid: String, joined: Boolean, done: Boolean = false) = draft(Tracking.Reps).exercises.single()
            .copy(uid = uid, supersetWithNext = joined, sets = listOf(DraftSet(uid, completedAt = if (done) now.toString() else null)))
        fun after(uid: String, vararg exercises: DraftExercise) = draft(Tracking.Reps).copy(exercises = exercises.toList()).partnerAfter(uid)?.uid
        val alone = exercise("z", joined = false)
        val table = listOf(
            after("a", exercise("a", true), exercise("b", false), alone) to "b",
            after("b", exercise("a", true), exercise("b", false), alone) to "a",
            after("b", exercise("a", true, done = true), exercise("b", false), alone) to null,
            after("a", exercise("a", true), exercise("b", true, done = true), exercise("c", false)) to "c",
            after("z", exercise("a", true), exercise("b", false), alone) to null,
            after("a", exercise("a", true)) to null,
        )
        table.forEach { (found, expected) -> assertEquals(expected, found) }
    }

    @Test fun `a typed weight goes to the later sets that had the same one, and not to a warm-up or a done set`() {
        val done = DraftSet("a", weightKg = 0.0, completedAt = now.toString())
        val sets = arrayOf(done, DraftSet("b", weightKg = 0.0), DraftSet("c", weightKg = 0.0), DraftSet("d", weightKg = 20.0))
        val changed = listOf(6.0, null, 60.0).fold(draft(Tracking.WeightReps, *sets)) { draft, kg ->
            draft.changeSet("e", "b") { it.copy(weightKg = kg) }
        }
        assertEquals(listOf(0.0, 60.0, 60.0, 20.0), changed.exercises.single().sets.map { it.weightKg })
    }

    @Test fun `a warm-up goes before the sets that count, and its weight stays its own`() {
        val sets = arrayOf(DraftSet("a", targetReps = 8, weightKg = 60.0), DraftSet("b", targetReps = 8, weightKg = 60.0))
        val warmedUp = draft(Tracking.WeightReps, *sets).changeExercise("e") { it.addWarmUp() }
        val first = warmedUp.exercises.single().sets.first()
        assertEquals(listOf(SetKind.WarmUp, SetKind.Working, SetKind.Working), warmedUp.exercises.single().sets.map { it.kind })
        assertNull(first.weightKg)
        assertEquals(listOf(30.0, 60.0, 60.0), warmedUp.changeSet("e", first.uid) { it.copy(weightKg = 30.0) }.exercises.single().sets.map { it.weightKg })
        assertEquals(SetKind.Working, warmedUp.exercises.single().addSet().sets.last().kind)
    }

    @Test fun `an exercise that is swapped leaves what was done of it, and the rest goes to the other`() {
        val other = Exercise("y", "Y", "Strength", tracking = Tracking.Reps)
        val done = DraftSet("a", completedAt = now.toString())
        val cases = mapOf(
            listOf(done, DraftSet("b"), DraftSet("c")) to listOf("X" to 1, "Y" to 2),
            listOf(DraftSet("b"), DraftSet("c")) to listOf("Y" to 2),
            listOf(done) to listOf("X" to 1, "Y" to 3),
        )
        cases.forEach { (sets, expected) ->
            val swapped = draft(Tracking.WeightReps, *sets.toTypedArray()).swapExercise("e", other)
            assertEquals(expected, swapped.exercises.map { it.name to it.sets.size })
            assertEquals(90, swapped.exercises.last().restSecondsMax)
        }
    }

    @Test fun `an exercise moves among the others, and not past the ends`() {
        val one = draft(Tracking.Reps, DraftSet("s")).exercises.single()
        val three = draft(Tracking.Reps).copy(exercises = listOf("a", "b", "c").map { one.copy(uid = it) })
        mapOf(("a" to 1) to "bac", ("c" to -1) to "acb", ("a" to -1) to "abc", ("c" to 1) to "abc").forEach { (move, order) ->
            assertEquals(order, three.moveExercise(move.first, move.second).exercises.joinToString("") { it.uid })
        }
    }

    @Test fun `only a done set that counts and is better beats the record`() {
        val record = ExerciseRecord("Weight", 60.0, "2026-12-20")
        val at = now.toString()
        mapOf(
            DraftSet("s", weightKg = 62.5, completedAt = at) to 62.5,
            DraftSet("s", weightKg = 62.5) to null,
            DraftSet("s", weightKg = 60.0, completedAt = at) to null,
            DraftSet("s", weightKg = 62.5, completedAt = at, kind = SetKind.WarmUp) to null,
            DraftSet("s", repsCompleted = 90, completedAt = at) to null,
        ).forEach { (set, expected) -> assertEquals(expected, draft(Tracking.WeightReps, set).exercises.single().newRecord(record)) }
    }

    @Test fun `an exercise that is there twice looks at its own turn of last time`() {
        val one = draft(Tracking.Reps, DraftSet("s")).exercises.single()
        val twice = draft(Tracking.Reps).copy(exercises = listOf("a", "b", "c").map { one.copy(uid = it) })
        val last = listOf("first", "second").map { ExerciseSession(workoutId = it, date = "2026-12-20", sets = emptyList()) }
        assertEquals(
            mapOf("a" to "first", "b" to "second"),
            twice.lastTime(mapOf("x" to ExercisePerformance("x", last))).mapValues { it.value.workoutId },
        )
    }

    @Test fun `the plates and the bar always add up to the weight`() {
        assertEquals(listOf(20.0, 1.25), loading(62.5, 20.0)?.side)
        assertNull(loading(15.0, 20.0))
        for (bar in Bars) for (tenths in 200..3000) {
            val total = tenths / 10.0
            val loading = checkNotNull(loading(total, bar))
            assertEquals(total, bar + 2 * loading.side.sum() + loading.missingKg, 1e-6)
            assertTrue("$total on $bar misses ${loading.missingKg}", loading.missingKg < 2.5)
        }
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
