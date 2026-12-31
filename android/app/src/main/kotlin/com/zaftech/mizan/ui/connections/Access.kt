package com.zaftech.mizan.ui.connections

import androidx.annotation.StringRes
import com.zaftech.mizan.R
import com.zaftech.mizan.api.ChangeAccess
import com.zaftech.mizan.api.ConnectedApp
import com.zaftech.mizan.api.HouseholdAccess
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.api.ScopeGroup
import com.zaftech.mizan.api.SharedHousehold
import com.zaftech.mizan.ui.EditViewModel
import com.zaftech.mizan.ui.plans.Missing
import kotlinx.serialization.Serializable

/** What an app may do in one area, from least to most: change includes read. */
enum class Level { None, Read, Change }

fun ScopeGroup.levelIn(scopes: List<String>): Level = when {
    writeScope != null && writeScope in scopes -> Level.Change
    readScope in scopes -> Level.Read
    else -> Level.None
}

private fun ScopeGroup.scopesOf(level: Level): List<String> = when (level) {
    Level.None -> emptyList()
    Level.Read -> listOf(readScope)
    Level.Change -> listOfNotNull(readScope, writeScope)
}

/** An app whose access the person edits: the areas it holds, and the households it could go on seeing. */
@Serializable
data class Access(val app: ConnectedApp, val groups: List<ScopeGroup>, val households: List<SharedHousehold>)

data class AccessForm(val levels: Map<String, Level>, val mode: HouseholdAccess, val households: Set<String>) {
    val missing: AccessMissing? get() = AccessMissing.One.takeIf { levels.values.all { it == Level.None } }

    companion object {
        fun of(access: Access) = AccessForm(
            access.groups.associate { it.group to it.levelIn(access.app.scopes) },
            access.app.householdMode,
            access.app.households.mapTo(mutableSetOf(), SharedHousehold::id),
        )
    }
}

enum class AccessMissing(@param:StringRes override val text: Int) : Missing {
    One(R.string.keep_one_access),
}

/** Takes access away. The API refuses to add any: for that the app asks the person again. */
class EditAccessViewModel(private val api: MizanApi, private val access: Access) : EditViewModel<AccessForm>(AccessForm.of(access)) {
    fun save() {
        val form = state.value.form
        if (form.missing != null) return
        val scopes = access.groups.flatMap { it.scopesOf(form.levels.getValue(it.group)) }
        val households = if (form.mode == HouseholdAccess.Selected) form.households.toList() else emptyList()
        save {
            api.changeAccess(access.app.id, ChangeAccess(scopes, form.mode, households))
            access.app.id
        }
    }
}
