package com.zaftech.mizan.api

import kotlinx.serialization.Serializable

/** A day's check-in: which habits are done, and how many. */
@Serializable
data class DailyHabits(val done: Int, val habits: List<DailyHabit>)

/** [key] is breakfast, lunch, dinner, calories or protein; the last two have an [amount] and a [target] in kcal or grams. */
@Serializable
data class DailyHabit(val key: String, val done: Boolean, val amount: Double? = null, val target: Double? = null)

/** Days in a row with a meal logged. [atRisk] when today still lacks one. */
@Serializable
data class Streak(
    val currentStreak: Int,
    val longestStreak: Int,
    val isActiveToday: Boolean = false,
    val freezesAvailable: Int = 0,
    val atRisk: Boolean = false,
)

/** Every badge, and what the earned ones add up to. Without a next level the person is at the top. */
@Serializable
data class AchievementPage(
    val items: List<Achievement>,
    val totalCount: Int,
    val totalPoints: Int,
    val earnedCount: Int,
    val levelName: String,
    val levelIconUrl: String? = null,
    val levelFloor: Int = 0,
    val nextLevelAt: Int? = null,
    val nextLevelName: String? = null,
    val pointsToNextLevel: Int? = null,
)

/**
 * [iconUrl] is the badge in the size of a list, [largeIconUrl] at full size, and [foldingIconUrl] folding itself once;
 * an icon that an administrator uploaded does not fold.
 */
@Serializable
data class Achievement(
    val id: String,
    val slug: String,
    val name: String,
    val description: String? = null,
    val iconUrl: String? = null,
    val largeIconUrl: String? = null,
    val foldingIconUrl: String? = null,
    val points: Int = 0,
    val threshold: Int = 0,
    val progress: Int = 0,
    val isEarned: Boolean = false,
    val hasFoldGuide: Boolean = false,
    val earnedAt: String? = null,
)

/** How to fold a badge in paper. Only its owner may see it. */
@Serializable
data class FoldGuide(val model: String, val paper: String, val traditional: Boolean = false, val steps: List<FoldStep>)

/** [startsAt] is the second of the video at which the step begins. */
@Serializable
data class FoldStep(val text: String, val startsAt: Double)
