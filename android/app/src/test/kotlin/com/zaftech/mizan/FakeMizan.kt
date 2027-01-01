package com.zaftech.mizan

import com.zaftech.mizan.auth.AuthRecord
import com.zaftech.mizan.auth.AuthStore
import kotlinx.coroutines.CoroutineDispatcher
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.runBlocking
import kotlinx.serialization.json.Json
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.JsonPrimitive
import kotlinx.serialization.json.jsonObject
import kotlinx.serialization.json.jsonPrimitive
import mockwebserver3.Dispatcher
import mockwebserver3.MockResponse
import mockwebserver3.MockWebServer
import mockwebserver3.RecordedRequest
import mockwebserver3.SocketEffect
import java.io.File
import java.nio.file.Files
import java.time.LocalDate
import java.util.concurrent.CopyOnWriteArrayList
import java.util.concurrent.CountDownLatch
import java.util.concurrent.atomic.AtomicReference

class MemoryAuthStore(@Volatile var record: AuthRecord = AuthRecord()) : AuthStore {
    override fun read() = record
    override fun write(record: AuthRecord) {
        this.record = record
    }
}

/** Where the workout in progress is kept: a new place for every test. */
fun workoutFile(): File = Files.createTempDirectory("mizan").resolve("workout").toFile()

/** One task at a time. Windows refuses to replace a file that is being read, so a story reads where the app writes. */
fun oneAtATime(): CoroutineDispatcher = Dispatchers.IO.limitedParallelism(1)

/** The file's text, read on the [io] that the app writes it on, or nothing while there is no file. */
fun File.textOn(io: CoroutineDispatcher): String = runBlocking(io) { if (exists()) readText() else "" }

/** What the app sent, read once: a recorded body can only be consumed one time. */
data class Sent(val line: String, val body: String, val bearer: String?, val idempotencyKey: String?)

/**
 * Mizan's API over real HTTP, holding one diary. Refresh tokens work once, and using one again ends
 * the connection, as on the server.
 */
class FakeMizan : AutoCloseable {
    private val server = MockWebServer()
    val origin: String
    val sent = CopyOnWriteArrayList<Sent>()

    @Volatile var access = "access-0"
    @Volatile private var refresh = "refresh-0"
    @Volatile private var ended = false
    private var issued = 0

    @Volatile var recipesFail = false
    val badges = FakeBadges { origin }

    /** What the person set, or null for someone who has no goal yet. */
    @Volatile var goal: JsonObject? = Json.parseToJsonElement(
        """{"id":"goal-1","goalType":"weight_loss","targetCalories":2100,"targetProteinGrams":150,"targetCarbsGrams":210,
           "targetFatGrams":70.5,"targetWeight":72.00,"weightUnit":"kg"}""",
    ).jsonObject
    @Volatile var goalWarnings = "[]"

    /** Null is Google sign-in switched off in the admin area. */
    @Volatile var googleClientId: String? = "web-client"

    /** While true, a food log is stored but its answer is lost, as when a phone leaves coverage. */
    @Volatile var losesLogAnswers = false
    private val loggedByKey = mutableMapOf<String, String>()
    private var waterMl = 0

    /** One a day, as on the server: a later write that day changes what it carries. */
    private val measurements = sortedMapOf<String, JsonObject>()

    fun measured(date: String, weightKg: Double) = synchronized(this) {
        measurements[date] = JsonObject(mapOf("weightKg" to JsonPrimitive(weightKg)))
    }

    private val loggedDays = sortedMapOf<String, String>()

    fun ate(date: LocalDate, calories: Int, protein: Int, standing: String) = synchronized(this) {
        loggedDays["$date"] = """{"date":"$date","calories":$calories,"protein":$protein,"carbs":0,"fat":0,"fiber":0,"standing":"$standing"}"""
    }

    /** Workouts, templates and the session in progress. */
    val gym = FakeGym()

    val notices = FakeNotices()
    val households = FakeHouseholds()
    val coaching = FakeCoaching()
    val social = FakeSocial()
    val connections = FakeConnections()
    val foods = FakeFoods()
    val recipes = FakeRecipes { origin }
    val shopping = FakeShopping()
    val plans = FakePlans()
    val clients = FakeClients(plans)

    val assistant = FakeAssistant()

    val chat = FakeChat()

