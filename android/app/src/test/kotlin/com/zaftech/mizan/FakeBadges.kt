package com.zaftech.mizan

/**
 * The check-in of a day, the streak, and three badges: one earned, one under way, one not started. Their pictures have
 * addresses that say nothing, so the app can only use the ones that it was given.
 */
class FakeBadges(private val origin: () -> String) {
    fun answer(line: String): String? = when (line) {
        "GET /api/Nutrition/habits" ->
            """{"date":"2026-12-28","done":2,"habits":[
                {"key":"breakfast","done":true,"amount":null,"target":null},
                {"key":"lunch","done":false,"amount":null,"target":null},
                {"key":"dinner","done":false,"amount":null,"target":null},
                {"key":"calories","done":false,"amount":1240,"target":2100},
                {"key":"protein","done":true,"amount":130.4,"target":150}]}"""
        "GET /api/Achievements/streak" ->
            """{"streakType":"nutrition","currentStreak":5,"longestStreak":12,"isActiveToday":false,"freezesAvailable":1,"atRisk":true}"""
        "GET /api/Achievements" ->
            """{"items":[
                ${badge("first-meal", "First Meal", "Log your first meal.", 1, 1, true)},
                ${badge("century-club", "Century Club", "Log 100 meals.", 100, 40, false)},
                ${badge("gold-badge", "Gold Badge", "Reach a 100-day streak.", 100, 0, false)}],
                "totalCount":3,"page":1,"pageSize":100,"totalPages":1,"totalPoints":60,"earnedCount":1,"level":2,"levelName":"Bronze",
                "levelIconUrl":"${origin()}/pictures/level",
                "levelFloor":50,"nextLevelAt":150,"nextLevelName":"Silver","pointsToNextLevel":90}"""
        "GET /api/Achievements/first-meal/fold-guide" ->
            """{"achievement":"First Meal","slug":"first-meal","model":"Bowl","paper":"one square sheet","traditional":true,"seconds":40,
                "steps":[{"text":"Fold it in half.","startsAt":2.5},{"text":"Open it again.","startsAt":9}]}"""
        "GET /api/Achievements/first-meal/fold-guide/video" -> "a video"
        else -> null
    }

    private fun badge(slug: String, name: String, description: String, threshold: Int, progress: Int, earned: Boolean) =
        """{"id":"$slug","slug":"$slug","name":"$name","description":"$description","points":10,"threshold":$threshold,
            "iconUrl":"${origin()}/pictures/$slug/small","largeIconUrl":"${origin()}/pictures/$slug/large",
            "foldingIconUrl":"${origin()}/pictures/$slug/folding",
            "progress":$progress,"isEarned":$earned,"hasFoldGuide":true,"earnedAt":${if (earned) "\"2026-12-01T10:00:00Z\"" else "null"}}"""
}
