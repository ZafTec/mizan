package com.zaftech.mizan.api

import kotlinx.serialization.Serializable

/** The person's own account. */
@Serializable
data class MyAccount(
    val email: String,
    val createdAt: String,
    val name: String? = null,
    /** The address of their photo, here or at Google. */
    val image: String? = null,
    val timeZoneId: String? = null,
    val priceRegionCode: String? = null,
    /** Whether notifications go to the connected Telegram chat too. */
    val notifyByTelegram: Boolean = false,
)

/** Null leaves a part as it is. */
@Serializable
data class ChangeAccount(
    val name: String? = null,
    val image: String? = null,
    val timeZoneId: String? = null,
    val priceRegionCode: String? = null,
    val notifyByTelegram: Boolean? = null,
)

/** A market that foods have prices in. */
@Serializable
data class PriceRegion(val code: String, val name: String, val currency: String) {
    companion object {
        /** Where prices come from until the person chooses. */
        const val DEFAULT = "ET-AA"
    }
}

/** What is used of the assistant today. Estimates and plans have allowances of their own. */
@Serializable
data class AssistantUsage(val today: Allowance, val estimates: Allowance, val planning: Allowance)

@Serializable
data class Allowance(
    val requestsUsed: Int,
    val requestLimit: Int,
    val tokensUsed: Int,
    val tokenLimit: Int,
    val resetsAt: String,
)

/** A browser that is signed in to the website. */
@Serializable
data class BrowserSession(val id: String, val lastSeenAt: String, val userAgent: String? = null, val ipAddress: String? = null)

@Serializable
data class ChangePassword(val currentPassword: String?, val newPassword: String)

@Serializable
data class UploadedPhoto(val url: String)
