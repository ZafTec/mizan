package com.zaftech.mizan.cooking

import android.app.NotificationChannel
import android.app.NotificationManager
import android.app.PendingIntent
import android.content.BroadcastReceiver
import android.content.Context
import android.content.Intent
import android.media.AudioAttributes
import android.media.RingtoneManager
import android.net.Uri
import com.zaftech.mizan.Alarms
import com.zaftech.mizan.MainActivity
import com.zaftech.mizan.R
import java.time.Instant

/** A timer with the recipe that it belongs to. */
data class KitchenTimer(val recipeId: String, val recipe: String, val timer: CookTimer) {
    val key: String get() = "$recipeId/${timer.id}"
}

/** Rings for each timer while its recipe is not on the screen: another app is open, or the phone is locked. */
class CookAlert(private val context: Context) {
    val alarms = Alarms(context)
    private var planned = emptyMap<String, KitchenTimer>()

    fun createChannel() = context.getSystemService(NotificationManager::class.java).createNotificationChannel(
        NotificationChannel(CHANNEL, context.getString(R.string.timer_channel), NotificationManager.IMPORTANCE_HIGH).apply {
            enableVibration(true)
            setSound(
                RingtoneManager.getDefaultUri(RingtoneManager.TYPE_ALARM),
                AudioAttributes.Builder().setUsage(AudioAttributes.USAGE_ALARM).build(),
            )
        },
    )

    /** Plans one alarm for each of [timers], and takes back those of timers that are gone. */
    fun plan(timers: List<KitchenTimer>) {
        val now = Instant.now()
        val next = timers.associateBy { it.key }
        (planned - next.keys).values.forEach {
            alarms.cancel(alarm(it))
            hide(it)
        }
        next.values.filter { it.timer != planned[it.key]?.timer }.forEach {
            val endsAt = Instant.ofEpochMilli(it.timer.endsAt)
            if (endsAt.isAfter(now)) {
                hide(it)
                alarms.set(endsAt, alarm(it))
            }
        }
        planned = next
    }

    private fun hide(timer: KitchenTimer) = alarms.notifications.cancel(timer.key, NOTIFICATION)

    /** Android tells alarms apart by their address, not by what they carry. */
    private fun alarm(timer: KitchenTimer) = PendingIntent.getBroadcast(
        context,
        0,
        Intent(context, CookReceiver::class.java)
            .setData(Uri.fromParts("mizan-timer", timer.key, null))
            .putExtra(MainActivity.COOK, timer.recipeId)
            .putExtra(RECIPE, timer.recipe)
            .putExtra(LABEL, timer.timer.label),
        PendingIntent.FLAG_IMMUTABLE or PendingIntent.FLAG_UPDATE_CURRENT,
    )

    internal fun show(alarm: Intent) {
        val recipeId = alarm.getStringExtra(MainActivity.COOK) ?: return
        if (watched == recipeId) return
        alarms.show(
            alarm.data?.schemeSpecificPart,
            NOTIFICATION,
            CHANNEL,
            context.getString(R.string.time_is_up),
            context.getString(R.string.timer_of, alarm.getStringExtra(LABEL), alarm.getStringExtra(RECIPE)),
            PendingIntent.getActivity(
                context,
                NOTIFICATION,
                Intent(context, MainActivity::class.java)
                    .setData(Uri.fromParts("mizan-cook", recipeId, null))
                    .putExtra(MainActivity.COOK, recipeId),
                PendingIntent.FLAG_IMMUTABLE,
            ),
        )
    }

    companion object {
        /** The recipe that is cooked on the screen, which rings for its timers itself. */
        @Volatile var watched: String? = null

        const val CHANNEL = "timer"
        private const val RECIPE = "recipe"
        private const val LABEL = "label"
        private const val NOTIFICATION = 2
    }
}

class CookReceiver : BroadcastReceiver() {
    override fun onReceive(context: Context, intent: Intent) = CookAlert(context).show(intent)
}