    /** The zone the server counts the account's days in, or null when it knows none. */
    @Volatile var roles = """["user"]"""
    val account = FakeAccount { origin }
    val billing = FakeBilling()
    var timeZone by account::timeZone

    /** While true, nothing gets through, as in a gym without signal. */
    @Volatile var unreachable = false

    private val slow = AtomicReference<Pair<String, CountDownLatch>?>()
    private val slowed = mutableListOf<CountDownLatch>()

    /** Passwords by address. An address in [unconfirmed] cannot sign in yet. */
    val accounts = mutableMapOf<String, String>()
    val unconfirmed = mutableSetOf<String>()

    val logged: Collection<String> get() = synchronized(this) { loggedByKey.values.toList() }

    init {
        server.dispatcher = object : Dispatcher() {
            override fun dispatch(request: RecordedRequest): MockResponse {
                if ("${request.method} ${request.url.encodedPath}" == slow.get()?.first) slow.getAndSet(null)?.second?.await()
                return answer(request)
            }
        }
        server.start()
        origin = "http://${server.hostName}:${server.port}"
    }

    override fun close() {
        letGo()
        server.close()
    }

    /** The next answer to [line] does not come while the story runs, as over a bad connection. */
    fun neverAnswers(line: String) {
        val wait = CountDownLatch(1)
        slowed += wait
        slow.set(line to wait)
    }

    /** Lets the answers that [neverAnswers] holds come after all. */
    fun letGo() = slowed.forEach(CountDownLatch::countDown)

    /** Whether the request of [neverAnswers] is here. One that the app cancels sooner never arrives, and the next is held instead. */
    val holds: Boolean get() = slow.get() == null

    fun requests(start: String) = sent.filter { it.line.startsWith(start) }

