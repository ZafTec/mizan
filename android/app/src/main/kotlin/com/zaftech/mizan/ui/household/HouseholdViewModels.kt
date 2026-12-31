package com.zaftech.mizan.ui.household

import androidx.annotation.StringRes
import com.zaftech.mizan.R
import com.zaftech.mizan.api.ApiException
import com.zaftech.mizan.api.DeleteHousehold
import com.zaftech.mizan.api.Household
import com.zaftech.mizan.api.HouseholdContents
import com.zaftech.mizan.api.HouseholdDeletion
import com.zaftech.mizan.api.HouseholdInvitation
import com.zaftech.mizan.api.HouseholdMember
import com.zaftech.mizan.api.HouseholdRole
import com.zaftech.mizan.api.HouseholdSummary
import com.zaftech.mizan.api.IdempotencyKey
import com.zaftech.mizan.api.InvitationAnswer
import com.zaftech.mizan.api.InviteMember
import com.zaftech.mizan.api.Invited
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.ui.EditViewModel
import com.zaftech.mizan.ui.LoadingViewModel
import com.zaftech.mizan.ui.plans.Missing
import kotlinx.coroutines.async
import kotlinx.coroutines.coroutineScope

data class Households(val all: List<HouseholdSummary>, val invitations: List<HouseholdInvitation>, val active: ActivePage?)

/** The active household as the person sees it. */
data class ActivePage(
    val household: Household,
    val role: HouseholdRole,
    /** The person themself, who leaves instead of being removed. */
    val viewer: String?,
    val invited: List<Invited>,
    val deletion: HouseholdDeletion?,
) {
    val manages get() = role != HouseholdRole.Member
}

class HouseholdViewModel(private val api: MizanApi) : LoadingViewModel<Households>() {
    private val key = IdempotencyKey<String>()

    override suspend fun load(): Households {
        val mine = api.households()
        return Households(mine.households, mine.pendingInvitations, mine.active?.let { page(it) })
    }

    private suspend fun page(active: HouseholdSummary): ActivePage = coroutineScope {
        val manages = active.myRole != HouseholdRole.Member
        val household = async { api.household(active.id) }
        val viewer = async { api.viewer() }
        val invited = async { if (manages) api.invitedTo(active.id) else emptyList() }
        val deletion = async { if (manages) api.householdDeletion(active.id) else null }
        ActivePage(household.await(), active.myRole, viewer.await(), invited.await(), deletion.await())
    }

    fun answer(invitation: HouseholdInvitation, answer: InvitationAnswer) = ask { api.answerInvitation(invitation.id, answer) }

    fun revoke(invited: Invited) = ask { api.answerInvitation(invited.id, InvitationAnswer.Revoke) }

    fun activate(household: HouseholdSummary) = ask { api.setActiveHousehold(household.id) }

    /** The page then shows the new household. */
    fun create(name: String) = ask {
        api.setActiveHousehold(api.createHousehold(name, key.of(name)))
        key.done()
    }

    fun remove(household: Household, member: HouseholdMember) = ask { api.removeMember(household.id, member.userId) }

    fun leave(household: Household) = ask { api.leaveHousehold(household.id) }

    /** Deletes what [seen] says, which the person has read. */
    fun delete(household: Household, seen: HouseholdContents) = ask {
        api.deleteHousehold(household.id, DeleteHousehold(seen.version, deletePlans = true))
    }

    /** Others change a household too: when the API refuses, the page is out of date. */
    private fun ask(task: suspend () -> Unit) = change {
        try {
            task()
        } catch (e: ApiException) {
            reload()
            throw e
        }
    }
}

data class InviteForm(val email: String = "", val role: HouseholdRole = HouseholdRole.Member) {
    val missing: InviteMissing? get() = InviteMissing.Email.takeUnless { '@' in email.trim().trim('@') }
}

enum class InviteMissing(@param:StringRes override val text: Int) : Missing {
    Email(R.string.invite_needs_email),
}

class InviteViewModel(private val api: MizanApi, private val household: String) : EditViewModel<InviteForm>(InviteForm()) {
    private val key = IdempotencyKey<InviteMember>()

    fun send() {
        val form = state.value.form
        if (form.missing != null) return
        val invite = InviteMember(form.email.trim(), form.role)
        save { api.invite(household, invite, key.of(invite)).also { key.done() } }
    }
}
