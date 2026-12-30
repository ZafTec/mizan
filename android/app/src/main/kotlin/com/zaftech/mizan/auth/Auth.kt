package com.zaftech.mizan.auth

import com.zaftech.mizan.api.ApiException
import com.zaftech.mizan.api.await
import com.zaftech.mizan.api.decodeAnswer
import kotlinx.coroutines.CoroutineDispatcher
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.async
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.launch
import kotlinx.coroutines.sync.Mutex
import kotlinx.coroutines.sync.withLock
import kotlinx.coroutines.withContext
import kotlinx.serialization.SerialName
import kotlinx.serialization.Serializable
import okhttp3.FormBody
import okhttp3.HttpUrl
import okhttp3.HttpUrl.Companion.toHttpUrl
import okhttp3.OkHttpClient
import okhttp3.Request
import java.io.IOException
import java.net.URI
import java.net.URISyntaxException
import java.security.MessageDigest

enum class Session { Loading, SignedOut, SignedIn }

/** There is no usable sign-in any more. The app has already returned to the sign-in screen. */
class SignedOutException : IOException("Signed out")

/** The browser or Google came back without a sign-in this app can use. */
class SignInException(message: String) : IOException(message)

/** Google cannot be asked on this phone, or Mizan does not offer it at the moment. */
class GoogleUnavailableException(message: String) : IOException(message)

/** This phone has no Google account to sign in with. */
class NoGoogleAccountException : IOException("No Google account")

/** Shows Google's account sheet. */
fun interface GooglePicker {
    /** An ID token made for [serverClientId] that carries [nonce], or null when the person closed the sheet. */
    suspend fun pick(serverClientId: String, nonce: String): String?
}

/**
 * Signs in as the first-party OAuth client `mizan-android` (docs/ARCHITECTURE.md, "Native clients").
 *
 * A refresh token works once and presenting it again ends the whole connection, so [mutex] allows
 * one refresh at a time and the work runs in [scope]: leaving a screen cannot cancel it between the
 * server's answer and the write to disk.
 */
