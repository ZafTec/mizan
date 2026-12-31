package com.zaftech.mizan

import com.zaftech.mizan.api.AnswerFollow
import com.zaftech.mizan.api.AskToFollow
import com.zaftech.mizan.api.Comment
import com.zaftech.mizan.api.Feed
import com.zaftech.mizan.api.Follow
import com.zaftech.mizan.api.MizanJson
import com.zaftech.mizan.api.Post
import com.zaftech.mizan.api.React
import com.zaftech.mizan.api.Reaction
import com.zaftech.mizan.api.SaveSocialProfile
import com.zaftech.mizan.api.SharedExercise
import com.zaftech.mizan.api.SharedWorkout
import com.zaftech.mizan.api.SocialProfile
import com.zaftech.mizan.api.WriteComment
import kotlinx.serialization.encodeToString
import okhttp3.HttpUrl

/** The social pages in the API. The person has no profile until a story gives them one. */
class FakeSocial {
    private var profile: SocialProfile? = null
    private var links = 0
    private var followers = emptyList<Follow>()
    private var following = emptyList<Follow>()
    private var posts = emptyList<Post>()
    private val commented = mutableSetOf<String>()

    /** While true, a comment arrives but its answer does not. */
    @Volatile var losesAnswers = false

    /** The person follows Hana, who shared a workout; Abel asks to follow the person. */
    @Synchronized
    fun joined() {
        profile = SocialProfile("user-1", "Sam", avatarUrl = "/me.png", shareToken = token())
        following = listOf(Follow("to-hana", "hana", "Hana", "Accepted", ASKED))
        followers = listOf(Follow("from-abel", "abel", "Abel", "Pending", ASKED))
        val legs = SharedWorkout("w1", "Leg day", 45, 2400.0, listOf(SharedExercise("Squat", 3, 80.0, 8)))
        posts = listOf(
            Post("mine", "user-1", "Sam", "WorkoutCompleted", createdAt = ASKED, workout = legs.copy(id = "w2", name = "Push day")),
            Post(
                "hers", "hana", "Hana", "WorkoutCompleted", "New best", ASKED, legs,
                listOf(Reaction("abel", "🔥")), listOf(Comment("c1", "abel", "Abel", "Strong", ASKED)),
            ),
        )
    }

    /** Older posts of Hana, enough for a second page. */
    @Synchronized
    fun older(count: Int) {
        posts = posts + (1..count).map { Post("old-$it", "hana", "Hana", "WorkoutCompleted", "Old post $it", ASKED) }
    }

    private fun token() = "0123456789abcdef%02d".format(++links)

    @Synchronized
    fun answer(method: String, url: HttpUrl, body: String, key: String?): Pair<Int, String>? {
        val path = url.encodedPath.removePrefix("/api/Social/").takeIf { it != url.encodedPath }?.split('/') ?: return null
        return when ("$method ${path.first()}") {
            "GET profile" -> profile?.let { 200 to MizanJson.encodeToString(it) } ?: (404 to "{}")
            "POST profile" -> if (path.size > 1) newLink() else save(MizanJson.decodeFromString(body))
            "DELETE profile" -> {
                profile = null
                followers = emptyList()
                following = emptyList()
                posts = emptyList()
                204 to ""
            }
            "GET follows" -> 200 to MizanJson.encodeToString(if (url.queryParameter("direction") == "in") followers else following)
            "POST follows" -> if (path.size > 1) respond(path[1], MizanJson.decodeFromString(body)) else follow(MizanJson.decodeFromString(body))
            "DELETE follows" -> {
                followers = followers.filter { it.id != path[1] }
                following = following.filter { it.id != path[1] }
                204 to ""
            }
            "GET feed" -> {
                val size = url.queryParameter("pageSize")!!.toInt()
                val page = posts.drop((url.queryParameter("page")!!.toInt() - 1) * size).take(size)
                200 to MizanJson.encodeToString(Feed(page, posts.size))
            }
            "DELETE feed" -> {
                if (path.size > 2) change(path[1]) { post -> post.copy(reactions = post.reactions - Reaction("user-1", url.queryParameter("emoji")!!)) }
                else posts = posts.filter { it.id != path[1] }
                204 to ""
            }
            "POST feed" -> if (path.size > 2) say(path[1], path[2], body, key) else 200 to "{\"id\":\"post\"}"
            "DELETE comments" -> {
                posts = posts.map { post -> post.copy(comments = post.comments.filter { it.id != path[1] }) }
                204 to ""
            }
            "POST reports" -> 200 to "{\"id\":\"report\"}"
            else -> null
        }
    }

    private fun save(sent: SaveSocialProfile): Pair<Int, String> {
        profile = SocialProfile(
            "user-1", sent.displayName, sent.bio, sent.avatarUrl, sent.defaultPublishWorkouts, profile?.shareToken ?: token(),
        )
        return 204 to ""
    }

    private fun newLink(): Pair<Int, String> {
        profile = profile?.copy(shareToken = token())
        return 200 to "{\"shareToken\":\"${profile?.shareToken}\"}"
    }

    private fun respond(id: String, answer: AnswerFollow): Pair<Int, String> {
        followers = followers.mapNotNull { if (it.id != id) it else if (answer.accept) it.copy(status = "Accepted") else null }
        return 204 to ""
    }

    private fun follow(asked: AskToFollow): Pair<Int, String> {
        if (asked.shareToken != LIYA) return 404 to "{\"error\":\"Social profile not found\",\"errorCode\":\"not_found\"}"
        following = following + Follow("to-liya", "liya", "Liya", "Pending", ASKED)
        return 200 to "{\"id\":\"to-liya\"}"
    }

    private fun say(post: String, what: String, body: String, key: String?): Pair<Int, String> {
        if (what == "reactions") {
            change(post) { it.copy(reactions = it.reactions + Reaction("user-1", MizanJson.decodeFromString<React>(body).emoji)) }
        } else if (commented.add(key.orEmpty())) {
            val text = MizanJson.decodeFromString<WriteComment>(body).body
            change(post) { it.copy(comments = it.comments + Comment("c-${commented.size}-new", "user-1", "Sam", text, ASKED)) }
        }
        return 200 to "{\"id\":\"said\"}"
    }

    private fun change(id: String, edit: (Post) -> Post) {
        posts = posts.map { if (it.id == id) edit(it) else it }
    }

    companion object {
        const val LIYA = "fedcba9876543210fedcba9876543210"
        private const val ASKED = "2026-01-05T09:00:00Z"
    }
}
