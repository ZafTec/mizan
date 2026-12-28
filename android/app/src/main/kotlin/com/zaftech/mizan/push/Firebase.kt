package com.zaftech.mizan.push

import android.content.Context
import com.google.android.gms.tasks.Task
import com.google.firebase.FirebaseApp
import com.google.firebase.FirebaseOptions
import com.google.firebase.messaging.FirebaseMessaging
import com.zaftech.mizan.BuildConfig
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.tasks.await
import java.io.IOException

/** Starts Firebase with the build's settings, or returns null when the build has none. */
fun firebaseTokens(context: Context): PushTokens? {
    if (BuildConfig.FIREBASE_APP_ID.isEmpty()) return null
    FirebaseApp.initializeApp(
        context,
        FirebaseOptions.Builder()
            .setProjectId(BuildConfig.FIREBASE_PROJECT_ID)
            .setApplicationId(BuildConfig.FIREBASE_APP_ID)
            .setApiKey(BuildConfig.FIREBASE_API_KEY)
            .setGcmSenderId(BuildConfig.FIREBASE_SENDER_ID)
            .build(),
    )
    return FirebasePushTokens(FirebaseMessaging.getInstance())
}

/** Google prefers installation ids to tokens now, but Mizan's server sends to tokens, which still work. */
@Suppress("DEPRECATION")
private class FirebasePushTokens(private val messaging: FirebaseMessaging) : PushTokens {
    override suspend fun current(): String = messaging.token.answer()

    override suspend fun delete() {
        messaging.deleteToken().answer()
    }

    /** Firebase reports an unreachable service with exceptions of several unrelated types. */
    private suspend fun <T> Task<T>.answer(): T = try {
        await()
    } catch (e: CancellationException) {
        throw e
    } catch (e: Exception) {
        throw IOException("Firebase did not answer", e)
    }
}
