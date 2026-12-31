package com.zaftech.mizan

import android.Manifest
import android.app.AlarmManager
import android.app.PendingIntent
import android.content.Context
import android.content.pm.PackageManager
import android.os.Build
import androidx.core.app.NotificationCompat
import androidx.core.app.NotificationManagerCompat
import androidx.core.content.ContextCompat
import java.time.Instant

/** Alarms that ring in time although Android may have stopped the app, and the notifications that they show. */
class Alarms(private val context: Context) {
    private val alarms = context.getSystemService(AlarmManager::class.java)
    val notifications = NotificationManagerCompat.from(context)

    val notificationsAllowed get() = notifications.areNotificationsEnabled()

    /** Without it an alarm may come minutes late, which is no use for a rest or a pan on the stove. */
    val exactAllowed get() = Build.VERSION.SDK_INT < Build.VERSION_CODES.S || alarms.canScheduleExactAlarms()

    fun set(at: Instant, alarm: PendingIntent) {
        val millis = at.toEpochMilli()
        try {
            if (exactAllowed) {
                alarms.setExactAndAllowWhileIdle(AlarmManager.RTC_WAKEUP, millis, alarm)
            } else {
                alarms.setAndAllowWhileIdle(AlarmManager.RTC_WAKEUP, millis, alarm)
            }
        } catch (_: SecurityException) {
            // Taken back between the question and the alarm.
            alarms.setAndAllowWhileIdle(AlarmManager.RTC_WAKEUP, millis, alarm)
        }
    }

    fun cancel(alarm: PendingIntent) = alarms.cancel(alarm)

    /** Shows on the lock screen too, and opens the app with [open]. Nothing happens where notifications are off. */
    fun show(tag: String?, id: Int, channel: String, title: String, text: String?, open: PendingIntent) {
        val allowed = Build.VERSION.SDK_INT < Build.VERSION_CODES.TIRAMISU ||
            ContextCompat.checkSelfPermission(context, Manifest.permission.POST_NOTIFICATIONS) == PackageManager.PERMISSION_GRANTED
        if (!allowed) return
        notifications.notify(
            tag,
            id,
            NotificationCompat.Builder(context, channel)
                .setSmallIcon(R.drawable.ic_notification)
                .setContentTitle(title)
                .setContentText(text)
                .setCategory(NotificationCompat.CATEGORY_ALARM)
                .setPriority(NotificationCompat.PRIORITY_HIGH)
                .setVisibility(NotificationCompat.VISIBILITY_PUBLIC)
                .setAutoCancel(true)
                .setContentIntent(open)
                .build(),
        )
    }
}
