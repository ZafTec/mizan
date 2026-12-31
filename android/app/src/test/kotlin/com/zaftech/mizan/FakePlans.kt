package com.zaftech.mizan

import com.zaftech.mizan.api.ApplyPlanTemplate
import com.zaftech.mizan.api.BudgetCheck
import com.zaftech.mizan.api.ChangeMealPlan
import com.zaftech.mizan.api.ChangePlanStatus
import com.zaftech.mizan.api.DraftMealPlan
import com.zaftech.mizan.api.MadeShoppingList
import com.zaftech.mizan.api.MealPlan
import com.zaftech.mizan.api.MealPlanPage
import com.zaftech.mizan.api.MealPlanSummary
import com.zaftech.mizan.api.MizanJson
import com.zaftech.mizan.api.NewMealPlan
import com.zaftech.mizan.api.NewPlanTemplate
import com.zaftech.mizan.api.PlanBudget
import com.zaftech.mizan.api.PlanDay
import com.zaftech.mizan.api.PlanDayView
import com.zaftech.mizan.api.PlanEntry
import com.zaftech.mizan.api.PlanRules
import com.zaftech.mizan.api.PlanSlot
import com.zaftech.mizan.api.PlanSwap
import com.zaftech.mizan.api.PlanSwaps
import com.zaftech.mizan.api.PlanTemplate
import com.zaftech.mizan.api.PlanTotals
import com.zaftech.mizan.api.PlanViolation
import com.zaftech.mizan.api.PrepSession
import com.zaftech.mizan.api.SavePlanEntry
import com.zaftech.mizan.api.SavePrepSession
import java.time.LocalDate
import kotlinx.serialization.json.JsonObject
import okhttp3.HttpUrl

/** The meal plans of the API: one that runs today, and a coach's draft. */
class FakePlans {
    /** Off, so that the other stories have a Today without a plan. */
    @Volatile
    var coversToday = false

    /** Takes the entry but loses the answer. */
    @Volatile
    var losesAnswer = false

    /** The API's reason for refusing to log. */
    @Volatile
    var refuses: String? = null

    /** The week costs too much, and rice is cheaper than oats. */
    @Volatile
    var overBudget = false

    /** The assistant's reason for not writing a plan. */
    @Volatile
    var cannotDraft: String? = null

    val templates = mutableListOf(
        PlanTemplate("mine", "Fasting week", durationDays = 7, people = 2, ownerId = "user-1", entryCount = 9),
        PlanTemplate("theirs", "First week", durationDays = 5, entryCount = 4),
    )

    private val today = LocalDate.now()
    private val loggedKeys = mutableMapOf<String, String>()

    private val plans = linkedMapOf(
        "week" to MealPlan(
            id = "week",
            name = "Cutting week",
            status = "Active",
            startDate = today.minusDays(1).toString(),
            endDate = today.plusDays(1).toString(),
            durationDays = 3,
            canEdit = true,
            currency = "ETB",
            days = listOf(-1L, 0L, 1L).mapIndexed { index, ago -> day(index, today.plusDays(ago), if (ago == 0L) entries() else emptyList()) },
            entryCount = 3,
            prepSessions = listOf(PrepSession("batch", 0, today.minusDays(1).toString(), "Stew for the week")),
        ),
        "draft" to MealPlan(
            id = "draft",
            name = "Lean bulk",
            status = "Draft",
            durationDays = 1,
            authoredByUserId = "coach-1",
            authoredByName = "Sara",
            days = listOf(day(0, null, entries())),
            entryCount = 3,
        ),
    )

    /** How often each entry is in the diary. */
    val logged = mutableMapOf<String, Int>()

