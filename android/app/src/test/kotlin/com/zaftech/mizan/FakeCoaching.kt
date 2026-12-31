package com.zaftech.mizan

import com.zaftech.mizan.api.AskCoach
import com.zaftech.mizan.api.ChangeSharing
import com.zaftech.mizan.api.Coach
import com.zaftech.mizan.api.CoachOnMizan
import com.zaftech.mizan.api.CoachRequest
import com.zaftech.mizan.api.CoachRequests
import com.zaftech.mizan.api.CoachesOnMizan
import com.zaftech.mizan.api.Conversation
import com.zaftech.mizan.api.Message
import com.zaftech.mizan.api.MizanJson
import com.zaftech.mizan.api.SendMessage
import okhttp3.HttpUrl

/** Coaching in the API. The person has no coach until a story gives them one. */
class FakeCoaching {
    private var coach: Coach? = null
    private var requests = emptyList<CoachRequest>()
    private var messages = emptyList<Message>()
    private val sent = mutableSetOf<String>()

    /** While true, a message arrives but its answer does not. */
    @Volatile var losesAnswers = false

    /** Hana coaches the person, and wrote [count] messages. */
    @Synchronized
    fun hana(count: Int) {
        coach = Coach("with-hana", HANA.id, "hana-of-addis", HANA.name, "hana@example.test", canMessage = true, startedAt = "2026-01-05T09:00:00Z")
        messages = (1..count).map { Message("m$it", HANA.id, "Note $it", "2026-01-05T09:%02d:00Z".format(it)) }
    }

    @Synchronized
    fun writes(text: String) {
        messages = messages + Message("m${messages.size + 1}", HANA.id, text, "2026-01-06T09:00:00Z")
    }

    @Synchronized
    fun answer(method: String, url: HttpUrl, body: String, key: String?): Pair<Int, String>? =
        when ("$method ${url.encodedPath.removePrefix("/api/")}") {
            "GET Trainers/my-trainer" -> coach?.let { 200 to MizanJson.encodeToString(it) } ?: (404 to "{}")
            "GET Trainers/my-requests" -> 200 to MizanJson.encodeToString(CoachRequests(requests))
            "GET Trainers/available" -> 200 to MizanJson.encodeToString(CoachesOnMizan(listOf(HANA, CoachOnMizan("abel", "Abel", 1))))
            "POST Trainers/request" -> {
                val id = MizanJson.decodeFromString<AskCoach>(body).trainerId
                requests = listOf(CoachRequest("asked-$id", id, "Abel", requestedAt = "2026-01-07T09:00:00Z"))
                200 to "{\"relationshipId\":\"asked-$id\"}"
            }
            "PATCH Trainers/relationships/with-hana/grants" -> {
                val change = MizanJson.decodeFromString<ChangeSharing>(body)
                coach = coach?.takeUnless { change.end }?.with(change)
                204 to ""
            }
            "GET Chat/with-hana" -> 200 to MizanJson.encodeToString(page(url.queryParameter("before")))
            "POST Chat/with-hana/look" -> 204 to ""
            "POST Chat/send" -> {
                if (sent.add(key.orEmpty())) {
                    val text = MizanJson.decodeFromString<SendMessage>(body).content
                    messages = messages + Message("m${messages.size + 1}", "user-1", text, "2026-01-06T10:00:00Z")
                }
                200 to "{\"messageId\":\"sent\"}"
            }
            else -> null
        }

    private fun page(before: String?): Conversation {
        val until = if (before == null) messages.size else messages.indexOfFirst { it.id == before }
        val from = maxOf(0, until - PAGE)
        return Conversation("talk", messages.subList(from, until), hasOlder = from > 0)
    }

    private fun Coach.with(change: ChangeSharing) = copy(
        canViewNutrition = change.canViewNutrition ?: canViewNutrition,
        canViewWorkouts = change.canViewWorkouts ?: canViewWorkouts,
        canViewMeasurements = change.canViewMeasurements ?: canViewMeasurements,
        canMessage = change.canMessage ?: canMessage,
        canPlanMeals = change.canPlanMeals ?: canPlanMeals,
    )

    private companion object {
        val HANA = CoachOnMizan("hana", "Hana", 4)
        const val PAGE = 3
    }
}
