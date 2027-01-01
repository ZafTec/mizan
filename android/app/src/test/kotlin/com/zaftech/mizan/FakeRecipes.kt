package com.zaftech.mizan

import android.graphics.Bitmap
import kotlinx.serialization.json.Json
import kotlinx.serialization.json.JsonArray
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.JsonPrimitive
import kotlinx.serialization.json.booleanOrNull
import kotlinx.serialization.json.contentOrNull
import kotlinx.serialization.json.jsonArray
import kotlinx.serialization.json.jsonObject
import kotlinx.serialization.json.jsonPrimitive
import mockwebserver3.MockResponse
import okhttp3.HttpUrl
import okio.Buffer
import java.io.ByteArrayOutputStream

/** Public recipes and the person's own, as Mizan's API answers for them. */
class FakeRecipes(private val origin: () -> String) {
    /** While true, a recipe names a picture that is no longer stored. */
    @Volatile var pictureIsGone = false

    private val recipes = linkedMapOf<String, JsonObject>()

    init {
        put(
            "mujaddara",
            """{"title":"Mujaddara","description":"Lentils and rice under fried onions.","servings":4,"prepTimeMinutes":10,
               "cookTimeMinutes":50,"isPublic":true,"isOwner":false,"isFavorited":false,"nutritionSource":"calculated",
               "nutrition":{"caloriesPerServing":420.4,"proteinGrams":16,"carbsGrams":70,"fatGrams":9,"fiberGrams":12,"proteinCalorieRatio":15.2},
               "ingredients":[{"foodId":"lentils","foodName":"Brown lentils","name":"Brown lentils","amount":200,"unit":"g","ingredientText":"200 g brown lentils"},
                 {"foodId":"rice","foodName":"White rice, cooked","name":"White rice, cooked","amount":300,"unit":"g","ingredientText":"300 g rice"},
                 {"name":"Onions","amount":3,"unit":"","ingredientText":"For the top: 3 onions","section":"For the top"}],
               "steps":[{"text":"Boil the lentils until they are soft.","ingredients":[{"name":"Brown lentils","amount":"200 g"}],
                   "timers":[{"seconds":1200,"label":"20 min"}]},
                 {"text":"Fry the onions until they are dark.","section":"For the top","estimated":true},
                 {"text":"Put the onions on the lentils."}],
               "notes":["It tastes better the next day."],"sources":[{"url":"https://food.example/mujaddara","site":"food.example"}]}""",
        )
        put(
            "stew",
            """{"title":"My stew","description":"Sunday's","servings":2,"imageUrl":null,"isPublic":false,"isOwner":true,"isFavorited":true,
               "nutritionSource":"retained","nutrition":{"caloriesPerServing":500,"proteinGrams":30,"carbsGrams":40,"fatGrams":20},
               "ingredients":[{"foodId":"beef","foodName":"Beef","name":"Beef","amount":300,"unit":"g","ingredientText":"300 g beef, cubed","detail":"cubed"}],
               "steps":[{"text":"Brown the beef."}],"notes":[],"sources":[]}""",
        )
    }

    private fun put(id: String, recipe: String) {
        recipes[id] = JsonObject(Json.parseToJsonElement(recipe).jsonObject + mapOf("id" to JsonPrimitive(id), "slug" to JsonPrimitive(id)))
    }

    /** A status and its body, or null for a call that is not about recipes. */
    fun answer(method: String, url: HttpUrl, body: String): Pair<Int, String>? {
        val path = url.encodedPath.removePrefix("/api/Recipes")
        if (path == url.encodedPath) return null
        val id = path.removePrefix("/").substringBefore('/')
        val recipe = recipes[id]
        return when {
            method == "GET" && id.isEmpty() -> 200 to list(url)
            method == "POST" && id.isEmpty() -> {
                put("new-recipe", saved(body))
                201 to """{"id":"new-recipe","slug":"new-recipe"}"""
            }
            recipe == null -> 404 to """{"errorCode":"not_found","error":"Recipe not found"}"""
            path.endsWith("/favorite") -> {
                val pinned = recipe["isFavorited"]?.jsonPrimitive?.booleanOrNull != true
                recipes[id] = JsonObject(recipe + ("isFavorited" to JsonPrimitive(pinned)))
                200 to """{"isFavorited":$pinned}"""
            }
            path.endsWith("/preparation") -> 200 to """{"foodId":"stew-food"}"""
            method == "PUT" -> {
                put(id, saved(body))
                200 to """{"success":true}"""
            }
            method == "DELETE" -> {
                recipes.remove(id)
                200 to """{"success":true}"""
            }
            else -> 200 to pictured(id, recipe).toString()
        }
    }

    private fun pictured(id: String, recipe: JsonObject) =
        if (id == "mujaddara") JsonObject(recipe + ("imageUrl" to JsonPrimitive("${origin()}/pictures/mujaddara.png"))) else recipe

    fun picture(): MockResponse {
        if (pictureIsGone) return MockResponse.Builder().code(404).build()
        val png = ByteArrayOutputStream()
        Bitmap.createBitmap(40, 30, Bitmap.Config.ARGB_8888).compress(Bitmap.CompressFormat.PNG, 100, png)
        return MockResponse.Builder().body(Buffer().write(png.toByteArray())).build()
    }

    private fun saved(body: String): String {
        val sent = Json.parseToJsonElement(body).jsonObject
        val lines = sent.getValue("ingredients").jsonArray.map {
            JsonObject(it.jsonObject + ("name" to (it.jsonObject["ingredientText"] ?: JsonPrimitive(""))))
        }
        return JsonObject(sent + mapOf("ingredients" to JsonArray(lines), "isOwner" to JsonPrimitive(true))).toString()
    }

    private fun list(url: HttpUrl): String {
        val term = url.queryParameter("SearchTerm").orEmpty()
        val pinnedOnly = url.queryParameter("FavoritesOnly") == "true"
        val page = url.queryParameter("Page")?.toIntOrNull() ?: 1
        val found = recipes.values.filter {
            val names = it.getValue("ingredients").jsonArray.map { line -> line.jsonObject["name"] } + it["title"]
            names.any { name -> term.lowercase() in name?.jsonPrimitive?.contentOrNull.orEmpty().lowercase() } &&
                (!pinnedOnly || it["isFavorited"]?.jsonPrimitive?.booleanOrNull == true)
        }
        return """{"items":${if (page == 1) JsonArray(found) else "[]"},"totalCount":${found.size}}"""
    }
}