    @Synchronized
    private fun answer(request: RecordedRequest): MockResponse {
        val body = request.body?.utf8().orEmpty()
        val key = request.headers["Idempotency-Key"]
        val line = "${request.method} ${request.url.encodedPath}"
        if (unreachable) return MockResponse.Builder().onRequestStart(SocketEffect.ShutdownConnection).build()
        sent += Sent(line, body, request.headers["Authorization"], key)

        if (line == "GET /pictures/mujaddara.png") return recipes.picture()
        if (line == "POST /api/oauth/token") return token(body)
        if (line == "POST /api/oauth/revoke") return json("{}")
        account(line, body)?.let { return it }
        if (line == "GET /api/Auth/sign-in-options") return json(googleClientId?.let { """{"googleClientId":"$it"}""" } ?: """{"googleClientId":null}""")
        if (request.headers["Authorization"] != "Bearer $access") return json("""{"errorCode":"unauthorized","error":"Sign in."}""", 401)

        if (line == "POST /api/Devices") return json("""{"id":"phone-1","platform":"android"}""")
        if (line == "DELETE /api/Devices/phone-1") return MockResponse.Builder().code(204).build()

        if (request.method == "DELETE" && request.url.encodedPath.startsWith("/api/BodyMeasurements/")) {
            measurements.remove(request.url.pathSegments.last())
            return json("""{"success":true}""")
        }

        gym.answer(request.method, request.url, body, key)?.let { (status, answer) -> return json(answer, status) }

        foods.answer(request.method, request.url, body)?.let { (status, answer) -> return json(answer, status) }

        if (recipesFail && line == "GET /api/Recipes") return json("{}", 503)
        recipes.answer(request.method, request.url, body)?.let { (status, answer) -> return json(answer, status) }

        shopping.answer(request.method, request.url, body)?.let { (status, answer) -> return json(answer, status) }

        plans.answer(request.method, request.url, body, key)?.let { (status, answer) -> return json(answer, status) }

        clients.answer(request.method, request.url, body)?.let { (status, answer) -> return json(answer, status) }

        chat.answer(request.method, request.url, body, key)?.let { (status, answer) ->
            val lost = chat.losesAnswers && line.startsWith("POST /api/Ai/chat")
            return if (lost) MockResponse.Builder().onResponseStart(SocketEffect.ShutdownConnection).build() else json(answer, status)
        }

        badges.answer(line)?.let { return json(it) }

        social.answer(request.method, request.url, body, key)?.let { (status, answer) ->
            val lost = social.losesAnswers && line.endsWith("/comments")
            return if (lost) MockResponse.Builder().onResponseStart(SocketEffect.ShutdownConnection).build() else json(answer, status)
        }
        coaching.answer(request.method, request.url, body, key)?.let { (status, answer) ->
            val lost = coaching.losesAnswers && line == "POST /api/Chat/send"
            return if (lost) MockResponse.Builder().onResponseStart(SocketEffect.ShutdownConnection).build() else json(answer, status)
        }

        households.answer(line, body)?.let { (status, answer) -> return json(answer, status) }
        connections.answer(line, body)?.let { (status, answer) -> return json(answer, status) }
        account.answer(line, body)?.let { (status, answer) -> return json(answer, status) }
        billing.answer(line)?.let { (status, answer) -> return json(answer, status) }

        notices.answer(request.method, request.url, body)?.let { (status, answer) -> return json(answer, status) }

        assistant.answer(request.method, request.url)?.let { (status, answer) -> return json(answer, status) }

        return when (line) {
            "GET /api/Auth/me" -> json("""{"id":"user-1","roles":$roles}""")
            "GET /api/Goals" -> goal?.let { json(it.toString()) } ?: MockResponse.Builder().code(204).build()
            "POST /api/Goals" -> {
                goal = JsonObject(Json.parseToJsonElement(body).jsonObject + ("id" to JsonPrimitive("goal-2")))
                json("""{"id":"goal-2","success":true,"warnings":$goalWarnings}""", 201)
            }
            "DELETE /api/Goals/goal-1" -> {
                goal = null
                MockResponse.Builder().code(204).build()
            }
            "GET /api/Goals/split" -> json("""{"proteinPercent":28.57,"carbsPercent":40,"fatPercent":30.21,"over":false}""")
            "POST /api/Goals/estimate" -> json("""{"caloriesPerDay":2556}""")
            "GET /api/Goals/progress" -> json(
                """{"progressEntries":[{"id":"check-1","date":"2026-01-15","actualCalories":2040,"actualWeight":78.5,"notes":null}]}""",
            )
            "DELETE /api/Goals/progress/check-1" -> MockResponse.Builder().code(204).build()
            "GET /api/BodyMeasurements" -> json(measurements(request.url.queryParameter("from").orEmpty()..(request.url.queryParameter("to") ?: "9999"), request.url.queryParameter("page")?.toInt() ?: 1))
            "POST /api/BodyMeasurements" -> {
                val values = Json.parseToJsonElement(body).jsonObject
                val date = values.getValue("date").jsonPrimitive.content
                measurements[date] = JsonObject(measurements[date].orEmpty() + (values - "date"))
                json("""{"id":"$date","unlockedAchievements":[]}""")
            }
            "GET /api/Meals" -> json(diary())
            "GET /api/Nutrition/daily" -> json(
                """{"totalCalories":${1240 + 130 * loggedByKey.size},"totalProtein":80.4,"totalCarbs":120,"totalFat":40,
                   ${goal?.let { """"targetCalories":${it["targetCalories"]},"targetProtein":${it["targetProteinGrams"]},""" }.orEmpty()}"date":"2026-12-28","mealBreakdown":[]}""",
            )
            "GET /api/Meals/range" -> json(range(request.url.queryParameter("days")!!.toLong(), LocalDate.parse(request.url.queryParameter("endDate"))))
            "GET /api/Hydration" -> json(hydration())
            "POST /api/Hydration/drinks" -> {
                waterMl += Regex(""""volumeMl":(\d+)""").find(body)!!.groupValues[1].toInt()
                json("""{"drink":{},"day":${hydration()}}""")
            }
            "GET /api/Meals/suggestions" -> json("""{"mealType":"LUNCH","quick":[],"paired":[]}""")
            "POST /api/Meals/preview" -> json("""{"lines":[],"calories":195,"proteinGrams":4,"carbsGrams":42,"fatGrams":0,"complete":true}""")
            "POST /api/Nutrition/log", "POST /api/Meals" -> {
                loggedByKey.putIfAbsent(checkNotNull(key), body)
                if (losesLogAnswers) {
                    MockResponse.Builder().onResponseStart(SocketEffect.ShutdownConnection).build()
                } else {
                    json("""{"id":"new"}""")
                }
            }
            else -> json("""{"errorCode":"not_found","error":"Unexpected $line"}""", 404)
        }
    }

