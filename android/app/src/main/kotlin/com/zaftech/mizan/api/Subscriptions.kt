package com.zaftech.mizan.api

import kotlinx.serialization.Serializable

/** What the person pays for, if anything. */
@Serializable
data class MySubscription(
    val isPro: Boolean,
    val isLifetime: Boolean,
    val status: String,
    /** It can be cancelled and kept from Mizan. */
    val canManage: Boolean,
    /** There may be payments. */
    val hasBillingAccount: Boolean,
    val planName: String? = null,
    val interval: String? = null,
    val amountCents: Int? = null,
    val currency: String? = null,
    val currentPeriodEnd: String? = null,
    val nextBilledAt: String? = null,
    val trialEndsAt: String? = null,
    /** Set while a cancellation waits for the end of what is paid. */
    val cancelsAt: String? = null,
) {
    companion object {
        const val TRIAL = "trialing"
        const val UNPAID = "past_due"
        const val YEARLY = "year"
    }
}

@Serializable
data class Payment(
    val id: String,
    val status: String,
    val totalCents: Int,
    val currency: String,
    val billedAt: String? = null,
    val invoiceNumber: String? = null,
)

@Serializable
data class InvoiceLink(val url: String)
