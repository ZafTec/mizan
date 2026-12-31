package com.zaftech.mizan.push

import android.Manifest
import android.app.PendingIntent
import android.content.Intent
import android.content.pm.PackageManager
import android.os.Build
import androidx.core.app.NotificationCompat
import androidx.core.app.NotificationManagerCompat
import androidx.core.content.ContextCompat
import com.google.firebase.messaging.FirebaseMessagingService
import com.google.firebase.messaging.RemoteMessage
import com.zaftech.mizan.MainActivity
import com.zaftech.mizan.MizanApp
import com.zaftech.mizan.R

/** Android shows a notification itself while the app is closed; this shows it while the app is open. */
class PushService : FirebaseMessagingService() {
    @Deprecated("The server sends to tokens; see FirebasePushTokens")
    override fun onNewToken(token: String) {
        (application as MizanApp).services.push?.renew()
    }

    override fun onMessageReceived(message: RemoteMessage) {
        (application as MizanApp).services.inbox.refresh()
        val notification = message.notification ?: return
        val allowed = Build.VERSION.SDK_INT < Build.VERSION_CODES.TIRAMISU ||
            ContextCompat.checkSelfPermission(this, Manifest.permission.POST_NOTIFICATIONS) == PackageManager.PERMISSION_GRANTED
        if (!allowed) return

        val id = (message.data["notificationId"] ?: message.messageId).hashCode()
        val open = Intent(this, MainActivity::class.java).putExtra(LINK_EXTRA, message.data[LINK_EXTRA])
        NotificationManagerCompat.from(this).notify(
            id,
            NotificationCompat.Builder(this, getString(R.string.notification_channel))
                .setSmallIcon(R.drawable.ic_notification)
                .setContentTitle(notification.title)
                .setContentText(notification.body)
                .setStyle(NotificationCompat.BigTextStyle().bigText(notification.body))
                .setAutoCancel(true)
                .setContentIntent(
                    PendingIntent.getActivity(this, id, open, PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT),
                )
                .build(),
        )
    }

    companion object {
        /** The backend's name for the page a notification is about; Android passes it on in the intent. */
        const val LINK_EXTRA = "linkUrl"
    }
}
