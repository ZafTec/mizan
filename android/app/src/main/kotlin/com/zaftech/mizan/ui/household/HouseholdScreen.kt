package com.zaftech.mizan.ui.household

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.RowScope
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyListScope
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material3.AlertDialog
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.material3.TextButton
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.pluralStringResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.text.input.KeyboardType
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.api.HouseholdContents
import com.zaftech.mizan.api.HouseholdDeletion
import com.zaftech.mizan.api.HouseholdInvitation
import com.zaftech.mizan.api.HouseholdMember
import com.zaftech.mizan.api.HouseholdRole
import com.zaftech.mizan.api.InvitationAnswer
import com.zaftech.mizan.api.Invited
import com.zaftech.mizan.ui.Choices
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
import com.zaftech.mizan.ui.SectionHeader
import com.zaftech.mizan.ui.Words
import com.zaftech.mizan.ui.atEdge
import com.zaftech.mizan.ui.dateText
import com.zaftech.mizan.ui.plans.EditPage
import com.zaftech.mizan.ui.settings.dayOf
import com.zaftech.mizan.ui.shopping.NameDialog

private const val LONGEST_EMAIL = 255

/** What the page asks before it does it. */
private sealed interface Asking {
    data object Name : Asking
    data object Leave : Asking
    data object Delete : Asking
    data class Remove(val member: HouseholdMember) : Asking
    data class Revoke(val invited: Invited) : Asking
}

@Composable
fun HouseholdScreen(state: Loaded<Households>, model: HouseholdViewModel, onInvite: (String) -> Unit, onBack: () -> Unit) {
    var asking by remember { mutableStateOf<Asking?>(null) }
    val page = state.value
    val active = page?.active
    LoadedPage(
        stringResource(R.string.household),
        state,
        onBack,
        model::refresh,
        bottom = when {
            page == null -> null
            active == null -> {
                { PrimaryButton(stringResource(R.string.create_household), { asking = Asking.Name }, Modifier.fillMaxWidth()) }
            }
            active.manages -> {
                { PrimaryButton(stringResource(R.string.invite_someone), { onInvite(active.household.id) }, Modifier.fillMaxWidth()) }
            }
            else -> null
        },
        trailing = { if (it.active != null) HouseholdOptions(it.active) { asked -> asking = asked } },
    ) { shown ->
        invitations(shown.invitations, model::answer)
        if (shown.all.size > 1) {
            item("active") {
                Choices(shown.all, shown.all.firstOrNull { it.id == shown.active?.household?.id }, { it.name }, model::activate)
                MutedText(stringResource(R.string.active_household_detail), Modifier.padding(top = 4.dp, bottom = 8.dp))
            }
        }
        if (shown.active == null) {
            item("none") { MutedText(stringResource(R.string.no_household), Modifier.padding(vertical = 12.dp)) }
        } else {
            household(shown.active) { asking = it }
        }
    }
    asking?.let { asked -> Question(asked, active, model) { asking = null } }
}

@Composable
private fun HouseholdOptions(active: ActivePage, onAsk: (Asking) -> Unit) = Options(active.household.name) { option ->
    option(R.string.new_household) { onAsk(Asking.Name) }
    // Someone who is alone in it deletes it instead.
    if (active.household.members.size > 1) option(R.string.leave_household) { onAsk(Asking.Leave) }
    if (active.deletion?.preview != null) option(R.string.delete_household) { onAsk(Asking.Delete) }
}

private fun LazyListScope.invitations(invitations: List<HouseholdInvitation>, onAnswer: (HouseholdInvitation, InvitationAnswer) -> Unit) =
    items(invitations, key = { it.id }) { invitation ->
        Column(Modifier.padding(bottom = 16.dp)) {
            Text(stringResource(R.string.join_household, invitation.householdName), style = MaterialTheme.typography.titleMedium)
            MutedText(stringResource(R.string.invited_by, invitation.invitedByName, roleName(invitation.role)))
            MutedText(stringResource(R.string.invitation_ends, dateText(dayOf(invitation.expiresAt), "dMMM")))
            Row(Modifier.padding(top = 8.dp), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                PrimaryButton(stringResource(R.string.join), { onAnswer(invitation, InvitationAnswer.Accept) })
                QuietButton(stringResource(R.string.decline_plan), { onAnswer(invitation, InvitationAnswer.Decline) })
            }
        }
    }

private fun LazyListScope.household(page: ActivePage, onAsk: (Asking) -> Unit) {
    val members = page.household.members
    item("name") {
        SectionHeader(page.household.name)
        MutedText(pluralStringResource(R.plurals.members, members.size, members.size), Modifier.padding(bottom = 8.dp))
    }
    items(members, key = { it.userId }) { member ->
        val name = member.name ?: member.email.orEmpty()
        val yours = member.userId == page.viewer
        Person(
            if (yours) stringResource(R.string.name_you, name) else name,
            listOfNotNull(roleName(member.role), member.email.takeIf { it != name }).joinToString(" · "),
        ) {
            if (page.manages && !yours && member.role != HouseholdRole.Owner) {
                IconAction(R.drawable.ic_trash, stringResource(R.string.remove_named, name), { onAsk(Asking.Remove(member)) }, Modifier.atEdge())
            }
        }
    }
    if (page.invited.isEmpty()) return
    item("invited") { Heading(R.string.invited) }
    items(page.invited, key = { it.id }) { invited ->
        Person(
            invited.invitedName ?: invited.invitedEmail,
            listOf(roleName(invited.role), stringResource(R.string.invitation_ends, dateText(dayOf(invited.expiresAt), "dMMM"))).joinToString(" · "),
        ) {
            IconAction(
                R.drawable.ic_x,
                stringResource(R.string.revoke_invitation_to, invited.invitedName ?: invited.invitedEmail),
                { onAsk(Asking.Revoke(invited)) },
                Modifier.atEdge(),
            )
        }
    }
}