    @Synchronized
    fun answer(method: String, url: HttpUrl, body: String, key: String?): Pair<Int, String>? {
        val path = url.encodedPath.removePrefix("/api/MealPlans").takeIf { it != url.encodedPath } ?: return null
        val parts = path.split('/').filter { it.isNotEmpty() }
        if (parts.isEmpty() && method == "POST") {
            val new = MizanJson.decodeFromString<NewMealPlan>(body)
            return made(new.name, new.durationDays, new.people, new.rules)
        }
        if (parts.isEmpty()) return 200 to MizanJson.encodeToString(MealPlanPage(plans.values.map(::summary)))
        if (parts[0] == "day") return today(url.queryParameter("date"))
        if (parts[0] == "templates") return templates(method, parts, body)
        if (parts[0] == "generate") return draft(MizanJson.decodeFromString(body))
        if (parts[0] == "budget-check") {
            val short = url.queryParameter("WeeklyBudget")!!.toDouble() < 900
            return 200 to MizanJson.encodeToString(BudgetCheck(if (short) "short" else "enough", "This budget is enough.", 900.0, "ETB"))
        }
        val plan = plans[parts[0]] ?: return 404 to "{}"
        return when (parts.getOrNull(1)) {
            null -> when (method) {
                "DELETE" -> {
                    plans.remove(plan.id)
                    204 to ""
                }
                "PUT" -> {
                    val change = MizanJson.decodeFromString<ChangeMealPlan>(body)
                    plans[plan.id] = plan.copy(
                        name = change.name, durationDays = change.durationDays, rules = change.rules, days = plan.days.take(change.durationDays),
                    )
                    204 to ""
                }
                else -> 200 to MizanJson.encodeToString(if (overBudget) plan.tooDear() else plan)
            }
            "swaps" -> 200 to MizanJson.encodeToString(PlanSwaps("ETB", if (hasOats(plan)) listOf(RICE_FOR_OATS) else emptyList()))
            "prep-sessions" -> session(method, plan, parts.getOrNull(2), body)
            "status" -> status(plan, MizanJson.decodeFromString<ChangePlanStatus>(body).status)
            "accept" -> status(plan, "Active")
            "decline" -> status(plan, "Archived")
            "shopping-list" -> {
                plans[plan.id] = plan.copy(shoppingListId = "week")
                201 to MizanJson.encodeToString(MadeShoppingList("week"))
            }
            else -> if (parts.lastOrNull() == "log") log(plan, parts[2], key) else entry(method, plan, parts.getOrNull(2), body)
        }
    }

    /** The person drafts a plan as someone's coach. */
    @Synchronized
    fun draftForClient(name: String?, days: Int, people: Int): Pair<Int, String> {
        val answer = made(name, days, people, PlanRules())
        plans["new"] = plans.getValue("new").copy(status = "Draft", authoredByUserId = "user-1")
        return answer
    }

    private fun made(name: String?, days: Int, people: Int, rules: PlanRules, status: String = "Active"): Pair<Int, String> {
        plans["new"] = MealPlan(
            "new", name, status = status, durationDays = days, people = people, rules = rules, canEdit = true, currency = "ETB",
            days = List(days) { day(it, today.plusDays(it.toLong()), emptyList()) },
            generatedFrom = JsonObject(emptyMap()).takeIf { status == "Draft" },
        )
        return 201 to """{"id":"new"}"""
    }

    private fun templates(method: String, parts: List<String>, body: String): Pair<Int, String> = when {
        parts.getOrNull(2) == "apply" -> {
            val plan = MizanJson.decodeFromString<ApplyPlanTemplate>(body)
            val template = templates.first { it.id == parts[1] }
            made(plan.name ?: template.name, template.durationDays, plan.people, template.rules)
        }
        method == "DELETE" -> {
            templates.removeAll { it.id == parts[1] }
            204 to ""
        }
        method == "POST" -> {
            val new = MizanJson.decodeFromString<NewPlanTemplate>(body)
            templates += PlanTemplate("saved", new.name, durationDays = new.durationDays, ownerId = "user-1", entryCount = new.entries.size)
            201 to """{"id":"saved"}"""
        }
        else -> 200 to MizanJson.encodeToString(templates.toList())
    }

    private fun draft(asked: DraftMealPlan): Pair<Int, String> {
        cannotDraft?.let { return 422 to """{"error":"$it","errorCode":"plan_needs_foods"}""" }
        val _ = made(asked.name ?: "Your draft", asked.durationDays, asked.people, asked.rules ?: PlanRules(), "Draft")
        return 200 to """{"drafts":[{"plan":{"id":"new"},"violations":[]}],"skipped":[]}"""
    }

    private fun entry(method: String, plan: MealPlan, id: String?, body: String): Pair<Int, String> {
        val without = plan.days.map { day -> day.copy(slots = day.slots.map { it.copy(entries = it.entries.filter { old -> old.id != id }) }) }
        if (method == "DELETE") {
            plans[plan.id] = plan.copy(days = without)
            return 204 to ""
        }
        val new = MizanJson.decodeFromString<SavePlanEntry>(body)
        val entry = PlanEntry(
            id ?: "added", new.kind, new.recipeId, "Shiro".takeIf { new.recipeId != null }, new.servings, new.foodId,
            FOODS[new.foodId], new.grams, new.text, new.notes, new.sortOrder, new.prepSessionId,
        )
        plans[plan.id] = plan.copy(entryCount = plan.entryCount + 1, days = without.map { day ->
            if (day.dayIndex != new.dayIndex) return@map day
            val slot = day.slots.find { it.slot == new.slot } ?: PlanSlot(new.slot, emptyList())
            day.copy(slots = day.slots - slot + slot.copy(entries = slot.entries + entry))
        })
        return if (id == null) 201 to """{"id":"added"}""" else 204 to ""
    }

