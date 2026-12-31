package com.zaftech.mizan

import com.zaftech.mizan.api.BrowserSession
import com.zaftech.mizan.api.ChangeAccount
import com.zaftech.mizan.api.MizanJson
import com.zaftech.mizan.api.MyAccount

/** The person's account: what it holds, and where its website is open. */
class FakeAccount(private val origin: () -> String) {
    @Volatile var timeZone: String? = "Africa/Nairobi"
    private var name = "Sara"
    private var image: String? = null
    private var region: String? = null
    private var notifyByTelegram = false
    private var browsers = listOf(
        BrowserSession("laptop", SEEN, "Mozilla/5.0 (Windows NT 10.0; Win64; x64) Chrome/140.0 Safari/537.36 Edg/140.0", "203.0.113.7"),
        BrowserSession("unnamed", SEEN),
    )

    @Synchronized
    fun answer(line: String, body: String): Pair<Int, String>? = when (line) {
        "GET /api/Users/me" -> {
            val account = MizanJson.encodeToString(MyAccount("sara@example.test", "2026-03-02T08:00:00Z", name, image, timeZone, region, notifyByTelegram))
            200 to """{"id":"user-1",${account.drop(1)}"""
        }
        "PUT /api/Users/me" -> {
            val change = MizanJson.decodeFromString<ChangeAccount>(body)
            change.name?.let { name = it }
            change.image?.let { image = it }
            change.timeZoneId?.let { timeZone = it }
            change.priceRegionCode?.let { region = it }
            change.notifyByTelegram?.let { notifyByTelegram = it }
            DONE
        }
        "POST /api/Uploads/image" -> 200 to """{"key":"avatars/1.jpg","url":"${origin()}/avatars/1.jpg"}"""
        "GET /api/Prices/regions" -> 200 to """[
            {"code":"ET-AA","name":"Addis Ababa","currency":"ETB","enabled":true},
            {"code":"KE-30","name":"Nairobi","currency":"KES","enabled":true}]"""
        "GET /api/Ai/usage" -> 200 to """{"today":${allowance(4, 50)},"estimates":${allowance(1, 10)},"planning":${allowance(0, 3)}}"""
        "GET /api/Auth/sessions" -> 200 to MizanJson.encodeToString(browsers)
        "DELETE /api/Auth/sessions/laptop" -> {
            browsers = browsers.filter { it.id != "laptop" }
            DONE
        }
        "POST /api/Auth/change-password" ->
            if ("the old one" in body) DONE else 400 to """{"error":"Current password is incorrect.","errorCode":"validation_error"}"""
        "DELETE /api/Auth/account" -> DONE
        "GET /api/Profile/export" -> 200 to """{"meals":[]}"""
        else -> null
    }

    private fun allowance(used: Int, limit: Int) =
        """{"requestsUsed":$used,"requestLimit":$limit,"tokensUsed":1200,"tokenLimit":200000,"resetsAt":"2026-12-31T21:00:00Z"}"""

    private companion object {
        const val SEEN = "2026-12-30T09:00:00Z"
        val DONE = 204 to ""
    }
}
