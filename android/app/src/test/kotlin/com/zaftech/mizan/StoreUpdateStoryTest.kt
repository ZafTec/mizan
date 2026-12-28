package com.zaftech.mizan

import androidx.activity.ComponentActivity
import androidx.activity.result.contract.ActivityResultContracts.StartIntentSenderForResult
import com.google.android.gms.tasks.Task
import com.google.android.gms.tasks.Tasks
import com.google.android.play.core.appupdate.AppUpdateInfo
import com.google.android.play.core.appupdate.AppUpdateManager
import com.google.android.play.core.appupdate.testing.FakeAppUpdateManager
import com.google.android.play.core.install.model.AppUpdateType
import com.zaftech.mizan.update.AppUpdate
import com.zaftech.mizan.update.StoreUpdates
import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.launch
import kotlinx.coroutines.runBlocking
import org.junit.Assert.assertEquals
import org.junit.Assert.assertFalse
import org.junit.Assert.assertTrue
import org.junit.Before
import org.junit.Test
import org.junit.runner.RunWith
import org.robolectric.Robolectric
import org.robolectric.RobolectricTestRunner
import org.robolectric.Shadows.shadowOf

@RunWith(RobolectricTestRunner::class)
class StoreUpdateStoryTest {
    private val activity = Robolectric.buildActivity(ComponentActivity::class.java).setup().get()
    private val launcher = activity.activityResultRegistry.register("update", StartIntentSenderForResult()) {}
    private lateinit var play: FakeAppUpdateManager
    private lateinit var updates: StoreUpdates

    @Before fun open() {
        play = FakeAppUpdateManager(activity)
        updates = StoreUpdates(play)
    }

    @Test fun `without a new version there is nothing to say`() {
        check()
        assertEquals(AppUpdate.None, updates.state.value)
    }

    @Test fun `an ordinary version waits until the person takes it, downloads, and restarts`() {
        play.setUpdateAvailable(2)
        check()
        assertEquals(AppUpdate.Available, updates.state.value)
        assertFalse("nobody is interrupted", play.isConfirmationDialogVisible || play.isImmediateFlowVisible)

        run { updates.update(launcher) }
        assertTrue(play.isConfirmationDialogVisible)
        play.userAcceptsUpdate()
        play.downloadStarts()
        assertEquals(AppUpdate.Downloading, updates.state.value)
        play.downloadCompletes()
        assertEquals(AppUpdate.Ready, updates.state.value)

        updates.restart()
        assertTrue(play.isInstallSplashScreenVisible)
    }

    @Test fun `a download that fails can be started again`() {
        play.setUpdateAvailable(2)
        run { updates.update(launcher) }
        play.userAcceptsUpdate()
        play.downloadStarts()
        play.downloadFails()
        assertEquals(AppUpdate.Available, updates.state.value)
    }

    @Test fun `an urgent version asks on the whole screen, once`() {
        play.setUpdateAvailable(2, AppUpdateType.IMMEDIATE)
        play.setUpdatePriority(4)
        check()
        assertTrue(play.isImmediateFlowVisible)

        play.userRejectsUpdate()
        check()
        assertFalse(play.isImmediateFlowVisible)
        assertEquals(AppUpdate.Available, updates.state.value)
    }

    @Test fun `a phone without a working Google Play runs the app all the same`() {
        val broken = object : AppUpdateManager by play {
            override fun getAppUpdateInfo(): Task<AppUpdateInfo> =
                Tasks.forException(IllegalStateException("Failed to bind to the service."))
        }
        updates = StoreUpdates(broken)
        check()
        run { updates.update(launcher) }
        assertEquals(AppUpdate.None, updates.state.value)
    }

    private fun check() = run { updates.check(launcher) }

    /** Play answers on the main thread, which the test has to let run. */
    private fun run(step: suspend () -> Unit) = runBlocking {
        val job = launch(Dispatchers.Unconfined) { step() }
        shadowOf(activity.mainLooper).idle()
        job.join()
    }
}
