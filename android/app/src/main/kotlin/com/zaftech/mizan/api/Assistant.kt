package com.zaftech.mizan.api

import java.io.IOException
import java.net.SocketTimeoutException

/** The assistant is switched off, down or too slow. The rest of Mizan goes on without it. */
class AssistantUnavailableException(cause: IOException) : IOException(cause)

/** Runs [call], and tells an assistant that is out from one that said why it will not answer. */
suspend fun <T> askAssistant(call: suspend () -> T): T = try {
    call()
} catch (e: SocketTimeoutException) {
    throw AssistantUnavailableException(e)
} catch (e: ApiException) {
    val explained = e.detail != null && (e.status == 400 || e.code.orEmpty().startsWith("ai_"))
    throw if (explained) e else AssistantUnavailableException(e)
}
