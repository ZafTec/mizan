package com.zaftech.mizan

import android.Manifest
import android.content.ActivityNotFoundException
import android.content.Intent
import android.os.Build
import android.os.Bundle
import android.provider.Settings
import androidx.activity.ComponentActivity
import androidx.activity.compose.setContent
import androidx.activity.enableEdgeToEdge
import androidx.activity.result.contract.ActivityResultContracts.RequestPermission
import androidx.activity.result.contract.ActivityResultContracts.StartIntentSenderForResult
import androidx.activity.viewModels
import androidx.browser.customtabs.CustomTabsIntent
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.setValue
import androidx.core.app.NotificationManagerCompat
import androidx.core.net.toUri
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import androidx.lifecycle.lifecycleScope
import androidx.lifecycle.viewmodel.initializer
import androidx.lifecycle.viewmodel.viewModelFactory
import com.zaftech.mizan.auth.GoogleAccountSheet
import com.zaftech.mizan.push.PushService
import com.zaftech.mizan.push.webPageFor
import com.zaftech.mizan.ui.MizanRoot
import com.zaftech.mizan.ui.signin.SignInViewModel
import com.zaftech.mizan.ui.today.Notices
import com.zaftech.mizan.update.AppUpdate
import kotlinx.coroutines.launch

class MainActivity : ComponentActivity() {
    private val services get() = (application as MizanApp).services
    private val updates get() = (application as MizanApp).updates
    private val signIn: SignInViewModel by viewModels {
        viewModelFactory { initializer { SignInViewModel(services.auth) } }
    }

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
            val update by updates.state.collectAsStateWithLifecycle()
            MizanRoot(
                services,
                signIn,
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
        if (intent.action == Intent.ACTION_VIEW) {
            intent.dataString?.let(signIn::onRedirect)
        } else {
            webPageFor(intent.getStringExtra(PushService.LINK_EXTRA), BuildConfig.PUBLIC_ORIGIN)?.let(::openBrowser)
        }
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
}
