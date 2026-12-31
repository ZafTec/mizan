package com.zaftech.mizan.ui.connections

import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.padding
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.api.HouseholdAccess
import com.zaftech.mizan.api.ScopeGroup
import com.zaftech.mizan.ui.Choices
import com.zaftech.mizan.ui.Editing
import com.zaftech.mizan.ui.HairRule
import com.zaftech.mizan.ui.Heading
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.SwitchRow
import com.zaftech.mizan.ui.plans.EditPage

@Composable
fun EditAccessScreen(access: Access, state: Editing<AccessForm>, model: EditAccessViewModel, onBack: () -> Unit) {
    val form = state.form
    val held = access.app.householdMode
    EditPage(stringResource(R.string.edit_access), state, form.missing, stringResource(R.string.save), onBack, model::save) {
        MutedText(stringResource(R.string.edit_access_lead, access.app.clientName), Modifier.padding(bottom = 8.dp))
        access.groups.forEach { group ->
            Area(group, group.levelIn(access.app.scopes), form.levels.getValue(group.group)) { level ->
                model.change { it.copy(levels = it.levels + (group.group to level)) }
            }
        }
        if (held != HouseholdAccess.None) {
            Heading(R.string.households)
            Choices(HouseholdAccess.entries.filter { it <= held }, form.mode, { stringResource(it.text) }, { mode ->
                model.change { it.copy(mode = mode) }
            })
            if (form.mode == HouseholdAccess.Selected) {
                access.households.forEach { home ->
                    SwitchRow(home.name, "", home.id in form.households, { on ->
                        model.change { it.copy(households = if (on) it.households + home.id else it.households - home.id) }
                    })
                }
            }
        }
    }
}

@Composable
private fun Area(group: ScopeGroup, held: Level, level: Level, onChange: (Level) -> Unit) = Column {
    HairRule()
    Text(group.title, Modifier.padding(top = 12.dp), style = MaterialTheme.typography.labelLarge)
    MutedText(group.description)
    Choices(Level.entries.filter { it <= held }, level, { stringResource(group.nameOf(it)) }, onChange, Modifier.padding(vertical = 4.dp))
}

private fun ScopeGroup.nameOf(level: Level): Int = when (level) {
    Level.None -> R.string.no_access
    Level.Read -> if (writeScope == null) R.string.access_allowed else R.string.read_access
    Level.Change -> R.string.change_access
}

internal val HouseholdAccess.text
    get() = when (this) {
        HouseholdAccess.None -> R.string.households_none
        HouseholdAccess.Selected -> R.string.households_selected
        HouseholdAccess.All -> R.string.households_all
    }
