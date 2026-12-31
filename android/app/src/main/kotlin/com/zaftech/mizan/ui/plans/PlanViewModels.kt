package com.zaftech.mizan.ui.plans

import androidx.lifecycle.viewModelScope
import com.zaftech.mizan.api.IdempotencyKey
import com.zaftech.mizan.api.MealPlan
import com.zaftech.mizan.api.MealPlanSummary
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.api.PlanDay
import com.zaftech.mizan.api.PlanEntry
import com.zaftech.mizan.ui.LoadingViewModel
import com.zaftech.mizan.ui.Next
import kotlinx.coroutines.async
import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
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

data class PlanPage(val plan: MealPlan, val viewer: String?) {
    val isFromCoach = plan.authoredByUserId != null && plan.authoredByUserId != viewer

    /** A coach's draft and the assistant's are the person's to accept or decline. */
    val canAnswer = plan.status == "Draft" && (isFromCoach || plan.generatedFrom != null)
}

class PlanViewModel(private val api: MizanApi, private val id: String) : LoadingViewModel<PlanPage>() {
    private val listKey = IdempotencyKey<String>()
    private val logger = EntryLogger(api, viewModelScope) { reload() }
    val logging: StateFlow<Logging> = logger.state

    private val _list = MutableStateFlow<String?>(null)

    /** The shopping list that was just made, until its page is open. */
    val list: StateFlow<String?> = _list.asStateFlow()

    override suspend fun load(): PlanPage = coroutineScope {
        val sent = logging.value.sent
        val plan = async { api.mealPlan(id) }
        val viewer = async { api.viewer() }
        PlanPage(plan.await(), viewer.await()).also { logger.seen(sent) }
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
