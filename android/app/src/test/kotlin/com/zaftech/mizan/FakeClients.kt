package com.zaftech.mizan

import com.zaftech.mizan.api.AnswerClient
import com.zaftech.mizan.api.ApplyTemplateForClient
import com.zaftech.mizan.api.AskChat
import com.zaftech.mizan.api.ChatMessage
import com.zaftech.mizan.api.Client
import com.zaftech.mizan.api.ClientAnswer
import com.zaftech.mizan.api.ClientFood
import com.zaftech.mizan.api.ClientFoodLog
import com.zaftech.mizan.api.ClientFoodTotals
import com.zaftech.mizan.api.ClientRequest
import com.zaftech.mizan.api.ClientRequests
import com.zaftech.mizan.api.Clients
import com.zaftech.mizan.api.MizanJson
import com.zaftech.mizan.api.NewMealPlan
import okhttp3.HttpUrl
import java.time.LocalDate

/** The people whom the person coaches: Liya shares everything, Dawit nothing, Noah stopped, and Ruth asks. */
class FakeClients(private val plans: FakePlans) {
    private var clients = listOf(
        Client(
            "with-liya", "liya-id", "liya", "Liya",
            canViewNutrition = true, canViewWorkouts = true, canMessage = true, canPlanMeals = true, startedAt = SINCE,
        ),
        Client("with-dawit", "dawit-id", "dawit", "Dawit", startedAt = SINCE),
        Client("with-noah", "noah-id", "noah", "Noah", status = "ended", startedAt = SINCE),
    )
    private var requests = listOf(ClientRequest("with-ruth", "ruth-id", "Ruth", requestedAt = SINCE))

    /** Ruth takes the request back before the person answers it. */
    @Synchronized
    fun ruthWithdraws() {
        requests = emptyList()
    }

    @Synchronized
    fun answer(method: String, url: HttpUrl, body: String): Pair<Int, String>? =
        when ("$method ${url.encodedPath.removePrefix("/api/")}") {
            "GET Trainers/clients" -> 200 to MizanJson.encodeToString(Clients(clients))
            "GET Trainers/requests" -> 200 to MizanJson.encodeToString(ClientRequests(requests))
            "POST Trainers/respond" -> respond(MizanJson.decodeFromString(body))
            "GET Trainers/clients/liya-id/nutrition" -> {
                val ate = url.queryParameter("date") == LocalDate.now().toString()
                200 to MizanJson.encodeToString(if (ate) LUNCH else ClientFood())
            }
            "GET Trainers/clients/liya-id/workouts" -> 200 to WORKOUTS
            "POST Trainers/clients/liya-id/meal-plans" -> {
                val new = MizanJson.decodeFromString<NewMealPlan>(body)
                plans.draftForClient(new.name, new.durationDays, new.people)
            }
            "POST Trainers/clients/liya-id/meal-plans/from-template" -> {
                val new = MizanJson.decodeFromString<ApplyTemplateForClient>(body)
                plans.draftForClient(new.name, days = 7, new.people)
            }
            "POST Ai/clients/liya-id/ask" -> {
                val more = MizanJson.decodeFromString<AskChat>(body).threadId != null
                val reply = ChatMessage("about-liya", fromUser = false, if (more) "Nothing else stands out." else "She ate well.", SINCE)
                200 to MizanJson.encodeToString(ClientAnswer("on-liya", reply, if (more) emptyList() else listOf("nutrition", "training")))
            }
            else -> null
        }

    private fun respond(answer: AnswerClient): Pair<Int, String> {
        val request = requests.find { it.relationshipId == answer.relationshipId } ?: return 404 to "{}"
        requests = requests - request
        if (answer.accept) clients = clients + Client(request.relationshipId, request.clientId, "ruth", request.clientName, startedAt = SINCE)
        return 204 to ""
    }

    private companion object {
        const val SINCE = "2026-01-05T09:00:00Z"
        val LUNCH = ClientFood(
            listOf(ClientFoodLog("shiro", "Shiro", 2.0, "serving", 640.0, 24.0, 80.0, 20.0)),
            ClientFoodTotals(640.0, 24.0, 80.0, 20.0),
        )
        const val WORKOUTS = """{"items":[{"id":"w1","name":"Leg day","workoutDate":"2026-01-06","totalSets":1,"exercises":[
            {"exerciseId":"squat","exerciseName":"Back squat","category":"Strength","tracking":"WeightReps","sets":[{"reps":5,"weightKg":80,"completed":true}]}
        ]}],"totalCount":1}"""
    }
}
