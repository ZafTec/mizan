package com.zaftech.mizan

import kotlinx.serialization.json.Json
import kotlinx.serialization.json.JsonArray
import kotlinx.serialization.json.JsonElement
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.JsonPrimitive
import kotlinx.serialization.json.jsonArray
import kotlinx.serialization.json.jsonObject
import kotlinx.serialization.json.jsonPrimitive
import okhttp3.HttpUrl
import java.time.Instant
import java.time.LocalDate

/** The part of [FakeMizan] that holds training. It keeps what it is sent, and adds what the server adds. */
class FakeGym {
    private val exercises = linkedMapOf(
        "bench" to exercise("bench", "Bench press", "Strength", "Chest", "WeightReps"),
        "run" to exercise("run", "Running", "Cardio", "Cardio", "Distance"),
    )
    val workouts = linkedMapOf<String, JsonObject>()
    val templates = linkedMapOf<String, JsonObject>()
    @Volatile var draft: String? = null
    @Volatile var draftSavedAt = "2026-12-28T10:05:00Z"
    private val answered = mutableMapOf<String, String>()

    /** While true, a workout is stored but its answer is an error, as when the server is restarted. */
    @Volatile var losesAnswers = false

    /** Logs [reps] sets of the bench press at [kg] on [day]. */
    fun benched(day: LocalDate, name: String, kg: Double, vararg reps: Int) {
        val sets = reps.joinToString(",") { """{"reps":$it,"weightKg":$kg,"completed":true}""" }
        val body = """{"name":"$name","workoutDate":"$day","exercises":[{"exerciseId":"bench","supersetWithNext":false,"sets":[$sets]}]}"""
        store("w${workouts.size + 1}", parse(body))
    }

    /** A template of [name] with three sets of ten bench presses, next in line. */
    fun planned(name: String, builtIn: Boolean = false) {
        val body = """{"name":"$name","isBuiltIn":$builtIn,"isNext":true,"exercises":[{"exerciseId":"bench","sets":3,"repsPerSet":10,
            "targetWeightKg":60,"restSecondsMin":60,"restSecondsMax":90,"targetType":"Reps","supersetWithNext":false,"progressionType":"None"}]}"""
        plan("t${templates.size + 1}", parse(body))
    }

    /** Null for a request that is not about training. */
    fun answer(method: String, url: HttpUrl, body: String, key: String?): Pair<Int, String>? {
        val path = url.pathSegments.drop(1)
        val id = path.getOrNull(1)
        return when (path.first()) {
            "Workouts" -> when {
                id == "draft" -> draft(method, body)
                id == "stats" -> 200 to STATS
                method == "GET" && id == null -> 200 to page(url)
                method == "GET" -> workouts[id]?.let { 200 to it.toString() } ?: missing
                method == "POST" -> log(checkNotNull(key), body)
                method == "PUT" -> 200 to """{"id":"$id"}""".also { store(checkNotNull(id), parse(body)) }
                else -> 200 to "{}".also { workouts.remove(id) }
            }
            "WorkoutTemplates" -> when {
                method == "GET" && id == null -> 200 to JsonArray(templates.values.toList()).toString()
                method == "GET" -> 200 to next(templates.getValue(checkNotNull(id)))
                method == "PUT" -> 200 to "{}".also { plan(checkNotNull(id), parse(body)) }
                method == "DELETE" -> 200 to "{}".also { templates.remove(id) }
                else -> {
                    val new = "t${templates.size + 1}"
                    plan(new, if (id == null) parse(body) else JsonObject(templates.getValue(id) + ("isBuiltIn" to JsonPrimitive(false))))
                    200 to """{"id":"$new"}"""
                }
            }
            "Exercises" -> if (id == "performance") {
                200 to url.queryParameterValues("ids").filterNotNull().filter { sessions(it).isNotEmpty() }.map(::performance).toString()
            } else if (path.getOrNull(2) == "history") {
                200 to history(checkNotNull(id), url.queryParameter("page")?.toInt() ?: 1)
            } else if (method == "GET") 200 to find(url) else {
                val new = parse(body)
                exercises["new"] = exercise("new", new.text("name"), new.text("category"), "Back", "Reps")
                200 to """{"id":"new","name":"${new.text("name")}","success":true}"""
            }
            "Social" -> 200 to """{"id":"post"}"""
            else -> null
        }
    }

    private fun draft(method: String, body: String): Pair<Int, String> = when (method) {
        "GET" -> draft?.let { 200 to JsonObject(mapOf("payload" to JsonPrimitive(it), "updatedAt" to JsonPrimitive(draftSavedAt))).toString() } ?: missing
        "PUT" -> {
            // As the API does, it refuses what neither the phone nor the website could go on with.
            val payload = parse(body).text("payload")
            if (parse(payload)["exercises"] is JsonArray) {
                draft = payload
                draftSavedAt = Instant.now().toString()
                200 to "{}"
            } else {
                400 to """{"error":"Payload.exercises must be a list."}"""
            }
        }
        else -> 200 to "{}".also { draft = null }
    }

    private fun log(key: String, body: String): Pair<Int, String> {
        val answer = answered.getOrPut(key) {
            val id = "w${workouts.size + 1}"
            store(id, parse(body))
            val logged = workouts.getValue(id).getValue("exercises").jsonArray
            """{"id":"$id","totalExercises":${logged.size},"totalSets":${logged.sumOf { it.jsonObject.getValue("sets").jsonArray.size }},
                "personalRecords":[{"exerciseName":"Bench press","measure":"Weight","value":62.5,"previousBest":60}]}"""
        }
        return if (losesAnswers) 503 to """{"error":"Try again."}""" else 200 to answer
    }

