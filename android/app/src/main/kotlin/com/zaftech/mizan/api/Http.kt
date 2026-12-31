package com.zaftech.mizan.api

import kotlinx.coroutines.suspendCancellableCoroutine
import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable
import kotlinx.serialization.json.Json
import okhttp3.Call
import okhttp3.Callback
import okhttp3.Response
import java.io.IOException
import java.util.UUID
import kotlin.coroutines.resumeWithException

val MizanJson = Json {
    ignoreUnknownKeys = true
    explicitNulls = false
}

/** Reads an answer. One that is not Mizan's, such as a Wi-Fi sign-in page, counts as not reaching it. */
internal inline fun <reified T> decodeAnswer(body: String): T = try {
    MizanJson.decodeFromString<T>(body)
} catch (e: IllegalArgumentException) {
    // The cause can quote the body, which may hold tokens, so only its type is kept.
    throw IOException("The answer is not Mizan's: ${e.javaClass.simpleName}")
}

/**
 * Names one write, so that sending it again after a lost answer cannot log it twice. The same body
 * keeps its key until [done]; a changed body is another write.
 */
class IdempotencyKey<T> {
    private var pending: Pair<T, String>? = null

    fun of(body: T): String =
        pending?.takeIf { it.first == body }?.second
            ?: UUID.randomUUID().toString().also { pending = body to it }

    fun done() {
        pending = null
    }
}

/** The API refused a request. [detail] is its own sentence for the person, when it sent one. */
class ApiException(val status: Int, val code: String?, val detail: String?) : IOException("HTTP $status ${code.orEmpty()}") {
    companion object {
        /** Reads every shape: `errorCode`/`error` or `message` from the API, `error`/`error_description` from OAuth. */
        fun from(status: Int, body: String): ApiException {
            val parsed = try {
                MizanJson.decodeFromString<ErrorBody>(body)
            } catch (_: IllegalArgumentException) {
                // A proxy in front of the API answers in HTML.
                ErrorBody()
            }
            return if (parsed.errorCode != null) {
                ApiException(status, parsed.errorCode, parsed.error)
            } else {
                ApiException(status, parsed.error, parsed.description ?: parsed.message)
            }
        }
    }

    @Serializable
    private data class ErrorBody(
        val errorCode: String? = null,
        val error: String? = null,
        /** The reason of a command that answers with its own result. */
        val message: String? = null,
        @SerialName("error_description") val description: String? = null,
    )
}

suspend fun Call.await(): Response = suspendCancellableCoroutine { continuation ->
    continuation.invokeOnCancellation { cancel() }
    enqueue(object : Callback {
        override fun onFailure(call: Call, e: IOException) {
            continuation.resumeWithException(e)
        }

        override fun onResponse(call: Call, response: Response) {
            continuation.resume(response) { _, unused, _ -> unused.close() }
        }
    })
}
