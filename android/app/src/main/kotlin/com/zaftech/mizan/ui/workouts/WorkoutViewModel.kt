package com.zaftech.mizan.ui.workouts

import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.api.Workout
import com.zaftech.mizan.ui.LoadingViewModel
import com.zaftech.mizan.ui.Next
import com.zaftech.mizan.workouts.WorkoutSession
import com.zaftech.mizan.workouts.edited
import com.zaftech.mizan.workouts.repeated

/** One logged workout. */
class WorkoutViewModel(
    private val api: MizanApi,
    private val session: WorkoutSession,
    private val id: String,
) : LoadingViewModel<Workout>() {
    override suspend fun load(): Workout = api.workout(id)

    fun repeat(workout: Workout) = finish(Next.Session) {
        val template = workout.templateId?.let { id -> api.workoutTemplates().firstOrNull { it.id == id } }
        session.start(workout.repeated(template))
    }

    fun edit(workout: Workout) = finish(Next.Session) { session.start(workout.edited()) }

    fun remove() = finish(Next.Close) { api.deleteWorkout(id) }
}
