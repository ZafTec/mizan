package com.zaftech.mizan.api

import kotlinx.serialization.Serializable

@Serializable
data class SocialProfile(
    val userId: String,
    val displayName: String,
    val bio: String? = null,
    val avatarUrl: String? = null,
    val defaultPublishWorkouts: Boolean = false,
    val shareToken: String? = null,
)

/** Replaces all of the profile, so it carries the [avatarUrl] that the app does not show. */
@Serializable
data class SaveSocialProfile(
    val displayName: String,
    val bio: String?,
    val avatarUrl: String?,
    val defaultPublishWorkouts: Boolean,
)

/** One person who follows, or asks to follow, another. [userId] and [displayName] are of the other one. */
@Serializable
data class Follow(val id: String, val userId: String, val displayName: String, val status: String, val createdAt: String) {
    val accepted: Boolean get() = status == "Accepted"
}

@Serializable
data class AskToFollow(val shareToken: String)

@Serializable
data class AnswerFollow(val accept: Boolean)

@Serializable
data class Feed(val items: List<Post>, val totalCount: Int)

@Serializable
data class Post(
    val id: String,
    val userId: String,
    val displayName: String,
    val type: String,
    val caption: String? = null,
    val createdAt: String,
    val workout: SharedWorkout? = null,
    val reactions: List<Reaction> = emptyList(),
    val comments: List<Comment> = emptyList(),
)

@Serializable
data class SharedWorkout(
    val id: String,
    val name: String,
    val durationMinutes: Int? = null,
    val totalVolumeKg: Double = 0.0,
    val exercises: List<SharedExercise> = emptyList(),
)

@Serializable
data class SharedExercise(val name: String, val sets: Int, val topWeightKg: Double, val topReps: Int)

@Serializable
data class Reaction(val userId: String, val emoji: String)

@Serializable
data class React(val emoji: String)

@Serializable
data class Comment(val id: String, val userId: String, val displayName: String, val body: String, val createdAt: String)

@Serializable
data class WriteComment(val body: String)

@Serializable
enum class Reported { FeedItem, FeedComment }

@Serializable
data class ReportContent(val targetType: Reported, val targetId: String, val reason: String)
