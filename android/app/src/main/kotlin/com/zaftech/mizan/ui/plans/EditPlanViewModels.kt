package com.zaftech.mizan.ui.plans

import androidx.annotation.StringRes
import androidx.lifecycle.viewModelScope
import com.zaftech.mizan.R
import com.zaftech.mizan.api.ApplyPlanTemplate
import com.zaftech.mizan.api.ApplyTemplateForClient
import com.zaftech.mizan.api.DraftMealPlan
import com.zaftech.mizan.api.HouseholdSummary
import com.zaftech.mizan.api.IdempotencyKey
import com.zaftech.mizan.api.MealPlan
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.api.NewMealPlan
import com.zaftech.mizan.api.NewPlanBudget
import com.zaftech.mizan.api.PlanTemplate
import com.zaftech.mizan.api.PrepSession
import com.zaftech.mizan.api.SavePlanEntry
import com.zaftech.mizan.api.SavePrepSession
import com.zaftech.mizan.ui.EditViewModel
import com.zaftech.mizan.ui.LoadingViewModel
import com.zaftech.mizan.ui.typedAmount
import java.io.IOException
import java.time.LocalDate
import kotlinx.coroutines.async
import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update
import kotlinx.coroutines.launch
import kotlinx.serialization.Serializable

/** The longest plan that the assistant writes at once. */
private const val LONGEST_DRAFT = 14

enum class PlanFrom(@param:StringRes val label: Int) {
    Empty(R.string.plan_from_empty),
    Template(R.string.plan_from_template),
    Assistant(R.string.plan_from_assistant),
}

data class NewPlanForm(
    val from: PlanFrom = PlanFrom.Empty,
    val plan: PlanForm = PlanForm(start = LocalDate.now()),
    val template: PlanTemplate? = null,
    val wishes: String = "",
    /** Whether the active household sees it too. */
    val shared: Boolean = false,
) {
    val missing: PlanMissing?
        get() = when (from) {
            PlanFrom.Empty -> plan.missing
            PlanFrom.Template -> if (template == null) PlanMissing.Template else basics
            PlanFrom.Assistant -> if ((plan.dayCount ?: 0) !in 1..LONGEST_DRAFT) PlanMissing.DraftDays else plan.missing
        }

    private val basics: PlanMissing?
        get() = when {
            plan.peopleCount == null -> PlanMissing.People
            !plan.isBudget -> PlanMissing.Budget
            else -> null
        }
}

/** With a [client], the plan is a draft for them, from the person as their coach. */
class NewPlanViewModel(private val api: MizanApi, private val client: String? = null) : EditViewModel<NewPlanForm>(NewPlanForm()) {
    private val key = IdempotencyKey<Any>()
    val finder = FoodFinder(api, viewModelScope)
    val budget = BudgetWatch(api, viewModelScope)

    private val _household = MutableStateFlow<HouseholdSummary?>(null)

    /** The active household, once it is known. */
    val household: StateFlow<HouseholdSummary?> = _household.asStateFlow()

    init {
        if (client == null) loadHousehold()
    }

    private fun loadHousehold() {
        viewModelScope.launch {
            try {
                _household.value = api.households().active
            } catch (_: IOException) {
                // The plan is then the person's own, as it is without the switch.
            }
        }
    }

    override fun change(edit: (NewPlanForm) -> NewPlanForm) {
        super.change(edit)
        budget.see(state.value.form.plan)
    }

    fun save() {
        val form = state.value.form
        if (form.missing != null) return
        val plan = form.plan
        val name = plan.name.trim().ifEmpty { null }
        val start = (plan.start ?: LocalDate.now()).toString()
        val people = plan.peopleCount ?: return
        val household = household.value?.id?.takeIf { form.shared }
        save {
            when (form.from) {
                PlanFrom.Empty -> {
                    // Its shopping list is made from the plan's page, once there is something to buy.
                    val new = NewMealPlan(household, name, start, plan.dayCount!!, people, plan.rules(), makeShoppingList = false)
                    if (client == null) api.createPlan(new, key.of(new)) else api.createClientPlan(client, new, key.of(new))
                }
                PlanFrom.Template -> {
                    val budget = NewPlanBudget(typedAmount(plan.weekly), typedAmount(plan.daily)).takeUnless { it.weekly == null && it.daily == null }
                    val template = form.template!!.id
                    if (client == null) {
                        val new = ApplyPlanTemplate(start, name, people, budget, makeShoppingList = false, household)
                        api.applyPlanTemplate(template, new, key.of(template to new))
                    } else {
                        val new = ApplyTemplateForClient(template, start, name, people, budget)
                        api.applyTemplateForClient(client, new, key.of(new))
                    }
                }
                PlanFrom.Assistant -> {
                    val rules = plan.rules()
                    val new = DraftMealPlan(
                        name,
                        start,
                        plan.dayCount!!,
                        people,
                        rules.copy(weeklyBudget = null, dailyBudget = null, currency = null),
                        form.wishes.trim().ifEmpty { null },
                        listOfNotNull(rules.weeklyBudget),
                        rules.dailyBudget,
                    )
                    api.draftPlan(new, key.of(new))
                }
            }.also { key.done() }
        }
    }
}

