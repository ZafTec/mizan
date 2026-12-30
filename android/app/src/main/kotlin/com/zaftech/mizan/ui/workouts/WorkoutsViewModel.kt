package com.zaftech.mizan.ui.workouts

import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.api.Workout
import com.zaftech.mizan.api.WorkoutPage
import com.zaftech.mizan.api.WorkoutTemplate
import com.zaftech.mizan.ui.LoadingViewModel
import com.zaftech.mizan.ui.Next
import com.zaftech.mizan.workouts.WorkoutSession
import com.zaftech.mizan.workouts.toDraft
import kotlinx.coroutines.async
import kotlinx.coroutines.awaitAll
import kotlinx.coroutines.coroutineScope

/** [history] is newest first. */
data class Training(val next: WorkoutTemplate?, val history: List<Workout>, val hasOlder: Boolean)

class WorkoutsViewModel(private val api: MizanApi, private val session: WorkoutSession) : LoadingViewModel<Training>() {
    private var pages = 1

    override suspend fun load(): Training = coroutineScope {
        val templates = async { api.workoutTemplates() }
        val answers = (1..pages).map { async { api.workouts(it, PAGE_SIZE) } }.awaitAll()
        Training(
            next = templates.await().next(),
            // A workout logged elsewhere between two answers moves the pages by one, so a row can come twice.
            history = answers.flatMap(WorkoutPage::items).distinctBy(Workout::id),
            hasOlder = pages * PAGE_SIZE < answers.last().totalCount,
        )
    }

    fun older() = change { pages++ }

    fun start(template: WorkoutTemplate) = finish(Next.Session) {
        val planned = api.nextSession(template.id)
        session.start(planned.toDraft(), planned.weightNote)
    }

    private companion object {
        const val PAGE_SIZE = 20
    }
}

/** A person's own program comes before one that Mizan has. */
fun List<WorkoutTemplate>.next(): WorkoutTemplate? = filter { it.isNext }.minByOrNull { it.isBuiltIn }
