package com.zaftech.mizan.ui.more

import androidx.annotation.StringRes
import com.zaftech.mizan.R

/** The tabs of More. */
enum class MoreTab(@get:StringRes val title: Int) {
    Food(R.string.food),
    Training(R.string.training),
    Progress(R.string.progress),
    Account(R.string.account),
}

/**
 * Everything that Today does not open by itself, in the order of its tab.
 * One without a [tab] has its icon at the top or is inside another page, and is found by the search.
 */
enum class MorePage(
    val tab: MoreTab?,
    @get:StringRes val title: Int,
    @get:StringRes val detail: Int?,
    /** What else a person may call it. */
    @get:StringRes val words: Int,
) {
    Ideas(MoreTab.Food, R.string.meal_ideas, R.string.meal_ideas_detail, R.string.meal_ideas_words),
    Plans(MoreTab.Food, R.string.meal_plans, R.string.meal_plans_detail, R.string.meal_plans_words),
    Recipes(MoreTab.Food, R.string.recipes, R.string.recipes_detail, R.string.recipes_words),
    ShoppingLists(MoreTab.Food, R.string.shopping_lists, R.string.shopping_lists_detail, R.string.shopping_lists_words),
    Foods(MoreTab.Food, R.string.foods, R.string.foods_detail, R.string.foods_words),

    Workouts(MoreTab.Training, R.string.workouts, R.string.workouts_detail, R.string.workouts_words),
    Circle(MoreTab.Training, R.string.training_circle, R.string.training_circle_detail, R.string.training_circle_words),
    Coach(MoreTab.Training, R.string.coach, R.string.coach_detail, R.string.coach_words),

    /** Only for a trainer. */
    Clients(MoreTab.Training, R.string.your_clients, R.string.your_clients_detail, R.string.your_clients_words),

    Goal(MoreTab.Progress, R.string.goal, R.string.goal_detail, R.string.goal_words),
    Trends(MoreTab.Progress, R.string.trends, R.string.progress_detail, R.string.trends_words),
    History(MoreTab.Progress, R.string.history, R.string.history_detail, R.string.history_words),
    Measurements(MoreTab.Progress, R.string.measurements, R.string.measurements_detail, R.string.measurements_words),
    Habits(MoreTab.Progress, R.string.habits, R.string.habits_detail, R.string.habits_words),
    Achievements(MoreTab.Progress, R.string.achievements, R.string.achievements_detail, R.string.achievements_words),

    Settings(MoreTab.Account, R.string.settings, R.string.settings_detail, R.string.settings_words),
    Subscription(MoreTab.Account, R.string.subscription, R.string.subscription_detail, R.string.subscription_words),
    Household(MoreTab.Account, R.string.household, R.string.household_detail, R.string.household_words),
    Privacy(MoreTab.Account, R.string.privacy_policy, null, R.string.privacy_policy_words),
    SignOut(MoreTab.Account, R.string.sign_out, null, R.string.sign_out_words),

    Ask(null, R.string.ask_mizan, R.string.ask_mizan_detail, R.string.ask_mizan_words),
    Notices(null, R.string.notifications, R.string.notifications_detail, R.string.notifications_words),
    Reminders(null, R.string.reminders, R.string.reminders_detail, R.string.reminders_words),
    NoticeSettings(null, R.string.notification_settings, R.string.notification_settings_detail, R.string.notification_settings_words),
    Apps(null, R.string.connected_apps, R.string.connected_apps_detail, R.string.connected_apps_words),
    Telegram(null, R.string.telegram, R.string.telegram_detail, R.string.telegram_words),
}
