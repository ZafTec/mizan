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
import com.zaftech.mizan.cooking.CookAlert
import com.zaftech.mizan.cooking.Kitchen
import com.zaftech.mizan.cooking.KitchenTimer
import com.zaftech.mizan.push.Place
import com.zaftech.mizan.push.Push
import com.zaftech.mizan.push.PushSetup
import com.zaftech.mizan.push.firebaseTokens
import com.zaftech.mizan.push.placeOf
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
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.distinctUntilChanged
import kotlinx.coroutines.flow.dropWhile
import kotlinx.coroutines.flow.filterNotNull
import kotlinx.coroutines.flow.map
import kotlinx.coroutines.launch
import com.zaftech.mizan.ui.theme.ThemeChoice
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
            cookAlert = CookAlert(this),
            cookingFile = File(noBackupFilesDir, "cooking"),
            themeFile = File(noBackupFilesDir, "theme"),
        )
    }
    val updates by lazy { StoreUpdates(AppUpdateManagerFactory.create(this)) }

    override fun onCreate() {
        super.onCreate()
        RestAlert(this).createChannel()
        CookAlert(this).createChannel()
        getSystemService(NotificationManager::class.java).createNotificationChannel(
            NotificationChannel(
                getString(R.string.notification_channel),
                getString(R.string.notifications),
                NotificationManager.IMPORTANCE_DEFAULT,
            ),
        )
    }
}

/** What the screens need, made once for the process. Without [pushSetup] the app has no push, without the alerts no alarms. */
class Services(
    private val publicOrigin: String,
    apiOrigin: String,
    store: AuthStore,
    workoutFile: File,
    pushSetup: PushSetup? = null,
    io: CoroutineDispatcher = Dispatchers.IO,
    val restAlert: RestAlert? = null,
    val cookAlert: CookAlert? = null,
    cookingFile: File = File(workoutFile.path + "-cooking"),
    themeFile: File = File(workoutFile.path + "-theme"),
) {
    private val scope = CoroutineScope(SupervisorJob() + Dispatchers.Default)
    private val http = OkHttpClient()
    val auth = Auth(apiOrigin, http, store, scope, io)
    val api = MizanApi(apiOrigin, http, auth, io)
    val badges = Badges(api, publicOrigin)
    val inbox = Inbox(api, scope)
    val deleteAccountPage = "$publicOrigin/delete-account"

    /** Where an assistant reaches the person's data. */
    val assistantAddress = "$publicOrigin/mcp"

    /** Where a link of a notification goes; null when that is outside Mizan. */
    fun placeOf(link: String?): Place? = placeOf(link, publicOrigin)

    fun recipePage(slug: String) = "$publicOrigin/recipes/$slug"

    /** Where somebody asks to follow the person whose private link has this [token]. */
    fun followPage(token: String) = "$publicOrigin/u/share?t=$token"

    val push = pushSetup?.let { Push(it, api, auth, scope, io) }

    val workouts = WorkoutSession(api, workoutFile, scope, io)
    val kitchen = Kitchen(cookingFile, scope, io)
    val themeChoice = ThemeChoice(themeFile, scope, io)
    val shoppingTicks = ShoppingTicks(api, scope)

    /** What a notification that the person tapped is about, until its page is open. */
    val placeAsked = MutableStateFlow<Place?>(null)

    /** The recipe whose timer the person tapped outside of the app, until its page is open. */
    val cookAsked = MutableStateFlow<String?>(null)

    init {
        // Also covers a connection that ended without the person signing out.
        scope.launch {
            auth.session.collect {
                if (it == Session.SignedOut) {
                    workouts.forget()
                    kitchen.forget()
                    shoppingTicks.forget()
                    inbox.counted(0)
                }
            }
        }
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
        if (cookAlert != null) {
            scope.launch {
                kitchen.state
                    .filterNotNull()
                    .map { all -> all.flatMap { cooking -> cooking.timers.map { KitchenTimer(cooking.recipe.id, cooking.recipe.title, it) } } }
                    .distinctUntilChanged()
                    .collect(cookAlert::plan)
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