    /** What the API does for a person who is not signed in. */
    private fun account(line: String, body: String): MockResponse? {
        fun field(name: String) = Json.parseToJsonElement(body).jsonObject.getValue(name).jsonPrimitive.content
        return when (line) {
            "POST /api/oauth/password" -> when {
                accounts[field("email")] != field("password") ->
                    json("""{"error":"invalid_grant","error_description":"Email or password is incorrect."}""", 400)
                field("email") in unconfirmed ->
                    json("""{"error":"email_not_verified","error_description":"Confirm your email address before signing in."}""", 403)
                else -> token("")
            }
            "POST /api/Auth/register" -> if (field("email") in accounts) {
                json("""{"errorCode":"domain_validation_failed","error":"An account with that email already exists."}""", 400)
            } else {
                accounts[field("email")] = field("password")
                unconfirmed += field("email")
                json("""{"message":"Check your inbox."}""", 202)
            }
            "POST /api/Auth/resend-verification", "POST /api/Auth/forgot-password" -> json("""{"message":"On its way."}""", 202)
            else -> null
        }
    }

    private fun token(body: String): MockResponse {
        if (ended) return json("""{"error":"invalid_grant"}""", 400)
        if ("grant_type=refresh_token" in body && "refresh_token=$refresh" !in body) {
            ended = true
            return json("""{"error":"invalid_grant","error_description":"The refresh token was already used."}""", 400)
        }
        issued++
        access = "access-$issued"
        refresh = "refresh-$issued"
        return json("""{"access_token":"$access","token_type":"Bearer","expires_in":3600,"refresh_token":"$refresh","scope":"full"}""")
    }

    private fun diary(): String {
        val rice = loggedByKey.keys.joinToString("") {
            """,{"id":"entry-$it","mealType":"LUNCH","name":"White rice, cooked","servings":1,"amountGrams":150,"calories":195,"loggedAt":"2026-12-28T12:00:00Z"}"""
        }
        return """{"date":"2026-12-28","totals":{},
            "entries":[
              {"id":"a","groupId":"g","groupName":"Shiro","mealType":"BREAKFAST","name":"Chickpea flour","servings":1,"calories":200,"loggedAt":"2026-12-28T07:00:00Z"},
              {"id":"b","groupId":"g","groupName":"Shiro","mealType":"BREAKFAST","name":"Oil","servings":1,"calories":90,"loggedAt":"2026-12-28T07:00:00Z"}$rice],
            "meals":[{"mealType":"BREAKFAST","totals":{"calories":290,"protein":12,"carbs":30,"fat":11}}],
            "groups":[{"groupId":"g","totals":{"calories":290,"protein":12,"carbs":30,"fat":11}}]}"""
    }

    /** The averages are given, not worked out: the app shows what the API says. */
    private fun range(days: Long, end: LocalDate): String {
        val found = loggedDays.filterKeys { it in "${end.minusDays(days - 1)}".."$end" }.values
        val figures = if (found.isEmpty()) "" else """"averageCalories":1987,"averageProteinGrams":123,"proteinTargetDays":1,"""
        return """{"days":[${found.joinToString(",")}],$figures"targetCalories":2100,"targetProteinGrams":150,"averageLeavesOutToday":${found.size > 1}}"""
    }

    private fun measurements(days: ClosedRange<String>, page: Int): String {
        val rows = measurements.filterKeys { it in days }.entries.reversed()
        val items = rows.drop((page - 1) * MAX_PAGE_SIZE).take(MAX_PAGE_SIZE).joinToString(",") { (date, values) ->
            JsonObject(values + mapOf("id" to JsonPrimitive(date), "date" to JsonPrimitive("${date}T00:00:00"))).toString()
        }
        return """{"items":[$items],"totalCount":${rows.size}}"""
    }

    private fun hydration() = """{"date":"2026-12-28","totalMl":$waterMl,"targetMl":2000,"remainingMl":0,"percent":${waterMl / 20},"drinks":[]}"""

    private fun json(body: String, status: Int = 200) =
        MockResponse.Builder().code(status).setHeader("Content-Type", "application/json").body(body).build()

    private companion object {
        /** The API gives no more than this at once, whatever is asked. */
        const val MAX_PAGE_SIZE = 100
    }
}
