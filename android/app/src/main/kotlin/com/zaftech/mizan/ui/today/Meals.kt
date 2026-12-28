package com.zaftech.mizan.ui.today

import com.zaftech.mizan.api.Diary
import com.zaftech.mizan.api.Totals

/** One meal of the day as the screen lists it. [totals] is null when nothing was logged. */
data class Meal(val type: String, val totals: Totals?, val lines: List<MealLine>)

/** A food, or a recipe that the diary holds as a group of rows. */
data class MealLine(val id: String, val isGroup: Boolean, val name: String, val grams: Double?, val totals: Totals)

private val ALWAYS_SHOWN = listOf("BREAKFAST", "LUNCH", "DINNER", "SNACK")
private val ORDER = ALWAYS_SHOWN + "DRINK"

internal fun Diary.byMeal(): List<Meal> {
    val totals = meals.associate { it.mealType.uppercase() to it.totals }
    val groupTotals = groups.associate { it.groupId to it.totals }
    val rows = entries.groupBy { it.mealType.uppercase() }
    val types = (ORDER + rows.keys).distinct().filter { it in ALWAYS_SHOWN || it in rows }

    return types.map { type ->
        val lines = rows[type].orEmpty().distinctBy { it.groupId ?: it.id }.map { entry ->
            val group = entry.groupId?.let(groupTotals::get)
            if (entry.groupId != null && group != null) {
                MealLine(entry.groupId, true, entry.groupName ?: entry.name, null, group)
            } else {
                MealLine(
                    entry.id, false, entry.name, entry.amountGrams,
                    Totals(
                        entry.calories ?: 0.0, entry.proteinGrams ?: 0.0,
                        entry.carbsGrams ?: 0.0, entry.fatGrams ?: 0.0,
                    ),
                )
            }
        }
        Meal(type, totals[type], lines)
    }
}
