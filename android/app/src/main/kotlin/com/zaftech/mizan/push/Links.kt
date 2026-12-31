package com.zaftech.mizan.push

import okhttp3.HttpUrl.Companion.toHttpUrl

/** What a notification is about: a page of the app, or of the website when the app has none for it. */
sealed interface Place {
    data object Today : Place
    data object LogMeal : Place
    data object Goal : Place
    data object Achievements : Place
    data class Badge(val slug: String) : Place
    data object Workouts : Place
    data object Measurements : Place
    data object Household : Place
    data object Subscription : Place
    data object Coach : Place
    data object Clients : Place

    /** [client] is their id or the name in the address. */
    data class Client(val client: String) : Place

    /** The conversation with [person]: their id or the name in the address. */
    data class Messages(val person: String) : Place
    data object Circle : Place
    data object People : Place
    data class Plan(val slug: String, val day: String?) : Place
    data class Food(val slug: String) : Place
    data class Recipe(val slug: String) : Place
    data class Website(val address: String) : Place
}

/**
 * Null for no link, and for an address outside Mizan: other apps can start the activity too, so such an
 * address is never opened.
 */
fun placeOf(link: String?, publicOrigin: String): Place? {
    if (link == null) return null
    val home = publicOrigin.toHttpUrl()
    val page = home.resolve(link) ?: return null
    if (page.scheme != home.scheme || page.host != home.host || page.port != home.port) return null
    val path = page.pathSegments.filter { it.isNotEmpty() }
    val slug = path.getOrNull(1)?.takeIf { path.size == 2 && it !in FORMS && SLUG.matches(it) }
    return when (path.firstOrNull()) {
        null -> Place.Today
        "meal-plan" -> slug?.let { Place.Plan(it, page.queryParameter("day")) }
        "ingredients" -> slug?.let(Place::Food)
        "recipes" -> slug?.let(Place::Recipe)
        "achievements" -> page.queryParameter("badge")?.takeIf { path.size == 1 && SLUG.matches(it) }?.let(Place::Badge)
            ?: PAGES[path.joinToString("/")]
        "messaging" -> page.queryParameter("with")?.takeIf { path.size == 1 && SLUG.matches(it) }?.let(Place::Messages)
        "trainer" -> client(path) ?: PAGES[path.joinToString("/")]
        else -> PAGES[path.joinToString("/")]
    } ?: Place.Website(page.toString())
}

/** A client's own page, and that of a plan for them, which starts from it. */
private fun client(path: List<String>): Place? =
    path.getOrNull(2)?.takeIf { path[1] == "clients" && SLUG.matches(it) && (path.size == 3 || path.drop(3) == listOf("plan")) }?.let(Place::Client)

private val PAGES = mapOf(
    "today" to Place.Today,
    "meals/add" to Place.LogMeal,
    "goal" to Place.Goal,
    "achievements" to Place.Achievements,
    "workouts" to Place.Workouts,
    "body-measurements" to Place.Measurements,
    "profile/household" to Place.Household,
    "billing" to Place.Subscription,
    "trainers/my-trainer" to Place.Coach,
    "trainer" to Place.Clients,
    "social" to Place.Circle,
    "social/profile" to Place.People,
)

/** Pages of the website next to those of a plan, a food and a recipe. */
private val FORMS = setOf("new", "add", "favorites", "shopping-list")
private val SLUG = Regex("[\\p{L}\\p{N}-]+")
