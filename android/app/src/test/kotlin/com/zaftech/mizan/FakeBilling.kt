package com.zaftech.mizan

import com.zaftech.mizan.api.MizanJson
import com.zaftech.mizan.api.MySubscription
import com.zaftech.mizan.api.Payment

/** What the person pays Mizan. They are on Free until a test says otherwise. */
class FakeBilling {
    @Volatile var mine = FREE
    @Volatile var payments = listOf(
        Payment("txn_2", "completed", 499, "USD", "2026-12-05T09:00:00Z", "325-10002"),
        Payment("txn_1", "past_due", 499, "USD", "2026-11-05T09:00:00Z"),
    )

    /** While true, the payment company does not answer. */
    @Volatile var down = false

    @Synchronized
    fun answer(line: String): Pair<Int, String>? = when (line) {
        "GET /api/Subscriptions/me" -> 200 to MizanJson.encodeToString(mine)
        "POST /api/Subscriptions/cancel" -> {
            mine = mine.copy(cancelsAt = mine.nextBilledAt, nextBilledAt = null)
            200 to MizanJson.encodeToString(mine)
        }
        "POST /api/Subscriptions/resume" -> {
            mine = mine.copy(nextBilledAt = mine.cancelsAt, cancelsAt = null)
            200 to MizanJson.encodeToString(mine)
        }
        "GET /api/Subscriptions/transactions" ->
            if (down) 502 to """{"error":"Could not reach Paddle.","errorCode":"paddle_unavailable"}""" else 200 to MizanJson.encodeToString(payments)
        "GET /api/Subscriptions/transactions/txn_2/invoice" -> 200 to """{"url":"$INVOICE"}"""
        else -> null
    }

    companion object {
        const val INVOICE = "https://invoices.example.test/325-10002.pdf"
        val FREE = MySubscription(isPro = false, isLifetime = false, status = "none", canManage = false, hasBillingAccount = false)
        val MONTHLY = MySubscription(
            isPro = true, isLifetime = false, status = "active", canManage = true, hasBillingAccount = true,
            planName = "Pro monthly", interval = "month", amountCents = 499, currency = "USD", nextBilledAt = "2027-01-05T09:00:00Z",
        )
    }
}
