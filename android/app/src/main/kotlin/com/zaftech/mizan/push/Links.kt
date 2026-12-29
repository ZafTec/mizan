package com.zaftech.mizan.push

import okhttp3.HttpUrl.Companion.toHttpUrl

/**
 * The web page a notification is about, or null when the app itself is the place for it. Other apps can
 * start the activity too, so an address outside Mizan is never opened.
 */
fun webPageFor(link: String?, publicOrigin: String): String? {
    if (link == null) return null
    val home = publicOrigin.toHttpUrl()
    val page = home.resolve(link) ?: return null
    val isMizan = page.scheme == home.scheme && page.host == home.host && page.port == home.port
    return page.toString().takeIf { isMizan && page.encodedPath !in IN_THE_APP }
}

private val IN_THE_APP = setOf("/", "/today", "/meals/add")
