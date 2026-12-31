package com.zaftech.mizan.workouts

import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import android.media.AudioAttributes
import android.media.RingtoneManager
import com.zaftech.mizan.Alarms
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
    val alarms = Alarms(context)

    fun createChannel() = context.getSystemService(NotificationManager::class.java).createNotificationChannel(
        NotificationChannel(CHANNEL, context.getString(R.string.rest_channel), NotificationManager.IMPORTANCE_HIGH).apply {
            enableVibration(true)
            setSound(
                RingtoneManager.getDefaultUri(RingtoneManager.TYPE_NOTIFICATION),
                AudioAttributes.Builder().setUsage(AudioAttributes.USAGE_NOTIFICATION_EVENT).build(),
            )
        },
    )

    /** Plans the alert for [rest], in place of the one before; null when nobody rests. */
    fun plan(rest: Resting?) {
        alarms.notifications.cancel(NOTIFICATION)
        val alarm = PendingIntent.getBroadcast(
            context,
            0,
            Intent(context, RestReceiver::class.java).putExtra(NEXT, rest?.next),
            PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT,
        )
        if (rest == null || !rest.endsAt.isAfter(Instant.now())) alarms.cancel(alarm) else alarms.set(rest.endsAt, alarm)
    }

    internal fun show(next: String?) {
        if (watched) return
        alarms.show(
            null,
            NOTIFICATION,
            CHANNEL,
            context.getString(R.string.rest_over),
            next?.let { context.getString(R.string.next_exercise, it) },
            PendingIntent.getActivity(context, NOTIFICATION, Intent(context, MainActivity::class.java), PendingIntent.FLAG_IMMUTABLE),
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