class Auth(
    publicOrigin: String,
    apiOrigin: String,
    private val http: OkHttpClient,
    private val store: AuthStore,
    private val scope: CoroutineScope,
    private val io: CoroutineDispatcher,
    private val now: () -> Long = System::currentTimeMillis,
) {
    // The backend names itself by its public address, wherever the API is reached.
    private val issuer = "$publicOrigin/api"
    private val endpoint = "$apiOrigin/api/oauth"
    private val signInOptions = "$apiOrigin/api/Auth/sign-in-options"
    private val mutex = Mutex()
    private val _session = MutableStateFlow(Session.Loading)
    val session: StateFlow<Session> = _session.asStateFlow()

    init {
        scope.launch { mutex.withLock { publish(read()) } }
    }

    /**
     * Signs in with the Google account the person picks, and says whether they picked one. The nonce is
     * the challenge of a verifier only this app holds, so the ID token is no use to anyone else.
     */
    suspend fun signInWithGoogle(picker: GooglePicker, timeZone: String): Boolean {
        val clientId = options().googleClientId ?: throw GoogleUnavailableException("Google sign-in is off")
        val verifier = randomToken()
        val idToken = picker.pick(clientId, pkceChallenge(verifier)) ?: return false
        scope.async {
            mutex.withLock {
                save(
                    requestTokens(
                        "grant_type" to "urn:ietf:params:oauth:grant-type:jwt-bearer",
                        "assertion" to idToken,
                        "code_verifier" to verifier,
                        "time_zone" to timeZone,
                    ),
                )
            }
        }.await()
        return true
    }

    /** Starts a sign-in and returns the address to open in the browser. */
    suspend fun begin(): String = mutex.withLock {
        val pending = PendingSignIn(state = randomToken(), verifier = randomToken())
        write(read().copy(pending = pending))
        "$endpoint/authorize".toHttpUrl().newBuilder()
            .addQueryParameter("response_type", "code")
            .addQueryParameter("client_id", CLIENT_ID)
            .addQueryParameter("redirect_uri", REDIRECT_URI)
            .addQueryParameter("scope", "full")
            .addQueryParameter("resource", issuer)
            .addQueryParameter("state", pending.state)
            .addQueryParameter("code_challenge", pkceChallenge(pending.verifier))
            .addQueryParameter("code_challenge_method", "S256")
            .build()
            .toString()
    }

    /** Finishes a sign-in from the address the browser returned to. */
    suspend fun complete(redirect: String) = scope.async {
        mutex.withLock {
            val answer = redirectParameters(redirect)
            val record = read()
            val pending = record.pending ?: throw SignInException("No sign-in is open")
            if (!sameText(answer.queryParameter("state").orEmpty(), pending.state)) {
                throw SignInException("The answer belongs to another sign-in")
            }
            // One answer per attempt, whatever it says.
            write(record.copy(pending = null))
            answer.queryParameter("error")?.let { throw SignInException(it) }
            if (answer.queryParameter("iss") != issuer) throw SignInException("The answer came from another server")
            val code = answer.queryParameter("code") ?: throw SignInException("The answer has no code")

            save(
                requestTokens(
                    "grant_type" to "authorization_code",
                    "code" to code,
                    "code_verifier" to pending.verifier,
                    "redirect_uri" to REDIRECT_URI,
                ),
            )
        }
    }.await()

    /** An access token that is good for the next request, refreshed first when it is about to end. */
    suspend fun accessToken(): String = usableToken { it.expiresAtMillis - now() > EXPIRY_MARGIN_MILLIS }

    /** Called when the API refused [rejected]. Another request may have replaced it already. */
    suspend fun replace(rejected: String): String = usableToken { it.access != rejected }

    suspend fun signOut() = scope.async {
        mutex.withLock {
            val tokens = read().tokens
            write(AuthRecord())
            publish(AuthRecord())
            if (tokens != null) {
                val form = FormBody.Builder().add("token", tokens.refresh).add("client_id", CLIENT_ID).build()
                try {
                    http.newCall(Request.Builder().url("$endpoint/revoke").post(form).build()).await().close()
                } catch (_: IOException) {
                    // Offline: the tokens are gone from this device and end on the server by themselves.
                }
            }
        }
    }.await()

    private suspend fun usableToken(usable: (Tokens) -> Boolean): String = scope.async {
        mutex.withLock {
            val tokens = read().tokens ?: throw SignedOutException()
            if (usable(tokens)) return@withLock tokens.access
            try {
                save(requestTokens("grant_type" to "refresh_token", "refresh_token" to tokens.refresh))
            } catch (e: ApiException) {
                if (e.code != "invalid_grant") throw e
                write(AuthRecord())
                publish(AuthRecord())
                throw SignedOutException()
            }
        }
    }.await()

    private suspend fun save(answer: TokenResponse): String {
        val record = AuthRecord(
            Tokens(answer.accessToken, answer.refreshToken, now() + answer.expiresIn * 1000),
        )
        write(record)
        publish(record)
        return answer.accessToken
    }

    private suspend fun requestTokens(vararg fields: Pair<String, String>): TokenResponse {
        val form = FormBody.Builder().add("client_id", CLIENT_ID)
        fields.forEach { (name, value) -> form.add(name, value) }
        return ask(Request.Builder().url("$endpoint/token").post(form.build()).build())
    }

    private suspend fun options(): SignInOptions = ask(Request.Builder().url(signInOptions).build())

    /** For the few requests that are made without a sign-in. */
    private suspend inline fun <reified T> ask(request: Request): T = http.newCall(request).await().use { response ->
        val body = withContext(io) { response.body.string() }
        if (!response.isSuccessful) throw ApiException.from(response.code, body)
        decodeAnswer(body)
    }

    private fun publish(record: AuthRecord) {
        _session.value = if (record.tokens == null) Session.SignedOut else Session.SignedIn
    }

    private suspend fun read() = withContext(io) { store.read() }

    private suspend fun write(record: AuthRecord) = withContext(io) { store.write(record) }

    @Serializable
    private data class SignInOptions(val googleClientId: String? = null)

    @Serializable
    private data class TokenResponse(
        @SerialName("access_token") val accessToken: String,
        @SerialName("refresh_token") val refreshToken: String,
        @SerialName("expires_in") val expiresIn: Long,
    )

    companion object {
        const val CLIENT_ID = "mizan-android"
        const val REDIRECT_URI = "com.zaftech.mizan:/oauth2redirect"
        private const val EXPIRY_MARGIN_MILLIS = 60_000L

        /** OkHttp reads only http addresses, so the query is moved onto one to be decoded. */
        private fun redirectParameters(redirect: String): HttpUrl {
            val query = try {
                URI(redirect).rawQuery
            } catch (_: URISyntaxException) {
                null
            }
            return "http://redirect/".toHttpUrl().newBuilder().encodedQuery(query).build()
        }

        private fun sameText(a: String, b: String) = MessageDigest.isEqual(a.toByteArray(), b.toByteArray())
    }
}
