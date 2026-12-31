package com.zaftech.mizan

import com.zaftech.mizan.api.ActiveHousehold
import com.zaftech.mizan.api.AnswerInvitation
import com.zaftech.mizan.api.DeleteHousehold
import com.zaftech.mizan.api.Household
import com.zaftech.mizan.api.HouseholdContents
import com.zaftech.mizan.api.HouseholdDeletion
import com.zaftech.mizan.api.HouseholdInvitation
import com.zaftech.mizan.api.HouseholdMember
import com.zaftech.mizan.api.HouseholdRole
import com.zaftech.mizan.api.HouseholdSummary
import com.zaftech.mizan.api.InvitationAnswer
import com.zaftech.mizan.api.InviteMember
import com.zaftech.mizan.api.Invited
import com.zaftech.mizan.api.MizanJson
import com.zaftech.mizan.api.MyHouseholds
import com.zaftech.mizan.api.NewHousehold

/** The households of the API, of which the person has none until a story gives them one. */
class FakeHouseholds {
    private val homes = linkedMapOf<String, Household>()
    private var invitations = emptyList<HouseholdInvitation>()
    private var invited = emptyList<Invited>()
    private var active: String? = null
    private var plans = 0

    /** The person runs it, with one other in it. */
    @Synchronized
    fun home() {
        homes["home"] = Household("home", "Home", listOf(ME, HouseholdMember("user-2", "Abel", "abel@example.test")))
        active = active ?: "home"
    }

    /** Someone else's, where the person is a member. */
    @Synchronized
    fun parents() {
        homes["parents"] = PARENTS
    }

    @Synchronized
    fun invitation() {
        invitations = listOf(HouseholdInvitation("to-parents", PARENTS.name, HouseholdRole.Member, "Hana", LATER))
    }

    /** Another phone of theirs adds a plan to the household. */
    @Synchronized
    fun addPlan() {
        plans++
    }

    @Synchronized
    fun answer(line: String, body: String): Pair<Int, String>? {
        val path = line.substringAfter(" /api/Households", "").takeIf { it.isNotEmpty() || line.endsWith(" /api/Households") } ?: return null
        val parts = path.split('/').filter { it.isNotEmpty() }
        return when (val asked = "${line.substringBefore(' ')} ${parts.drop(1).joinToString("/")}".trim()) {
            "POST" -> {
                homes["new"] = Household("new", MizanJson.decodeFromString<NewHousehold>(body).name, listOf(ME))
                201 to "\"new\""
            }
            "GET" -> if (parts[0] == "mine") mine() else 200 to MizanJson.encodeToString(homes.getValue(parts[0]))
            "PUT" -> {
                active = MizanJson.decodeFromString<ActiveHousehold>(body).householdId
                DONE
            }
            "GET invitations" -> 200 to MizanJson.encodeToString(invited)
            "POST invitations" -> invite(MizanJson.decodeFromString(body))
            "POST leave" -> {
                homes.remove(parts[0])
                DONE
            }
            "GET deletion" -> deletion(homes.getValue(parts[0]))
            "DELETE" -> delete(parts[0], MizanJson.decodeFromString(body))
            else -> when {
                asked.endsWith("/respond") -> respond(parts[1], MizanJson.decodeFromString<AnswerInvitation>(body).action)
                asked.startsWith("DELETE members/") -> {
                    homes.computeIfPresent(parts[0]) { _, home -> home.copy(members = home.members.filter { it.userId != parts[2] }) }
                    DONE
                }
                else -> null
            }
        }
    }

    private fun mine(): Pair<Int, String> {
        val current = active?.takeIf { it in homes } ?: homes.keys.firstOrNull()
        val summaries = homes.values.map { HouseholdSummary(it.id, it.name, roleIn(it), it.id == current) }
        return 200 to MizanJson.encodeToString(MyHouseholds(summaries.sortedByDescending { it.isActive }, invitations))
    }

    private fun roleIn(home: Household) = home.members.first { it.userId == ME.userId }.role

    private fun invite(member: InviteMember): Pair<Int, String> {
        if (member.email != "liya@example.test") return refused("No registered user with that email. They must sign up first.")
        invited = listOf(Invited("to-liya", member.email, "Liya", member.role, LATER))
        return 200 to """{"success":true,"invitationId":"to-liya"}"""
    }

    private fun respond(id: String, answer: InvitationAnswer): Pair<Int, String> {
        if (answer == InvitationAnswer.Revoke) invited = invited.filter { it.id != id }
        if (answer == InvitationAnswer.Accept) homes["parents"] = PARENTS
        invitations = invitations.filter { it.id != id }
        return DONE
    }

    private fun contents() = HouseholdContents(mealPlanCount = plans, version = "v$plans")

    private fun deletion(home: Household): Pair<Int, String> = 200 to MizanJson.encodeToString(
        if (home.members.size == 1) HouseholdDeletion("Ready", preview = contents())
        else HouseholdDeletion("HasOtherMembers", "Remove the 1 other member before deleting this household.", contents()),
    )

    private fun delete(id: String, seen: DeleteHousehold): Pair<Int, String> {
        if (seen.version != contents().version) {
            val stale = HouseholdDeletion("Stale", "This household changed after you opened the confirmation. Review it again.", contents())
            return 409 to MizanJson.encodeToString(stale)
        }
        homes.remove(id)
        return 200 to MizanJson.encodeToString(HouseholdDeletion("Deleted"))
    }

    /** These refusals have no code and call their reason a message. */
    private fun refused(why: String) = 400 to """{"success":false,"message":"$why"}"""

    private companion object {
        const val LATER = "2099-01-15T12:00:00Z"
        val DONE = 200 to """{"success":true}"""
        val ME = HouseholdMember("user-1", "Sara", "sara@example.test", HouseholdRole.Admin)
        val PARENTS = Household(
            "parents", "Parents", listOf(HouseholdMember("user-3", "Hana", "hana@example.test", HouseholdRole.Owner), ME.copy(role = HouseholdRole.Member)),
        )
    }
}