@Composable
private fun Person(name: String, detail: String, trailing: @Composable RowScope.() -> Unit) = Column {
    HairRule()
    Row(
        Modifier.fillMaxWidth().heightIn(min = 64.dp).padding(vertical = 8.dp),
        horizontalArrangement = Arrangement.spacedBy(12.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Column(Modifier.weight(1f)) {
            Text(name, style = MaterialTheme.typography.labelLarge)
            MutedText(detail)
        }
        trailing()
    }
}

@Composable
private fun Question(asking: Asking, active: ActivePage?, model: HouseholdViewModel, onDone: () -> Unit) {
    if (asking == Asking.Name) {
        return NameDialog("", stringResource(R.string.new_household), stringResource(R.string.create_household), onDone) { name ->
            onDone()
            model.create(name)
        }
    }
    val household = active?.household ?: return
    @Composable
    fun Sure(title: String, body: Int, confirm: Int, act: () -> Unit) = RemoveDialog(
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
        Asking.Name -> Unit
        Asking.Leave -> Sure(stringResource(R.string.leave_named, household.name), R.string.leave_household_body, R.string.leave) { model.leave(household) }
        is Asking.Remove -> Sure(
            stringResource(R.string.remove_from, asking.member.run { name ?: email.orEmpty() }, household.name),
            R.string.remove_member_body,
            R.string.remove,
        ) { model.remove(household, asking.member) }
        is Asking.Revoke -> Sure(
            stringResource(R.string.revoke_named, asking.invited.run { invitedName ?: invitedEmail }),
            R.string.revoke_invitation_body,
            R.string.revoke,
        ) { model.revoke(asking.invited) }
        Asking.Delete -> active.deletion?.let { DeleteQuestion(household.name, it, onDone) { seen -> model.delete(household, seen) } }
    }
}

@Composable
private fun DeleteQuestion(name: String, deletion: HouseholdDeletion, onDone: () -> Unit, onDelete: (HouseholdContents) -> Unit) {
    val contents = deletion.preview ?: return
    // Only a household with others in it comes with a reason why not.
    val refused = deletion.message
    AlertDialog(
        onDismissRequest = onDone,
        title = { Text(stringResource(R.string.delete_named, name), style = MaterialTheme.typography.titleLarge) },
        text = {
            Column(verticalArrangement = Arrangement.spacedBy(8.dp)) {
                if (refused != null) return@Column Text(refused)
                Text(stringResource(R.string.delete_household_body))
                listOf(
                    R.plurals.deleted_lists to contents.shoppingListCount,
                    R.plurals.deleted_plans to contents.mealPlanCount,
                    R.plurals.deleted_invitations to contents.pendingInvitationCount,
                ).filter { (_, count) -> count > 0 }.forEach { (what, count) -> Text(pluralStringResource(what, count, count)) }
            }
        },
        confirmButton = {
            if (refused == null) {
                TextButton({
                    onDone()
                    onDelete(contents)
                }) { Text(stringResource(R.string.delete), color = MaterialTheme.colorScheme.error) }
            }
        },
        dismissButton = { TextButton(onDone) { Text(stringResource(if (refused == null) R.string.cancel else R.string.close)) } },
    )
}

@Composable
fun InviteScreen(state: Editing<InviteForm>, model: InviteViewModel, onBack: () -> Unit) = EditPage(
    stringResource(R.string.invite_someone),
    state,
    state.form.missing,
    stringResource(R.string.send_invitation),
    onBack,
    model::send,
    busy = stringResource(R.string.sending),
) {
    Words(
        state.form.email,
        { text -> model.change { it.copy(email = text.take(LONGEST_EMAIL)) } },
        stringResource(R.string.email),
        singleLine = true,
        hint = stringResource(R.string.invite_email_hint),
        keyboard = KeyboardOptions(keyboardType = KeyboardType.Email),
    )
    Choices(
        listOf(HouseholdRole.Member, HouseholdRole.Admin),
        state.form.role,
        { roleName(it) },
        { role -> model.change { it.copy(role = role) } },
        Modifier.padding(top = 16.dp),
    )
    MutedText(
        stringResource(if (state.form.role == HouseholdRole.Admin) R.string.role_admin_detail else R.string.role_member_detail),
        Modifier.padding(top = 4.dp),
    )
}

@Composable
private fun roleName(role: HouseholdRole): String = stringResource(
    when (role) {
        HouseholdRole.Owner -> R.string.role_owner
        HouseholdRole.Admin -> R.string.role_admin
        HouseholdRole.Member -> R.string.role_member
    },
)
