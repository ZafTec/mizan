package com.zaftech.mizan

import kotlinx.serialization.json.Json
import kotlinx.serialization.json.JsonObject
import kotlinx.serialization.json.JsonPrimitive
import kotlinx.serialization.json.booleanOrNull
import kotlinx.serialization.json.jsonObject
import kotlinx.serialization.json.jsonPrimitive
import okhttp3.HttpUrl

/** Conversations with the assistant, and what the person lets it use. */
class FakeChat {
    /** As the API keeps it: one record, replaced as a whole. */
    @Volatile var consent = JsonObject(AXES.associateWith { JsonPrimitive(false) })

    /** Why it will not answer, as a status and a body, or null. */
    @Volatile var refusal: Pair<Int, String>? = null

    /** While true, a question is answered but the answer is lost on its way. */
    @Volatile var losesAnswers = false

    /** While true, a report does not arrive. */
    @Volatile var reportsFail = false

    /** What comes with the next answers. */
    @Volatile var extras = ""

    /** What happened in the guided setup's next answer, as JSON. */
    @Volatile var recorded = "[]"

    /** The meal ideas that the next question gets. */
    @Volatile var ideas = """{"suggestions":[]}"""
    private var setup: Thread? = null

    private class Thread(val id: String, var title: String, val messages: MutableList<String> = mutableListOf())

    private val threads = mutableListOf<Thread>()
    private val answers = mutableMapOf<String, String>()
    private var said = 0

    val asked: Int get() = answers.size

    fun allow(vararg axes: String) {
        consent = JsonObject(consent + axes.associateWith { JsonPrimitive(true) })
    }

    fun has(id: String, title: String, vararg words: Pair<Boolean, String>) {
        threads += Thread(id, title, words.map { (fromUser, text) -> message(fromUser, text) }.toMutableList())
    }

    /** A status and its body, or null for a call that is not about chatting. */
    fun answer(method: String, url: HttpUrl, body: String, key: String?): Pair<Int, String>? {
        val path = url.encodedPath.removePrefix("/api/Ai/")
        val thread = path.substringAfter("threads/", "").takeIf { it.isNotEmpty() }?.let { id -> (threads + listOfNotNull(setup)).find { it.id == id } }
        return when {
            "$method $path" == "GET onboarding" -> setup?.let { 200 to """{"id":"${it.id}"}""" } ?: (204 to "")
            "$method $path" == "POST onboarding" -> {
                val thread = setup ?: Thread("setup-1", "Getting set up").also { setup = it }
                val reply = message(false, "How much do you weigh now?")
                thread.messages += listOf(message(true, Json.parseToJsonElement(body).jsonObject["message"]!!.jsonPrimitive.content), reply)
                200 to """{"threadId":"${thread.id}","reply":$reply,"performed":$recorded}"""
            }
            "$method $path" == "POST suggestions" -> refusal ?: (200 to ideas)
            "$method $path" == "GET consent" -> 200 to consent.toString()
            "$method $path" == "PUT consent" -> {
                consent = Json.parseToJsonElement(body).jsonObject
                200 to consent.toString()
            }
            "$method $path" == "GET conversation" -> 200 to """{"threadId":${threads.lastOrNull()?.let { "\"${it.id}\"" }}}"""
            "$method $path" == "GET threads" -> 200 to threads.reversed().joinToString(",", "[", "]") {
                """{"id":"${it.id}","title":"${it.title}","updatedAt":"2026-01-02T10:00:00Z","slug":"${it.id}"}"""
            }
            "$method $path" == "POST chat" -> {
                val sent = Json.parseToJsonElement(body).jsonObject
                turn(sent["threadId"]?.jsonPrimitive?.content?.takeIf { it != "null" }, sent["message"]!!.jsonPrimitive.content, checkNotNull(key))
            }
            "$method $path" == "POST chat/image" -> turn(threads.lastOrNull()?.id, "What is in this photo?", checkNotNull(key))
            method == "PUT" && path.startsWith("messages/") -> if (reportsFail) 503 to "{}" else 204 to ""
            !path.startsWith("threads/") -> null
            thread == null -> 404 to """{"errorCode":"not_found","error":"Conversation not found."}"""
            method == "GET" -> 200 to """{"id":"${thread.id}","messages":${thread.messages.joinToString(",", "[", "]")},"hasOlder":false}"""
            method == "PUT" -> {
                thread.title = Json.parseToJsonElement(body).jsonObject["title"]!!.jsonPrimitive.content
                200 to """{"id":"${thread.id}","title":"${thread.title}","updatedAt":"2026-01-02T10:00:00Z"}"""
            }
            else -> {
                threads -= thread
                200 to "{}"
            }
        }
    }

    private fun turn(id: String?, words: String, key: String): Pair<Int, String> {
        answers[key]?.let { return 200 to it }
        refusal?.let { return it }
        val thread = if (id == null) Thread("chat-${threads.size + 1}", "New chat").also { threads += it } else threads.find { it.id == id }
        if (thread == null) return 404 to """{"errorCode":"not_found","error":"Conversation not found."}"""
        val question = message(true, words)
        val reply = message(false, "**Eggs** fit your day:\\n\\n- Two boiled eggs\\n- A slice of toast")
        thread.messages += listOf(question, reply)
        return 200 to """{"threadId":"${thread.id}","message":$question,"reply":$reply$extras}""".also { answers[key] = it }
    }

    private fun message(fromUser: Boolean, text: String) =
        """{"id":"m${++said}","fromUser":$fromUser,"content":"$text","createdAt":"2026-01-02T10:00:00Z"}"""

    fun allowed() = consent.filterValues { it.jsonPrimitive.booleanOrNull == true }.keys

    private companion object {
        val AXES = listOf(
            "enabled", "shareNutrition", "shareTraining", "shareBody",
            "allowWrites", "writeNutrition", "writeTraining", "writeBody",
        )
    }
}
