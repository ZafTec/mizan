package com.zaftech.mizan.ui.workouts

import com.zaftech.mizan.api.IdempotencyKey
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.api.WorkoutTemplate
import com.zaftech.mizan.ui.LoadingViewModel
import com.zaftech.mizan.ui.Next
import com.zaftech.mizan.workouts.WorkoutSession
import com.zaftech.mizan.workouts.toDraft

class TemplatesViewModel(private val api: MizanApi) : LoadingViewModel<List<WorkoutTemplate>>() {
    override suspend fun load(): List<WorkoutTemplate> = api.workoutTemplates()
}

/** One template; null once it is gone. */
class TemplateViewModel(
    private val api: MizanApi,
    private val session: WorkoutSession,
    private val id: String,
) : LoadingViewModel<WorkoutTemplate?>() {
    private val copyKey = IdempotencyKey<String>()

    override suspend fun load(): WorkoutTemplate? = api.workoutTemplates().firstOrNull { it.id == id }

    fun start() = finish(Next.Session) {
        val planned = api.nextSession(id)
        session.start(planned.toDraft(), planned.weightNote)
    }

    fun remove() = finish(Next.Close) { api.deleteTemplate(id) }

    fun copy() = finish(Next.Close) {
        val _ = api.copyTemplate(id, copyKey.of(id))
        copyKey.done()
    }
}
