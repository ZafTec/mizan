package com.zaftech.mizan

import android.Manifest
import android.app.UiModeManager
import android.content.ActivityNotFoundException
import android.content.Intent
import android.graphics.Color
import android.os.Build
import android.os.Bundle
import android.provider.Settings
import androidx.activity.ComponentActivity
import androidx.activity.SystemBarStyle
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.activity.result.contract.ActivityResultContracts.RequestPermission
import androidx.activity.result.contract.ActivityResultContracts.StartIntentSenderForResult
import androidx.browser.customtabs.CustomTabsIntent
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.core.app.NotificationManagerCompat
import androidx.core.net.toUri
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import androidx.lifecycle.lifecycleScope
import com.zaftech.mizan.auth.GoogleAccountSheet
import com.zaftech.mizan.push.Place
import com.zaftech.mizan.push.PushService
import com.zaftech.mizan.ui.MizanRoot
import com.zaftech.mizan.ui.theme.Theme
import com.zaftech.mizan.ui.today.Notices
import com.zaftech.mizan.update.AppUpdate
import kotlinx.coroutines.launch

class MainActivity : ComponentActivity() {
    private val services get() = (application as MizanApp).services
    private val updates get() = (application as MizanApp).updates
    private val google = GoogleAccountSheet(this)

    private var notificationsOff by mutableStateOf(false)

    // Play reports how it went through StoreUpdates, which also asks again when the app is back in front.
    private val updateFlow = registerForActivityResult(StartIntentSenderForResult()) {}
    private val askForNotifications = registerForActivityResult(RequestPermission()) { granted ->
        // Android stops asking after a second refusal; only its settings can change the answer then.
        if (!granted && !shouldShowRequestPermissionRationale(Manifest.permission.POST_NOTIFICATIONS)) openNotificationSettings()
    }

    override fun onCreate(savedInstanceState: Bundle?) {
        super.onCreate(savedInstanceState)
        enableEdgeToEdge()
        if (savedInstanceState == null) handle(intent)
        setContent {
            val theme by services.themeChoice.theme.collectAsStateWithLifecycle()
            val dark = theme.isDark()
            LaunchedEffect(dark) { showBarsOn(dark) }
            LaunchedEffect(theme) { rememberTheme(theme) }
            val update by updates.state.collectAsStateWithLifecycle()
            MizanRoot(
                services,
                google,
                ::openBrowser,
                Notices(update, notificationsOff, ::update, ::turnOnNotifications),
            )
        }
    }

    override fun onResume() {
        super.onResume()
        notificationsOff = services.push != null && !NotificationManagerCompat.from(this).areNotificationsEnabled()
        lifecycleScope.launch { updates.check(updateFlow) }
    }

    override fun onNewIntent(intent: Intent) {
        super.onNewIntent(intent)
        handle(intent)
    }

    private fun handle(intent: Intent) {
        // Reopening from Recents delivers the old intent again.
        if (intent.flags and Intent.FLAG_ACTIVITY_LAUNCHED_FROM_HISTORY != 0) return
        intent.getStringExtra(COOK)?.let { services.cookAsked.value = it }
        when (val place = services.placeOf(intent.getStringExtra(PushService.LINK_EXTRA))) {
            is Place.Website -> openBrowser(place.address)
            else -> place?.let { services.placeAsked.value = it }
        }
    }

    /** The clock and the battery must be seen on the theme that the person chose, not on the phone's. */
    private fun showBarsOn(dark: Boolean) = enableEdgeToEdge(
        SystemBarStyle.auto(Color.TRANSPARENT, Color.TRANSPARENT) { dark },
        SystemBarStyle.auto(LIGHT_SCRIM, DARK_SCRIM) { dark },
    )

    /** Android then opens the app in that theme too, before anything is drawn. */
    private fun rememberTheme(theme: Theme) {
        if (Build.VERSION.SDK_INT < Build.VERSION_CODES.S) return
        getSystemService(UiModeManager::class.java).setApplicationNightMode(
            when (theme) {
                Theme.Phone -> UiModeManager.MODE_NIGHT_AUTO
                Theme.Light -> UiModeManager.MODE_NIGHT_NO
                Theme.Dark -> UiModeManager.MODE_NIGHT_YES
            },
        )
    }

    private fun update() {
        if (updates.state.value == AppUpdate.Ready) updates.restart() else lifecycleScope.launch { updates.update(updateFlow) }
    }

    private fun turnOnNotifications() {
        if (Build.VERSION.SDK_INT >= Build.VERSION_CODES.TIRAMISU) {
            askForNotifications.launch(Manifest.permission.POST_NOTIFICATIONS)
        } else {
            openNotificationSettings()
        }
    }

    private fun openNotificationSettings() = startActivity(
        Intent(Settings.ACTION_APP_NOTIFICATION_SETTINGS).putExtra(Settings.EXTRA_APP_PACKAGE, packageName),
    )

    private fun openBrowser(address: String): Boolean = try {
        CustomTabsIntent.Builder().build().launchUrl(this, address.toUri())
        true
    } catch (_: ActivityNotFoundException) {
        false
    }

    companion object {
        /** The id of the recipe to go on cooking. */
        const val COOK = "cook"

        /** Those of [enableEdgeToEdge], for the buttons of Android 9. */
        private val LIGHT_SCRIM = Color.argb(0xe6, 0xFF, 0xFF, 0xFF)
        private val DARK_SCRIM = Color.argb(0x80, 0x1b, 0x1b, 0x1b)
    }
}