    private fun store(id: String, body: JsonObject) {
        workouts[id] = JsonObject(body + mapOf("id" to JsonPrimitive(id), "exercises" to named(body)))
    }

    private fun plan(id: String, body: JsonObject) {
        templates[id] = JsonObject(body + mapOf("id" to JsonPrimitive(id), "exercises" to named(body)))
    }

    /** The exercises of [body] with what the catalogue says about each. */
    private fun named(body: JsonObject): JsonElement = JsonArray(
        body.getValue("exercises").jsonArray.map { it.jsonObject }.map { row ->
            val known = exercises.getValue(row.text("exerciseId"))
            JsonObject(row + (known - "id" - "name") + ("exerciseName" to known.getValue("name")))
        },
    )

    private fun next(template: JsonObject): String {
        val rows = template.getValue("exercises").jsonArray.map { it.jsonObject }.map { row ->
            val set = JsonObject(mapOf("targetReps" to row.getValue("repsPerSet"), "weightKg" to row.getValue("targetWeightKg")))
            val sets = JsonArray(List(row.text("sets").toInt()) { set })
            JsonObject(row + ("name" to row.getValue("exerciseName")) + ("sets" to sets))
        }
        return JsonObject(mapOf("templateId" to template.getValue("id"), "name" to template.getValue("name"), "exercises" to JsonArray(rows))).toString()
    }

    /** Every time [id] was done, the newest first. */
    private fun sessions(id: String): List<JsonObject> = workouts.values.sortedByDescending { it.text("workoutDate") }.flatMap { workout ->
        workout.getValue("exercises").jsonArray.map { it.jsonObject }.filter { it.text("exerciseId") == id }.map { row ->
            JsonObject(
                mapOf(
                    "workoutId" to workout.getValue("id"),
                    "workoutName" to workout.getValue("name"),
                    "date" to workout.getValue("workoutDate"),
                    "sets" to row.getValue("sets"),
                ),
            )
        }
    }

    private fun heaviest(session: JsonObject) = session.getValue("sets").jsonArray.maxOf { it.jsonObject.text("weightKg").toDouble() }

    private fun records(id: String): String {
        val best = sessions(id).maxByOrNull(::heaviest) ?: return "[]"
        return """[{"measure":"Weight","value":${heaviest(best)},"date":${best["date"]}}]"""
    }

    private fun performance(id: String) = """{"exerciseId":"$id","last":[${sessions(id).first()}],"records":${records(id)}}"""

    private fun history(id: String, page: Int): String {
        val all = sessions(id)
        val points = all.reversed().map { """{"date":${it["date"]},"measure":"Weight","best":${heaviest(it)}}""" }
        val about = """"description":"Lower the bar to your chest.","videoUrl":"https://video.example/bench""""
        val exercise = exercises.getValue(id).toString().dropLast(1) + ",$about}"
        return """{"exercise":$exercise,"records":${records(id)},"estimatedOneRepMax":{"measure":"Weight","value":76,"date":"2026-12-20"},"points":$points,
            "sessions":{"items":${JsonArray(all.drop((page - 1) * PAGE).take(PAGE))},"totalCount":${all.size}}}"""
    }

    private fun page(url: HttpUrl): String {
        val from = url.queryParameter("from").orEmpty()
        val to = url.queryParameter("to") ?: "9999"
        val rows = workouts.values.filter { it.text("workoutDate").take(10) in from..to }.sortedByDescending { it.text("workoutDate") }
        val size = url.queryParameter("pageSize")?.toInt() ?: 20
        val page = url.queryParameter("page")?.toInt() ?: 1
        return """{"items":${JsonArray(rows.drop((page - 1) * size).take(size))},"totalCount":${rows.size}}"""
    }

    private fun find(url: HttpUrl): String {
        val term = url.queryParameter("searchTerm").orEmpty()
        val muscle = url.queryParameter("muscleGroup")
        val found = exercises.values.filter {
            it.text("name").contains(term, ignoreCase = true) && (muscle == null || it.text("muscleGroup") == muscle)
        }
        return """{"items":${JsonArray(found)},"totalCount":${found.size}}"""
    }

    private fun exercise(id: String, name: String, category: String, muscle: String, tracking: String) =
        parse("""{"id":"$id","name":"$name","category":"$category","muscleGroup":"$muscle","tracking":"$tracking"}""")

    private fun parse(body: String) = Json.parseToJsonElement(body).jsonObject

    private fun JsonObject.text(name: String) = getValue(name).jsonPrimitive.content

    private companion object {
        const val PAGE = 2
        val missing = 404 to """{"errorCode":"not_found","error":"Not found."}"""
        const val STATS = """{"workoutsPerWeek":2.5,"setsPerWeek":31,"averageSessionMinutes":48.4,"totalVolumeKg":12450,"personalRecordCount":3,
            "heaviestLift":{"name":"Bench press","weightKg":62.5,"date":"2026-12-20"},
            "perExercise":[{"exerciseId":"bench","name":"Bench press","points":[
              {"date":"2026-12-01","measure":"Weight","best":65,"isPersonalRecord":true},{"date":"2026-12-20","measure":"Weight","best":62.5}]}],
            "perMuscleGroup":[{"muscleGroup":"Chest","sets":40,"setsPerWeek":12.5}]}"""
    }
}
