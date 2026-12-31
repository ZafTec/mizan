package com.zaftech.mizan.ui.plans

import androidx.annotation.StringRes
import com.zaftech.mizan.R
import com.zaftech.mizan.api.ChangeMealPlan
import com.zaftech.mizan.api.MealPlan
import com.zaftech.mizan.api.PlanEntry
import com.zaftech.mizan.api.PlanRules
import com.zaftech.mizan.api.PrepSession
import com.zaftech.mizan.api.SavePlanEntry
import com.zaftech.mizan.api.SavePrepSession
import com.zaftech.mizan.ui.typed
import com.zaftech.mizan.ui.typedAmount
import kotlinx.serialization.Serializable
import java.time.LocalDate
import java.time.LocalTime
import java.time.format.DateTimeFormatter

internal const val LONGEST_PLAN = 31
private const val MOST_PEOPLE = 20
private const val MOST_CALORIES = 10_000
private const val MOST_GRAMS = 1_000
private const val MOST_MONEY = 1_000_000

/** Why a form cannot be saved yet. */
interface Missing {
    @get:StringRes val text: Int
}

/** Why a plan or a part of it cannot be saved yet. */
enum class PlanMissing(@param:StringRes override val text: Int) : Missing {
    Days(R.string.plan_wrong_days),
    DraftDays(R.string.plan_wrong_draft_days),
    People(R.string.plan_wrong_people),
    Budget(R.string.plan_wrong_budget),
    Targets(R.string.plan_wrong_targets),
    Window(R.string.plan_half_window),
    CookingDay(R.string.plan_needs_cooking_day),
    BothFoods(R.string.plan_food_in_both),
    Template(R.string.plan_needs_template),
    Dish(R.string.entry_needs_dish),
    Amount(R.string.entry_needs_amount),
    Text(R.string.entry_needs_text),
    Note(R.string.entry_needs_note),
    Title(R.string.session_needs_title),
}

/** The API's modes, in the order they are offered. */
enum class MacroMode(@param:StringRes val label: Int, @param:StringRes val hint: Int) {
    None(R.string.macro_none, R.string.macro_none_hint),
    Keto(R.string.macro_keto, R.string.macro_keto_hint),
    HighProtein(R.string.macro_high_protein, R.string.macro_high_protein_hint),
    Custom(R.string.macro_custom, R.string.macro_custom_hint),
}

/** Its [name] is null until it is known. */
data class PickedFood(val id: String, val name: String?)

/** What a person types about a plan as a whole. */
data class PlanForm(
    val name: String = "",
    val start: LocalDate? = null,
    val days: String = "7",
    val people: String = "1",
    val weekly: String = "",
    val daily: String = "",
    val currency: String? = null,
    val mode: MacroMode = MacroMode.None,
    val calories: String = "",
    val protein: String = "",
    val carbs: String = "",
    val fat: String = "",
    val from: LocalTime? = null,
    val until: LocalTime? = null,
    val inBatches: Boolean = false,
    val cookingDays: Set<Int> = emptySet(),
    val allowed: List<PickedFood> = emptyList(),
    val forbidden: List<PickedFood> = emptyList(),
) {
    val dayCount: Int? get() = whole(days, LONGEST_PLAN)

    /** One when nothing is typed. */
    val peopleCount: Int? get() = if (people.isBlank()) 1 else whole(people, MOST_PEOPLE)

    val missing: PlanMissing?
        get() = when {
            dayCount == null -> PlanMissing.Days
            peopleCount == null -> PlanMissing.People
            !isBudget -> PlanMissing.Budget
            !(fits(calories, MOST_CALORIES) && listOf(protein, carbs, fat).all { fits(it, MOST_GRAMS) }) -> PlanMissing.Targets
            (from == null) != (until == null) -> PlanMissing.Window
            inBatches && cooking.isEmpty() -> PlanMissing.CookingDay
            allowed.any { food -> forbidden.any { it.id == food.id } } -> PlanMissing.BothFoods
            else -> null
        }

    val isBudget get() = fits(weekly, MOST_MONEY) && fits(daily, MOST_MONEY)

    /** A shorter plan leaves out the days it no longer has. */
    private val cooking get() = cookingDays.filter { it < (dayCount ?: LONGEST_PLAN) }.sorted()

    fun rules() = PlanRules(
        macroMode = mode.name,
        targetCalories = typedAmount(calories),
        targetProtein = typedAmount(protein),
        maxCarbs = typedAmount(carbs),
        targetFat = typedAmount(fat),
        eatingWindowStart = from?.format(CLOCK),
        eatingWindowEnd = until?.format(CLOCK),
        allowedFoodIds = allowed.map(PickedFood::id),
        forbiddenFoodIds = forbidden.map(PickedFood::id),
        weeklyBudget = typedAmount(weekly),
        dailyBudget = typedAmount(daily),
        currency = currency.takeIf { weekly.isNotBlank() || daily.isNotBlank() },
        prepStyle = if (inBatches) "Batch" else "Daily",
        batchDays = if (inBatches) cooking else emptyList(),
    )

    /** The [plan] with what was typed, or null while something is [missing]. */
    fun change(plan: MealPlan): ChangeMealPlan? =
        if (missing != null) {
            null
        } else {
            ChangeMealPlan(name.trim().ifEmpty { null }, plan.description, start?.toString(), dayCount!!, peopleCount!!, rules())
        }

    companion object {
        fun of(plan: MealPlan): PlanForm {
            val rules = plan.rules
            return PlanForm(
                name = plan.name.orEmpty(),
                start = plan.startDate?.let(LocalDate::parse),
                days = plan.durationDays.toString(),
                people = plan.people.toString(),
                weekly = typed(rules.weeklyBudget),
                daily = typed(rules.dailyBudget),
                currency = rules.currency,
                mode = MacroMode.entries.find { it.name == rules.macroMode } ?: MacroMode.None,
                calories = typed(rules.targetCalories),
                protein = typed(rules.targetProtein),
                carbs = typed(rules.maxCarbs),
                fat = typed(rules.targetFat),
                from = rules.eatingWindowStart?.let(LocalTime::parse),
                until = rules.eatingWindowEnd?.let(LocalTime::parse),
                inBatches = rules.prepStyle == "Batch",
                cookingDays = rules.batchDays.toSet(),
                allowed = rules.allowedFoodIds.map { PickedFood(it, null) },
                forbidden = rules.forbiddenFoodIds.map { PickedFood(it, null) },
            )
        }
    }
}

