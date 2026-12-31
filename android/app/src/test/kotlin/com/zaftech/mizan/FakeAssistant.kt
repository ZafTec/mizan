package com.zaftech.mizan

import okhttp3.HttpUrl

/** Mizan's assistant, which makes the same of every meal. */
class FakeAssistant {
    /** Why it will not answer, as a status and a body, or null. */
    @Volatile var refusal: Pair<Int, String>? = null

    /** A status and its body, or null for a call that is not for the assistant. */
    fun answer(method: String, url: HttpUrl): Pair<Int, String>? = when ("$method ${url.encodedPath}") {
        "POST /api/Nutrition/ai/analyze-text" -> refusal ?: (200 to estimate(null))
        "POST /api/Nutrition/ai/analyze-image" -> refusal ?: (200 to estimate("/photos/1.jpg"))
        "DELETE /api/Nutrition/ai/photo" -> 200 to "{}"
        else -> null
    }

    private fun estimate(photo: String?) = """{"foods":[
        {"name":"Boiled egg","source":"estimate","portionGrams":100.4,"calories":155,"protein":13,"carbs":1,"fat":11,
         "isDrink":false,"hydrationOnly":false,"per100g":{"calories":155,"proteinGrams":13,"carbsGrams":1.1,"fatGrams":11}},
        {"name":"Shiro","source":"recipe","recipeId":"shiro","servings":1,"portionGrams":300,"calories":290,"protein":12,
         "carbs":30,"fat":11,"isDrink":false,"hydrationOnly":false,"per100g":null},
        {"name":"Water","source":"estimate","portionGrams":0,"calories":0,"protein":0,"carbs":0,"fat":0,
         "isDrink":true,"volumeMl":null,"hydrationOnly":true,"per100g":null}],
        "totalCalories":445,"confidence":0.72,"note":"Took each egg as 50 g.","imageUrl":${photo?.let { "\"$it\"" }}}"""
}
