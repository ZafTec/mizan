package com.zaftech.mizan.ui.plans

import androidx.lifecycle.viewModelScope
import com.zaftech.mizan.api.IdempotencyKey
import com.zaftech.mizan.api.MealPlan
import com.zaftech.mizan.api.MealPlanSummary
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.api.NewPlanTemplate
import com.zaftech.mizan.api.PlanDay
import com.zaftech.mizan.api.PlanEntry
import com.zaftech.mizan.api.PlanSwap
import com.zaftech.mizan.api.PlanSwaps
import com.zaftech.mizan.api.SavePlanEntry
import com.zaftech.mizan.api.SavePrepSession
import com.zaftech.mizan.ui.LoadingViewModel
import com.zaftech.mizan.ui.Next
import kotlinx.coroutines.async
import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import java.io.IOException
import java.time.LocalDate

/** [viewer] tells a coach's plan from one's own. */
data class Plans(val items: List<MealPlanSummary>, val viewer: String?)

class PlansViewModel(private val api: MizanApi) : LoadingViewModel<Plans>() {
    override suspend fun load() = coroutineScope {
        val plans = async { api.mealPlans() }
        val viewer = async { api.viewer() }
        Plans(plans.await(), viewer.await())
    }
}

/** A swap that was made: [entry] was in the plan before. */
data class Swapped(val from: String, val to: String, val entryId: String, val entry: SavePlanEntry)

data class PlanPage(
    val plan: MealPlan,
    val viewer: String?,
    val keepsTemplates: Boolean = false,
    /** What costs less. Null until it is asked for, or while the plan keeps to its budget. */
    val swaps: PlanSwaps? = null,
    val swapped: Swapped? = null,
    /** The template that was just made of the plan. */
    val template: String? = null,
) {
    val isFromCoach = plan.authoredByUserId != null && plan.authoredByUserId != viewer

    /** The person drafted it as a coach. Only the client follows it. */
    val isForClient = plan.authoredByUserId != null && plan.authoredByUserId == viewer

    /** A coach's draft and the assistant's are the person's to accept or decline. */
    val canAnswer = plan.status == "Draft" && (isFromCoach || plan.generatedFrom != null)
}

class PlanViewModel(private val api: MizanApi, private val id: String) : LoadingViewModel<PlanPage>() {
    private val listKey = IdempotencyKey<String>()
    private val templateKey = IdempotencyKey<NewPlanTemplate>()
    private var wantsSwaps = false
    private var swapped: Swapped? = null
    private var template: String? = null
    private val logger = EntryLogger(api, viewModelScope) { reload() }
    val logging: StateFlow<Logging> = logger.state

    private val _list = MutableStateFlow<String?>(null)

    /** The shopping list that was just made, until its page is open. */
    val list: StateFlow<String?> = _list.asStateFlow()

    override suspend fun load(): PlanPage = coroutineScope {
        val sent = logging.value.sent
        val person = async { api.signedIn() }
        val plan = api.mealPlan(id)
        val viewer = person.await()
        PlanPage(plan, viewer.id, viewer.keepsTemplates, swaps(plan), swapped, template).also { logger.seen(sent) }
    }

    private suspend fun swaps(plan: MealPlan): PlanSwaps? {
        if (!plan.canEdit || plan.totalCost == null || !(wantsSwaps || plan.isOverBudget)) return null
        return try {
            api.planSwaps(id)
        } catch (e: IOException) {
            // The plan can be read without them.
            if (wantsSwaps) throw e else null
        }
    }

    fun findSwaps() {
        wantsSwaps = true
        refresh()
    }

    fun swap(plan: MealPlan, swap: PlanSwap) = change {
        val entry = plan.days.firstNotNullOfOrNull { day ->
            day.slots.firstNotNullOfOrNull { slot -> slot.entries.find { it.id == swap.entryId }?.asSaved(day.dayIndex, slot.slot) }
        }
        api.changePlanEntry(id, swap.entryId, swap.entry)
        swapped = entry?.let { Swapped(swap.fromName, swap.toName, swap.entryId, it) }
    }

    fun undoSwap() = change {
        swapped?.let { api.changePlanEntry(id, it.entryId, it.entry) }
        swapped = null
    }

    fun removeEntry(entryId: String) = change {
        api.removePlanEntry(id, entryId)
        if (swapped?.entryId == entryId) swapped = null
    }

    fun removeSession(sessionId: String) = change { api.removePrepSession(id, sessionId) }

    fun saveAsTemplate(plan: MealPlan, name: String) = change {
        val new = plan.asTemplate(name)
        val _ = api.createPlanTemplate(new, templateKey.of(new))
        templateKey.done()
        template = name
    }

    fun log(day: PlanDay, entry: PlanEntry) =
        logger.log(id, listOf(entry), day.date?.let(LocalDate::parse) ?: LocalDate.now())

    fun answer(accept: Boolean) = change { api.answerPlanDraft(id, accept) }

    fun setStatus(status: String) = change { api.setPlanStatus(id, status) }

    fun makeList(name: String) = change {
        val made = api.makeListFromPlan(id, name, listKey.of(name))
        listKey.done()
        _list.value = made
    }

    fun listOpened() {
        _list.value = null
    }

    fun delete() = finish(Next.Close) { api.deletePlan(id) }
}

private val MealPlan.isOverBudget get() = budget?.over == true || days.any { it.overBudget == true }

/** The plan's days without its dates. Its cooking sessions have no ids there, so an entry names the place of its own. */
private fun MealPlan.asTemplate(name: String) = NewPlanTemplate(
    name,
    description,
    durationDays,
    people,
    rules,
    days.flatMap { day ->
        day.slots.flatMap { slot ->
            slot.entries.map { entry ->
                val session = prepSessions.indexOfFirst { it.id == entry.prepSessionId }.takeIf { it >= 0 }
                entry.asSaved(day.dayIndex, slot.slot).copy(prepSessionId = null, prepSessionIndex = session)
            }
        }
    },
    prepSessions.map { SavePrepSession(it.dayIndex, it.title, it.notes) },
)