private val CLOCK = DateTimeFormatter.ofPattern("HH:mm:ss")

private fun whole(text: String, most: Int): Int? = text.trim().toIntOrNull()?.takeIf { it in 1..most }

/** Nothing typed fits as well. */
private fun fits(text: String, most: Int): Boolean = text.isBlank() || typedAmount(text)?.let { it <= most } == true

/** The entry as it stands, with every amount to its last decimal. */
internal fun PlanEntry.asSaved(day: Int, slot: String) =
    SavePlanEntry(day, slot, kind, recipeId, servings, foodId, grams, text, notes, sortOrder, prepSessionId)

enum class EntryKind(@param:StringRes val label: Int) {
    Dish(R.string.entry_dish),
    Text(R.string.entry_text),
    Note(R.string.entry_note),
}

/** One entry of a day. Without an [id] it is a new one. */
@Serializable
data class EntryForm(
    val id: String?,
    val day: Int,
    val slot: String,
    val kind: EntryKind = EntryKind.Dish,
    val recipeId: String? = null,
    val foodId: String? = null,
    val name: String = "",
    val amount: String = "",
    val text: String = "",
    val notes: String = "",
    val session: String? = null,
    val sortOrder: Int = 0,
) {
    val isPicked get() = recipeId != null || foodId != null

    val missing: PlanMissing?
        get() = when (kind) {
            EntryKind.Dish -> if (!isPicked) PlanMissing.Dish else if (typedAmount(amount) == null) PlanMissing.Amount else null
            EntryKind.Text -> PlanMissing.Text.takeIf { text.isBlank() }
            EntryKind.Note -> PlanMissing.Note.takeIf { text.isBlank() }
        }

    fun save(): SavePlanEntry? {
        if (missing != null) return null
        val base = SavePlanEntry(day, slot, kind.name, notes = notes.trim().ifEmpty { null }, sortOrder = sortOrder, prepSessionId = session)
        return when (kind) {
            EntryKind.Dish -> if (recipeId != null) {
                base.copy(kind = "Recipe", recipeId = recipeId, servings = typedAmount(amount))
            } else {
                base.copy(kind = "Food", foodId = foodId, grams = typedAmount(amount))
            }
            EntryKind.Text -> base.copy(text = text.trim())
            EntryKind.Note -> base.copy(text = text.trim(), notes = null, prepSessionId = null)
        }
    }

    companion object {
        fun of(entry: PlanEntry, day: Int, slot: String) = EntryForm(
            entry.id,
            day,
            slot,
            EntryKind.entries.find { it.name == entry.kind } ?: EntryKind.Dish,
            entry.recipeId,
            entry.foodId,
            entry.recipeTitle ?: entry.foodName.orEmpty(),
            typed(if (entry.recipeId != null) entry.servings else entry.grams),
            entry.text.orEmpty(),
            entry.notes.orEmpty(),
            entry.prepSessionId,
            entry.sortOrder,
        )
    }
}

/** Without an [id] it is a new one. */
@Serializable
data class SessionForm(val id: String?, val day: Int, val title: String = "", val notes: String = "") {
    val missing: PlanMissing? get() = PlanMissing.Title.takeIf { title.isBlank() }

    fun save(): SavePrepSession? = if (missing != null) null else SavePrepSession(day, title.trim(), notes.trim().ifEmpty { null })

    companion object {
        fun of(session: PrepSession) = SessionForm(session.id, session.dayIndex, session.title, session.notes.orEmpty())
    }
}
