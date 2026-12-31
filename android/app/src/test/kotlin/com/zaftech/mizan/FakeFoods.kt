package com.zaftech.mizan

import kotlinx.serialization.json.Json
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.JsonPrimitive
import kotlinx.serialization.json.jsonObject
import kotlinx.serialization.json.jsonPrimitive
import okhttp3.HttpUrl

/** The catalogue and the person's own foods, as Mizan's API answers for them. */
class FakeFoods {
    private val foods = linkedMapOf<String, JsonObject>()

    /** Why a delete is refused, or null. */
    @Volatile var inPlan: String? = null

    init {
        put(
            "rice",
            """{"name":"White rice, cooked","servingSize":100,"servingUnit":"g","caloriesPer100g":130,"proteinPer100g":2.7,
               "carbsPer100g":28.2,"fatPer100g":0.3,"proteinCalorieRatio":8.31,"isMine":false}""",
        )
        put(
            "granola",
            """{"name":"House granola","servingSize":40,"servingUnit":"g","caloriesPer100g":450,"proteinPer100g":10,
               "carbsPer100g":60,"fatPer100g":18,"sugarPer100g":21.5,"sodiumPer100g":120,"proteinCalorieRatio":8.89,"isMine":true}""",
        )
    }

    private fun put(id: String, food: String) {
        foods[id] = JsonObject(Json.parseToJsonElement(food).jsonObject + mapOf("id" to JsonPrimitive(id), "slug" to JsonPrimitive(id)))
    }

    /** A status and its body, or null for a call that is not about foods. */
    fun answer(method: String, url: HttpUrl, body: String): Pair<Int, String>? {
        val path = url.encodedPath.removePrefix("/api/Foods")
        if (path == url.encodedPath) return null
        val id = path.removePrefix("/").substringBefore('/')
        return when {
            method == "GET" && path == "/search" -> 200 to search(url)
            method == "POST" && path.isEmpty() -> {
                put("new-food", """${body.dropLast(1)},"proteinCalorieRatio":40,"isMine":true}""")
                201 to """{"id":"new-food","success":true}"""
            }
            id !in foods -> 404 to """{"errorCode":"not_found","error":"Food not found"}"""
            path.endsWith("/price") -> 200 to if (id == "rice") PRICED else UNPRICED
            path.endsWith("/price-reports") -> 201 to """{"id":"report-1"}"""
            method == "PUT" -> {
                put(id, """${body.dropLast(1)},"proteinCalorieRatio":40,"isMine":true}""")
                200 to """{"success":true}"""
            }
            method == "DELETE" -> inPlan?.let { 409 to """{"errorCode":"conflict","error":"$it"}""" } ?: run {
                foods.remove(id)
                200 to """{"success":true}"""
            }
            else -> 200 to foods.getValue(id).toString()
        }
    }

    private fun search(url: HttpUrl): String {
        val term = url.queryParameter("SearchTerm").orEmpty()
        val found = foods.values.filter { it.getValue("name").jsonPrimitive.content.contains(term, ignoreCase = true) }
        return """{"items":$found,"totalCount":${found.size}}"""
    }

    private companion object {
        const val PRICED = """{"currency":"ETB","priced":true,"pricePerKg":120,"price":600,"quantity":5,"unit":"kg",
            "confidence":"Reported","observedAt":"2026-10-24T09:00:00Z","outOfDate":false,"sourceName":"Shola market"}"""
        const val UNPRICED = """{"currency":"ETB","priced":false,"unpricedReason":"No price for your region yet."}"""
    }
}
