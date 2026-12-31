package com.zaftech.mizan.workouts

import android.Manifest
import android.app.AlarmManager
import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import android.content.pm.PackageManager
import android.media.AudioAttributes
import android.media.RingtoneManager
import android.os.Build
import androidx.core.app.NotificationCompat
import androidx.core.app.NotificationManagerCompat
import androidx.core.content.ContextCompat
import com.zaftech.mizan.MainActivity
import com.zaftech.mizan.R
import java.time.Instant

/** A rest that runs, and the exercise that comes after it. */
data class Resting(val endsAt: Instant, val next: String?)

/**
 * Says that a rest is over while the workout is not on the screen: the phone is locked, or another app is
 * open. An alarm does it, because Android may stop the app meanwhile.
 */
class RestAlert(private val context: Context) {
    private val alarms = context.getSystemService(AlarmManager::class.java)
    private val notifications = NotificationManagerCompat.from(context)

    fun createChannel() = context.getSystemService(NotificationManager::class.java).createNotificationChannel(
        NotificationChannel(CHANNEL, context.getString(R.string.rest_channel), NotificationManager.IMPORTANCE_HIGH).apply {
            enableVibration(true)
            setSound(
                RingtoneManager.getDefaultUri(RingtoneManager.TYPE_NOTIFICATION),
                AudioAttributes.Builder().setUsage(AudioAttributes.USAGE_NOTIFICATION_EVENT).build(),
            )
        },
    )

    val notificationsAllowed get() = notifications.areNotificationsEnabled()

    /** Without it an alarm may come minutes late, which is no use for a rest. */
    val exactAllowed get() = Build.VERSION.SDK_INT < Build.VERSION_CODES.S || alarms.canScheduleExactAlarms()

    /** Plans the alert for [rest], in place of the one before; null when nobody rests. */
    fun plan(rest: Resting?) {
        notifications.cancel(NOTIFICATION)
        val alarm = PendingIntent.getBroadcast(
            context,
            0,
            Intent(context, RestReceiver::class.java).putExtra(NEXT, rest?.next),
            PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT,
        )
        if (rest == null || !rest.endsAt.isAfter(Instant.now())) {
            alarms.cancel(alarm)
            return
        }
        val at = rest.endsAt.toEpochMilli()
        try {
            if (exactAllowed) {
                alarms.setExactAndAllowWhileIdle(AlarmManager.RTC_WAKEUP, at, alarm)
            } else {
                alarms.setAndAllowWhileIdle(AlarmManager.RTC_WAKEUP, at, alarm)
            }
        } catch (_: SecurityException) {
            // Taken back between the question and the alarm.
            alarms.setAndAllowWhileIdle(AlarmManager.RTC_WAKEUP, at, alarm)
        }
    }

    internal fun show(next: String?) {
        val allowed = Build.VERSION.SDK_INT < Build.VERSION_CODES.TIRAMISU ||
            ContextCompat.checkSelfPermission(context, Manifest.permission.POST_NOTIFICATIONS) == PackageManager.PERMISSION_GRANTED
        if (!allowed || watched) return
        notifications.notify(
            NOTIFICATION,
            NotificationCompat.Builder(context, CHANNEL)
                .setSmallIcon(R.drawable.ic_notification)
                .setContentTitle(context.getString(R.string.rest_over))
                .setContentText(next?.let { context.getString(R.string.next_exercise, it) })
                .setCategory(NotificationCompat.CATEGORY_ALARM)
                .setPriority(NotificationCompat.PRIORITY_HIGH)
                .setVisibility(NotificationCompat.VISIBILITY_PUBLIC)
                .setAutoCancel(true)
                .setContentIntent(
                    PendingIntent.getActivity(context, NOTIFICATION, Intent(context, MainActivity::class.java), PendingIntent.FLAG_IMMUTABLE),
                )
                .build(),
        )
    }

    companion object {
        /** True while the workout is on the screen, which shows and signals the end of a rest itself. */
        @Volatile var watched = false

        const val CHANNEL = "rest"
        internal const val NEXT = "next"
        private const val NOTIFICATION = 1
    }
}

class RestReceiver : BroadcastReceiver() {
    override fun onReceive(context: Context, intent: Intent) = RestAlert(context).show(intent.getStringExtra(RestAlert.NEXT))
}