data class PlanTemplates(val items: List<PlanTemplate>, val viewer: String?)

class PlanTemplatesViewModel(private val api: MizanApi) : LoadingViewModel<PlanTemplates>() {
    override suspend fun load(): PlanTemplates = coroutineScope {
        val templates = async { api.planTemplates() }
        val viewer = async { api.viewer() }
        PlanTemplates(templates.await(), viewer.await())
    }

    fun delete(template: PlanTemplate) = change { api.deletePlanTemplate(template.id) }
}

class EditPlanViewModel(private val api: MizanApi, private val plan: MealPlan) : EditViewModel<PlanForm>(PlanForm.of(plan)) {
    val finder = FoodFinder(api, viewModelScope)
    val budget = BudgetWatch(api, viewModelScope)

    private val _names = MutableStateFlow(emptyMap<String, String>())

    /** What the foods of the rules are called, which the plan itself does not say. */
    val names: StateFlow<Map<String, String>> = _names.asStateFlow()

    init {
        budget.see(state.value.form)
        (plan.rules.allowedFoodIds + plan.rules.forbiddenFoodIds).distinct().forEach(::name)
    }

    override fun change(edit: (PlanForm) -> PlanForm) {
        super.change(edit)
        budget.see(state.value.form)
    }

    fun save() {
        val change = state.value.form.change(plan) ?: return
        save {
            api.changePlan(plan.id, change)
            plan.id
        }
    }

    private fun name(id: String) {
        viewModelScope.launch {
            try {
                val name = api.food(id).name
                _names.update { it + (id to name) }
            } catch (_: IOException) {
                // It stays in the rules without its name.
            }
        }
    }
}

/** What the pages that change a part of a plan need to know of the whole. */
@Serializable
data class PlanOutline(
    val id: String,
    val start: String?,
    val days: Int,
    val sessions: List<PrepSession>,
    /** How many entries each meal of each day has, by [place]. */
    val entries: Map<String, Int>,
) {
    fun next(day: Int, slot: String): Int = entries[place(day, slot)] ?: 0

    companion object {
        fun of(plan: MealPlan) = PlanOutline(
            plan.id,
            plan.startDate,
            plan.durationDays,
            plan.prepSessions,
            plan.days.flatMap { day -> day.slots.map { place(day.dayIndex, it.slot) to it.entries.size } }.toMap(),
        )

        private fun place(day: Int, slot: String) = "$day/${slot.uppercase()}"
    }
}

class PlanEntryViewModel(private val api: MizanApi, private val plan: PlanOutline, entry: EntryForm) : EditViewModel<EntryForm>(entry) {
    private val key = IdempotencyKey<SavePlanEntry>()
    val finder = FoodFinder(api, viewModelScope)

    fun save() {
        val form = state.value.form
        val entry = form.save() ?: return
        save {
            if (form.id == null) {
                val new = entry.copy(sortOrder = plan.next(entry.dayIndex, entry.slot))
                api.addPlanEntry(plan.id, new, key.of(new)).also { key.done() }
            } else {
                form.id.also { api.changePlanEntry(plan.id, it, entry) }
            }
        }
    }
}

class PrepSessionViewModel(private val api: MizanApi, private val planId: String, session: SessionForm) :
    EditViewModel<SessionForm>(session) {
    private val key = IdempotencyKey<SavePrepSession>()

    fun save() {
        val form = state.value.form
        val session = form.save() ?: return
        save {
            if (form.id == null) {
                api.addPrepSession(planId, session, key.of(session)).also { key.done() }
            } else {
                form.id.also { api.changePrepSession(planId, it, session) }
            }
        }
    }
}
