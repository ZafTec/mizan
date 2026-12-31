package com.zaftech.mizan

import com.zaftech.mizan.api.ChangePlanStatus
import com.zaftech.mizan.api.MadeShoppingList
import com.zaftech.mizan.api.MealPlan
import com.zaftech.mizan.api.MealPlanPage
import com.zaftech.mizan.api.MealPlanSummary
import com.zaftech.mizan.api.MizanJson
import com.zaftech.mizan.api.PlanDay
import com.zaftech.mizan.api.PlanDayView
import com.zaftech.mizan.api.PlanEntry
import com.zaftech.mizan.api.PlanRules
import com.zaftech.mizan.api.PlanSlot
import com.zaftech.mizan.api.PlanTotals
import com.zaftech.mizan.api.PlanViolation
import okhttp3.HttpUrl
import java.time.LocalDate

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
        if (parts.isEmpty()) return 200 to MizanJson.encodeToString(MealPlanPage(plans.values.map(::summary)))
        if (parts[0] == "day") return today(url.queryParameter("date"))
        val plan = plans[parts[0]] ?: return 404 to "{}"
        return when (parts.getOrNull(1)) {
            null -> if (method == "DELETE") {
                plans.remove(plan.id)
                204 to ""
            } else {
                200 to MizanJson.encodeToString(plan)
            }
            "status" -> status(plan, MizanJson.decodeFromString<ChangePlanStatus>(body).status)
            "accept" -> status(plan, "Active")
            "decline" -> status(plan, "Archived")
            "shopping-list" -> {
                plans[plan.id] = plan.copy(shoppingListId = "week")
                201 to MizanJson.encodeToString(MadeShoppingList("week"))
            }
            else -> log(plan, parts[2], key)
        }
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
                PlanEntry("oats", "Food", foodId = "food-1", foodName = "Oats", grams = 80.0, nutrition = PlanTotals(300.0)),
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
}
