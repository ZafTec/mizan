package com.zaftech.mizan.update

import android.util.Log
import androidx.activity.result.ActivityResultLauncher
import androidx.activity.result.IntentSenderRequest
import com.google.android.play.core.appupdate.AppUpdateInfo
import com.google.android.play.core.appupdate.AppUpdateManager
import com.google.android.play.core.appupdate.AppUpdateOptions
import com.google.android.play.core.install.InstallStateUpdatedListener
import com.google.android.play.core.install.model.AppUpdateType
import com.google.android.play.core.install.model.InstallStatus
import com.google.android.play.core.install.model.UpdateAvailability
import kotlinx.coroutines.CancellationException
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.tasks.await

enum class AppUpdate { None, Available, Downloading, Ready }

/**
 * New versions from Google Play, the only source Play lets an app update itself from. A release sent
 * with priority [URGENT] or more asks on the whole screen, once per start; any other waits in a note
 * and downloads while the app is used.
 */
class StoreUpdates(private val manager: AppUpdateManager) {
    private val _state = MutableStateFlow(AppUpdate.None)
    val state: StateFlow<AppUpdate> = _state.asStateFlow()

    private var asked = false

    init {
        // For the life of the process, so it is never unregistered.
        manager.registerListener(
            InstallStateUpdatedListener { install ->
                when (install.installStatus()) {
                    InstallStatus.PENDING, InstallStatus.DOWNLOADING -> _state.value = AppUpdate.Downloading
                    InstallStatus.DOWNLOADED -> _state.value = AppUpdate.Ready
                    InstallStatus.CANCELED, InstallStatus.FAILED -> _state.value = AppUpdate.Available
                    else -> Unit
                }
            },
        )
    }

    /** Called whenever the app comes to the front. */
    suspend fun check(launcher: ActivityResultLauncher<IntentSenderRequest>) {
        val info = info() ?: return
        val availability = info.updateAvailability()
        val interrupted = availability == UpdateAvailability.DEVELOPER_TRIGGERED_UPDATE_IN_PROGRESS
        val available = availability == UpdateAvailability.UPDATE_AVAILABLE
        val urgent = info.updatePriority() >= URGENT && info.isUpdateTypeAllowed(AppUpdateType.IMMEDIATE)

        _state.value = when {
            info.installStatus() == InstallStatus.DOWNLOADED -> AppUpdate.Ready
            urgent && (interrupted || available && !asked) -> {
                asked = true
                start(info, AppUpdateType.IMMEDIATE, launcher)
                AppUpdate.Available
            }
            info.installStatus() in DOWNLOADING -> AppUpdate.Downloading
            available -> AppUpdate.Available
            else -> AppUpdate.None
        }
    }

    /** The person chose to update. */
    suspend fun update(launcher: ActivityResultLauncher<IntentSenderRequest>) {
        // Play accepts each answer for one start only.
        val info = info() ?: return
        val type = if (info.isUpdateTypeAllowed(AppUpdateType.FLEXIBLE)) AppUpdateType.FLEXIBLE else AppUpdateType.IMMEDIATE
        start(info, type, launcher)
    }

    /** Installs the downloaded version, which restarts the app. */
    fun restart() {
        manager.completeUpdate()
    }

    private fun start(info: AppUpdateInfo, type: Int, launcher: ActivityResultLauncher<IntentSenderRequest>) {
        manager.startUpdateFlowForResult(info, launcher, AppUpdateOptions.newBuilder(type).build())
    }

    private suspend fun info(): AppUpdateInfo? = try {
        manager.appUpdateInfo.await()
    } catch (e: CancellationException) {
        throw e
    } catch (e: Exception) {
        // Installed from a file, or a phone without a working Google Play, which fails with a type of its own.
        Log.i("Mizan", "Google Play has no updates for this install: ${e.message}")
        null
    }

    private companion object {
        const val URGENT = 4
        val DOWNLOADING = setOf(InstallStatus.PENDING, InstallStatus.DOWNLOADING)
    }
}
