package com.zaftech.mizan.ui.social

import androidx.annotation.StringRes
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.RowScope
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyListScope
import androidx.compose.foundation.lazy.items
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.api.Follow
import com.zaftech.mizan.api.SocialProfile
import com.zaftech.mizan.ui.CopyAction
import com.zaftech.mizan.ui.Editing
import com.zaftech.mizan.ui.HairRule
import com.zaftech.mizan.ui.Heading
import com.zaftech.mizan.ui.IconAction
import com.zaftech.mizan.ui.Loaded
import com.zaftech.mizan.ui.LoadedPage
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.Options
import com.zaftech.mizan.ui.PrimaryButton
import com.zaftech.mizan.ui.QuietButton
import com.zaftech.mizan.ui.RemoveDialog
import com.zaftech.mizan.ui.SecondaryButton
import com.zaftech.mizan.ui.SectionHeader
import com.zaftech.mizan.ui.SwitchRow
import com.zaftech.mizan.ui.Words
import com.zaftech.mizan.ui.atEdge
import com.zaftech.mizan.ui.optional
import com.zaftech.mizan.ui.plans.EditPage

private const val LONGEST_NAME = 100
private const val LONGEST_BIO = 200

/** What the page asks before it does it. */
private sealed interface Asking {
    data object NewLink : Asking
    data object Delete : Asking
    data class Remove(val follower: Follow) : Asking
    data class Unfollow(val followed: Follow) : Asking
}

class PeopleActions(
    val onBack: () -> Unit,
    /** With null for someone who has no profile yet. */
    val onEdit: (SocialProfile?) -> Unit,
    val onFollow: () -> Unit,
    val onShare: (address: String) -> Unit,
    /** The address of a private link. */
    val linkOf: (token: String) -> String,
)

/** The person's social profile, who follows them, and whom they follow. */
@Composable
fun PeopleScreen(state: Loaded<People>, model: PeopleViewModel, actions: PeopleActions) {
    var asking by remember { mutableStateOf<Asking?>(null) }
    val page = state.value
    LoadedPage(
        stringResource(R.string.profile_and_followers),
        state,
        actions.onBack,
        model::refresh,
        bottom = page?.let {
            {
                if (it.profile == null) {
                    PrimaryButton(stringResource(R.string.create_social_profile), { actions.onEdit(null) }, Modifier.fillMaxWidth())
                } else {
                    PrimaryButton(stringResource(R.string.follow_someone), actions.onFollow, Modifier.fillMaxWidth())
                }
            }
        },
        trailing = { people ->
            if (people.profile != null) {
                Options(people.profile.displayName) { option ->
                    option(R.string.edit_social_profile) { actions.onEdit(people.profile) }
                    option(R.string.new_private_link) { asking = Asking.NewLink }
                    option(R.string.delete_social_profile) { asking = Asking.Delete }
                }
            }
        },
    ) { people ->
        if (people.profile == null) {
            item("none") { MutedText(stringResource(R.string.no_social_profile), Modifier.padding(vertical = 12.dp)) }
            return@LoadedPage
        }
        requests(people.requests, model::answer)
        profile(people.profile, actions)
        people("follower", R.string.followers, R.string.no_followers, people.followers) { follow ->
            IconAction(
                R.drawable.ic_x,
                stringResource(R.string.remove_named, follow.displayName),
                { asking = Asking.Remove(follow) },
                Modifier.atEdge(),
            )
        }
        people("followed", R.string.following, R.string.follows_nobody, people.following) { follow ->
            IconAction(
                R.drawable.ic_x,
                stringResource(if (follow.accepted) R.string.unfollow_named else R.string.take_back_request_to, follow.displayName),
                { if (follow.accepted) asking = Asking.Unfollow(follow) else model.end(follow) },
                Modifier.atEdge(),
            )
        }
    }
    asking?.let { asked -> Question(asked, model) { asking = null } }
}

private fun LazyListScope.requests(requests: List<Follow>, onAnswer: (Follow, Boolean) -> Unit) =
    items(requests, key = { it.id }) { request ->
        Column(Modifier.padding(bottom = 16.dp)) {
            Text(stringResource(R.string.wants_to_follow, request.displayName), style = MaterialTheme.typography.titleMedium)
            MutedText(whenText(request.createdAt))
            Row(Modifier.padding(top = 8.dp), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                PrimaryButton(stringResource(R.string.accept_plan), { onAnswer(request, true) })
                QuietButton(stringResource(R.string.decline_plan), { onAnswer(request, false) })
            }
        }
    }

