package com.zaftech.mizan.ui.social

import androidx.annotation.StringRes
import com.zaftech.mizan.R
import com.zaftech.mizan.api.ApiException
import com.zaftech.mizan.api.Comment
import com.zaftech.mizan.api.Feed
import com.zaftech.mizan.api.Follow
import com.zaftech.mizan.api.IdempotencyKey
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.api.Post
import com.zaftech.mizan.api.ReportContent
import com.zaftech.mizan.api.Reported
import com.zaftech.mizan.api.SaveSocialProfile
import com.zaftech.mizan.api.SocialProfile
import com.zaftech.mizan.ui.EditViewModel
import com.zaftech.mizan.ui.LoadingViewModel
import com.zaftech.mizan.ui.Next
import com.zaftech.mizan.ui.plans.Missing
import kotlinx.coroutines.async
import kotlinx.coroutines.awaitAll
import kotlinx.coroutines.coroutineScope
import kotlinx.coroutines.flow.MutableStateFlow
import kotlinx.coroutines.flow.StateFlow
import kotlinx.coroutines.flow.asStateFlow
import kotlinx.coroutines.flow.update

/** What the posts of a page can be asked to do. */
abstract class PostsViewModel<T>(protected val api: MizanApi) : LoadingViewModel<T>() {
    private val _reported = MutableStateFlow(false)

    /** Whether the person has just reported something. */
    val reported: StateFlow<Boolean> = _reported.asStateFlow()
    private val reportKey = IdempotencyKey<ReportContent>()

    /** Puts [emoji] on the post, or takes away the person's own. */
    fun react(post: Post, emoji: String, viewer: String) = ask {
        if (post.reactions.any { it.userId == viewer && it.emoji == emoji }) {
            api.takeReactionBack(post.id, emoji)
        } else {
            api.react(post.id, emoji)
        }
    }

    abstract fun delete(post: Post)

    fun report(type: Reported, id: String, reason: String) = ask {
        val report = ReportContent(type, id, reason)
        api.report(report, reportKey.of(report))
        reportKey.done()
        _reported.value = true
    }

    /** Others delete their posts and stop sharing: when the API refuses, the page is out of date. */
    protected fun ask(task: suspend () -> Unit) = change {
        _reported.value = false
        try {
            task()
        } catch (e: ApiException) {
            reload()
            throw e
        }
    }
}

data class Circle(
    /** Null for someone who has not joined. */
    val profile: SocialProfile?,
    val posts: List<Post> = emptyList(),
    val hasOlder: Boolean = false,
    val requests: Int = 0,
)

class CircleViewModel(api: MizanApi) : PostsViewModel<Circle>(api) {
    private var pages = 1

    override suspend fun load(): Circle = coroutineScope {
        val profile = api.socialProfile() ?: return@coroutineScope Circle(null)
        val requests = async { api.followers().count { !it.accepted } }
        val read = (1..pages).map { async { api.feed(it) } }.awaitAll()
        val posts = read.flatMap(Feed::items).distinctBy(Post::id)
        Circle(profile, posts, posts.size < read.last().totalCount, requests.await())
    }

    fun older() = change { pages++ }

    override fun delete(post: Post) = ask { api.deletePost(post.id) }
}

/** [post] is null when it is gone, or its author no longer shares with the person. */
data class PostPage(val post: Post?, val viewer: String)

class PostViewModel(api: MizanApi, private val id: String) : PostsViewModel<PostPage>(api) {
    private val _draft = MutableStateFlow("")
    val draft: StateFlow<String> = _draft.asStateFlow()
    private val key = IdempotencyKey<String>()

    override suspend fun load(): PostPage = coroutineScope {
        val profile = async { api.socialProfile() }
        PostPage(find(), profile.await()?.userId.orEmpty())
    }

    /** The API has no single post, only the feed that holds it. */
    private suspend fun find(): Post? {
        var seen = 0
        var page = 1
        while (true) {
            val feed = api.feed(page++)
            feed.items.firstOrNull { it.id == id }?.let { return it }
            seen += feed.items.size
            if (feed.items.isEmpty() || seen >= feed.totalCount) return null
        }
    }

    fun write(text: String) = _draft.update { text.take(LONGEST_COMMENT) }

    /** The words stay in the field until Mizan has them. */
    fun send() {
        val text = _draft.value.trim()
        if (text.isEmpty()) return
        ask {
            api.comment(id, text, key.of(text))
            key.done()
            _draft.update { if (it.trim() == text) "" else it }
        }
    }

    fun delete(comment: Comment) = ask { api.deleteComment(comment.id) }

    override fun delete(post: Post) = finish(Next.Close) { api.deletePost(post.id) }

    private companion object {
        const val LONGEST_COMMENT = 500
    }
}

data class People(
    val profile: SocialProfile?,
    val requests: List<Follow> = emptyList(),
    val followers: List<Follow> = emptyList(),
    val following: List<Follow> = emptyList(),
)

class PeopleViewModel(private val api: MizanApi) : LoadingViewModel<People>() {
    override suspend fun load(): People = coroutineScope {
        val incoming = async { api.followers() }
        val following = async { api.following() }
        val (followers, requests) = incoming.await().partition(Follow::accepted)
        People(api.socialProfile(), requests, followers, following.await())
    }

    fun answer(request: Follow, accept: Boolean) = ask { api.answerFollow(request.id, accept) }

    fun end(follow: Follow) = ask { api.endFollow(follow.id) }

    fun newLink() = ask { api.newShareLink() }

    fun deleteProfile() = ask { api.deleteSocialProfile() }

    /** Both sides can end it: when the API refuses, the page is out of date. */
    private fun ask(task: suspend () -> Unit) = change {
        try {
            task()
        } catch (e: ApiException) {
            reload()
            throw e
        }
    }
}

data class ProfileForm(val name: String = "", val bio: String = "", val sharesAll: Boolean = false) {
    val missing: SocialMissing? get() = SocialMissing.Name.takeIf { name.isBlank() }
}

data class FollowForm(val link: String = "") {
    /** The secret of a private link, or of what somebody copied of it. */
    val token: String? get() = LINK.find(link)?.groupValues?.get(1) ?: link.trim().takeIf(TOKEN::matches)
    val missing: SocialMissing? get() = SocialMissing.Link.takeIf { token == null }

    private companion object {
        val LINK = Regex("[?&]t=([\\w-]+)")
        val TOKEN = Regex("[\\w-]{16,}")
    }
}

enum class SocialMissing(@param:StringRes override val text: Int) : Missing {
    Name(R.string.social_needs_name),
    Link(R.string.follow_needs_link),
}

class EditProfileViewModel(private val api: MizanApi, private val profile: SocialProfile?) : EditViewModel<ProfileForm>(
    profile?.let { ProfileForm(it.displayName, it.bio.orEmpty(), it.defaultPublishWorkouts) } ?: ProfileForm(),
) {
    fun save() {
        val form = state.value.form
        if (form.missing != null) return
        save {
            api.saveSocialProfile(
                SaveSocialProfile(form.name.trim(), form.bio.trim().ifEmpty { null }, profile?.avatarUrl, form.sharesAll),
            )
            form.name
        }
    }
}

class FollowViewModel(private val api: MizanApi) : EditViewModel<FollowForm>(FollowForm()) {
    fun ask() {
        val token = state.value.form.token ?: return
        save {
            api.askToFollow(token)
            token
        }
    }
}
