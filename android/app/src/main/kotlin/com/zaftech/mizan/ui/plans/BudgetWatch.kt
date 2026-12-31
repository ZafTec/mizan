package com.zaftech.mizan.ui.plans

import com.zaftech.mizan.api.BudgetCheck
import com.zaftech.mizan.api.MizanApi
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Job
import kotlinx.coroutines.delay
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.launch
import java.io.IOException
import kotlin.time.Duration.Companion.milliseconds

/** Asks Mizan whether a typed budget reaches the targets, while the person types. */
class BudgetWatch(private val api: MizanApi, private val scope: CoroutineScope) {
    private val _check = MutableStateFlow<BudgetCheck?>(null)

    /** Null without a budget, and while an answer is on its way. */
    val check: StateFlow<BudgetCheck?> = _check.asStateFlow()

    private var asking: Job? = null
    private var asked: Any? = null

    fun see(form: PlanForm) {
        val rules = form.rules()
        val people = form.peopleCount
        if (asked == rules to people) return
        asked = rules to people
        asking?.cancel()
        _check.value = null
        if (people == null || form.missing == PlanMissing.Targets || !form.isBudget) return
        if (rules.weeklyBudget == null && rules.dailyBudget == null) return
        asking = scope.launch {
            delay(TYPING_PAUSE)
            try {
                _check.value = api.checkBudget(rules, people)
            } catch (_: IOException) {
                // The plan can be made without this advice.
            }
        }
    }
}

private val TYPING_PAUSE = 500.milliseconds