    private fun session(method: String, plan: MealPlan, id: String?, body: String): Pair<Int, String> {
        val others = plan.prepSessions.filter { it.id != id }
        if (method == "DELETE") {
            plans[plan.id] = plan.copy(prepSessions = others)
            return 204 to ""
        }
        val new = MizanJson.decodeFromString<SavePrepSession>(body)
        plans[plan.id] = plan.copy(prepSessions = others + PrepSession(id ?: "cooked", new.dayIndex, null, new.title, new.notes))
        return if (id == null) 201 to """{"id":"cooked"}""" else 204 to ""
    }

    private fun hasOats(plan: MealPlan) = plan.days.any { day -> day.slots.any { slot -> slot.entries.any { it.foodId == "food-1" } } }

    private fun MealPlan.tooDear(): MealPlan {
        val cost = if (hasOats(this)) 1200.0 else 900.0
        return copy(totalCost = cost, weeklyCost = cost, budget = PlanBudget(1000.0, "ETB", spent = cost, over = cost > 1000))
    }

    private fun today(date: String?): Pair<Int, String> {
        val plan = plans["week"]
        val day = plan?.days?.find { it.date == date }
        if (!coversToday || plan == null || day == null) return 404 to """{"error":"No active plan.","errorCode":"no_active_plan"}"""
        return 200 to MizanJson.encodeToString(PlanDayView(plan.id, plan.name, day, PlanRules(eatingWindowEnd = "20:00:00")))
    }

    private fun status(plan: MealPlan, status: String): Pair<Int, String> {
        plans[plan.id] = plan.copy(status = status, canEdit = true)
        return 204 to ""
    }

    private fun log(plan: MealPlan, entry: String, key: String?): Pair<Int, String> {
        refuses?.let { return 400 to """{"error":"$it","errorCode":"validation_failed"}""" }
        if (loggedKeys.put(entry, key.orEmpty()) != key) logged.merge(entry, 1, Int::plus)
        plans[plan.id] = plan.copy(days = plan.days.map { day ->
            day.copy(slots = day.slots.map { slot ->
                slot.copy(entries = slot.entries.map { if (it.id == entry) it.copy(logged = true) else it })
            })
        })
        if (losesAnswer) {
            losesAnswer = false
            return 503 to "{}"
        }
        return 200 to "{}"
    }

    private fun summary(plan: MealPlan) = MealPlanSummary(
        plan.id, plan.name, plan.status, plan.startDate, plan.endDate, plan.durationDays,
        userId = "user-1",
        authoredByUserId = plan.authoredByUserId,
        authoredByName = plan.authoredByName,
        entryCount = plan.entryCount,
    )

    private fun entries() = listOf(
        PlanSlot("DINNER", listOf(PlanEntry("stew", "Recipe", recipeId = "recipe-1", recipeTitle = "Lentil stew", servings = 2.0, nutrition = PlanTotals(610.0)))),
        PlanSlot(
            "BREAKFAST",
            listOf(
                PlanEntry("oats", "Food", foodId = "food-1", foodName = "Oats", grams = 80.0, prepSessionId = "batch", nutrition = PlanTotals(300.0)),
                PlanEntry("out", "Text", text = "Coffee with Hana"),
            ),
        ),
    )

    private fun day(index: Int, date: LocalDate?, slots: List<PlanSlot>) = PlanDay(
        index,
        date?.toString(),
        slots,
        PlanTotals(slots.sumOf { slot -> slot.entries.sumOf { it.nutrition?.calories ?: 0.0 } }),
        entryCount = slots.sumOf { it.entries.size },
        violations = if (slots.isEmpty()) emptyList() else listOf(PlanViolation("Protein is 40 g under the target.", "protein", index)),
    )

    private companion object {
        val FOODS = mapOf("food-1" to "Oats", "rice" to "White rice, cooked")
        val RICE_FOR_OATS = PlanSwap("oats", 1, "BREAKFAST", "Oats", "Rice", 300.0, SavePlanEntry(1, "BREAKFAST", "Food", foodId = "rice", grams = 80.0))
    }
}
