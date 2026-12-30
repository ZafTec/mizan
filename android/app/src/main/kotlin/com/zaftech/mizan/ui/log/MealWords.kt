package com.zaftech.mizan.ui.log

private val Joined = Regex("""[\d,;]|\b(and|with|plus)\b""", RegexOption.IGNORE_CASE)

/** A meal in the person's own words rather than the name of one food; the web app tells them apart the same way. */
internal fun readsAsSentence(text: String): Boolean {
    val words = text.trim()
    return words.length >= 2 && (Joined.containsMatchIn(words) || words.split(Regex("""\s+""")).size >= 4)
}
