package com.zaftech.mizan

import android.app.Application
import android.app.NotificationChannel
import android.app.NotificationManager
import android.os.Build
import com.google.android.play.core.appupdate.AppUpdateManagerFactory
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.auth.Auth
import com.zaftech.mizan.auth.AuthStore
import com.zaftech.mizan.auth.KeystoreAuthStore
import com.zaftech.mizan.auth.Session
import com.zaftech.mizan.push.Push
import com.zaftech.mizan.push.PushSetup
import com.zaftech.mizan.push.firebaseTokens
import com.zaftech.mizan.update.StoreUpdates
import com.zaftech.mizan.workouts.RestAlert
import com.zaftech.mizan.workouts.Resting
import com.zaftech.mizan.workouts.WorkoutSession
import com.zaftech.mizan.workouts.nextExercise
import kotlinx.coroutines.CoroutineDispatcher
import kotlinx.coroutines.CoroutineScope
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.Job
import kotlinx.coroutines.SupervisorJob
import kotlinx.coroutines.flow.distinctUntilChanged
import kotlinx.coroutines.flow.dropWhile
import kotlinx.coroutines.flow.map
import kotlinx.coroutines.launch
import okhttp3.OkHttpClient
import java.io.File

class MizanApp : Application() {
    val services by lazy {
        val push = firebaseTokens(this)?.let { PushSetup(it, File(noBackupFilesDir, "push"), Build.MODEL) }
        Services(
            BuildConfig.PUBLIC_ORIGIN,
            BuildConfig.API_ORIGIN,
            KeystoreAuthStore(noBackupFilesDir),
            File(noBackupFilesDir, "workout"),
            push,
            restAlert = RestAlert(this),
        )
    }
    val updates by lazy { StoreUpdates(AppUpdateManagerFactory.create(this)) }

    override fun onCreate() {
        super.onCreate()
        RestAlert(this).createChannel()
        getSystemService(NotificationManager::class.java).createNotificationChannel(
            NotificationChannel(
                getString(R.string.notification_channel),
                getString(R.string.notifications),
                NotificationManager.IMPORTANCE_DEFAULT,
            ),
        )
    }
}

/** What the screens need, made once for the process. Without [pushSetup] the app has no push, without [restAlert] no alarm. */
class Services(
    publicOrigin: String,
    apiOrigin: String,
    store: AuthStore,
    workoutFile: File,
    pushSetup: PushSetup? = null,
    io: CoroutineDispatcher = Dispatchers.IO,
    val restAlert: RestAlert? = null,
) {
    private val scope = CoroutineScope(SupervisorJob() + Dispatchers.Default)
    private val http = OkHttpClient()
    val auth = Auth(apiOrigin, http, store, scope, io)
    val api = MizanApi(apiOrigin, http, auth, io)
    val deleteAccountPage = "$publicOrigin/delete-account"
    val push = pushSetup?.let { Push(it, api, auth, scope, io) }

    val workouts = WorkoutSession(api, workoutFile, scope, io)

    init {
        // Also covers a connection that ended without the person signing out.
        scope.launch { auth.session.collect { if (it == Session.SignedOut) workouts.forget() } }
        if (restAlert != null) {
            scope.launch {
                workouts.state
                    // Nothing is known yet: an alarm from before the app was stopped must stay.
                    .dropWhile { !it.ready && it.draft == null }
                    .map { state -> state.draft?.restTimer?.let { Resting(it.endsAt, state.draft?.nextExercise?.name) } }
                    .distinctUntilChanged()
                    .collect(restAlert::plan)
            }
        }
    }

    /** Runs to its end even when the screen that asked for it is gone. */
    fun signOut(): Job = scope.launch {
        workouts.push()
        push?.unregister()
        auth.signOut()
    }
}