private fun LazyListScope.profile(profile: SocialProfile, actions: PeopleActions) {
    item("profile") {
        SectionHeader(profile.displayName)
        profile.bio?.let { Text(it, style = MaterialTheme.typography.bodyLarge) }
        MutedText(stringResource(if (profile.defaultPublishWorkouts) R.string.shares_all_workouts else R.string.shares_chosen_workouts))
    }
    val token = profile.shareToken ?: return
    item("link") {
        val link = actions.linkOf(token)
        Heading(R.string.private_link)
        MutedText(stringResource(R.string.private_link_detail))
        Row(Modifier.padding(top = 8.dp), Arrangement.spacedBy(8.dp), Alignment.CenterVertically) {
            SecondaryButton(stringResource(R.string.share_private_link), { actions.onShare(link) })
            CopyAction(link)
        }
    }
}

private fun LazyListScope.people(
    kind: String,
    @StringRes title: Int,
    @StringRes nobody: Int,
    follows: List<Follow>,
    action: @Composable RowScope.(Follow) -> Unit,
) {
    item(kind) {
        Heading(title)
        if (follows.isEmpty()) MutedText(stringResource(nobody))
    }
    items(follows, key = { it.id }) { follow ->
        HairRule()
        Row(
            Modifier.fillMaxWidth().heightIn(min = 64.dp).padding(vertical = 8.dp),
            horizontalArrangement = Arrangement.spacedBy(12.dp),
            verticalAlignment = Alignment.CenterVertically,
        ) {
            Initial(follow.displayName)
            Column(Modifier.weight(1f)) {
                Text(follow.displayName, style = MaterialTheme.typography.labelLarge)
                if (!follow.accepted) MutedText(stringResource(R.string.waiting_for_answer))
            }
            action(follow)
        }
    }
}

@Composable
private fun Question(asking: Asking, model: PeopleViewModel, onDone: () -> Unit) {
    @Composable
    fun Sure(title: String, @StringRes body: Int, @StringRes confirm: Int, act: () -> Unit) = RemoveDialog(
        title,
        stringResource(body),
        onConfirm = {
            onDone()
            act()
        },
        onDismiss = onDone,
        confirm = stringResource(confirm),
    )
    when (asking) {
        Asking.NewLink -> Sure(stringResource(R.string.new_private_link_title), R.string.new_private_link_body, R.string.new_private_link_confirm, model::newLink)
        Asking.Delete -> Sure(stringResource(R.string.delete_social_profile_title), R.string.delete_social_profile_body, R.string.delete, model::deleteProfile)
        is Asking.Remove -> Sure(
            stringResource(R.string.remove_follower_title, asking.follower.displayName),
            R.string.remove_follower_body,
            R.string.remove,
        ) { model.end(asking.follower) }
        is Asking.Unfollow -> Sure(
            stringResource(R.string.unfollow_title, asking.followed.displayName),
            R.string.unfollow_body,
            R.string.unfollow,
        ) { model.end(asking.followed) }
    }
}

@Composable
fun EditProfileScreen(state: Editing<ProfileForm>, model: EditProfileViewModel, new: Boolean, onBack: () -> Unit) = EditPage(
    stringResource(if (new) R.string.create_social_profile else R.string.edit_social_profile),
    state,
    state.form.missing,
    stringResource(R.string.save),
    onBack,
    model::save,
) {
    Words(
        state.form.name,
        { text -> model.change { it.copy(name = text.take(LONGEST_NAME)) } },
        stringResource(R.string.name),
        singleLine = true,
        hint = stringResource(R.string.social_name_hint),
    )
    Words(
        state.form.bio,
        { text -> model.change { it.copy(bio = text.take(LONGEST_BIO)) } },
        optional(R.string.about_you),
        Modifier.padding(top = 12.dp, bottom = 16.dp),
    )
    SwitchRow(stringResource(R.string.share_every_workout), stringResource(R.string.share_every_workout_detail), state.form.sharesAll) { on ->
        model.change { it.copy(sharesAll = on) }
    }
}

@Composable
fun FollowScreen(state: Editing<FollowForm>, model: FollowViewModel, onBack: () -> Unit) = EditPage(
    stringResource(R.string.follow_someone),
    state,
    state.form.missing,
    stringResource(R.string.ask_to_follow),
    onBack,
    model::ask,
    busy = stringResource(R.string.sending),
) {
    Words(
        state.form.link,
        { text -> model.change { it.copy(link = text) } },
        stringResource(R.string.private_link),
        hint = stringResource(R.string.follow_link_hint),
    )
}
