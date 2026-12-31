package com.zaftech.mizan.ui.connections

import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.items
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.pluralStringResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.api.ConnectedApp
import com.zaftech.mizan.api.HouseholdAccess
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.api.ScopeGroup
import com.zaftech.mizan.api.SharedHousehold
import com.zaftech.mizan.ui.HairRule
import com.zaftech.mizan.ui.LinkRow
import com.zaftech.mizan.ui.Loaded
import com.zaftech.mizan.ui.LoadedPage
import com.zaftech.mizan.ui.LoadingViewModel
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.Options
import com.zaftech.mizan.ui.PrimaryButton
import com.zaftech.mizan.ui.RemoveDialog
import com.zaftech.mizan.ui.atEdge
import com.zaftech.mizan.ui.dateText
import com.zaftech.mizan.ui.figure
import com.zaftech.mizan.ui.settings.dayOf
import kotlinx.coroutines.async
import kotlinx.coroutines.coroutineScope

data class ConnectedApps(val apps: List<ConnectedApp>, val groups: List<ScopeGroup>, val households: List<SharedHousehold>) {
    fun accessOf(app: ConnectedApp) = Access(
        app,
        groups.filter { it.levelIn(app.scopes) != Level.None },
        // An app that sees all of them can go on with any of them.
        if (app.householdMode == HouseholdAccess.All) households else app.households,
    )
}

class ConnectedAppsViewModel(private val api: MizanApi) : LoadingViewModel<ConnectedApps>() {
    override suspend fun load(): ConnectedApps = coroutineScope {
        val apps = async { api.connectedApps() }
        val groups = async { api.scopeGroups() }
        val households = async { api.households().households.map { SharedHousehold(it.id, it.name) } }
        ConnectedApps(apps.await(), groups.await(), households.await())
    }

    fun disconnect(app: ConnectedApp) = change { api.disconnect(app.id) }
}

@Composable
fun ConnectedAppsScreen(
    state: Loaded<ConnectedApps>,
    model: ConnectedAppsViewModel,
    onEdit: (Access) -> Unit,
    onUsage: () -> Unit,
    onAdd: () -> Unit,
    onBack: () -> Unit,
) {
    var leaving by remember { mutableStateOf<ConnectedApp?>(null) }
    LoadedPage(
        stringResource(R.string.connected_apps),
        state,
        onBack,
        model::refresh,
        bottom = { PrimaryButton(stringResource(R.string.add_an_app), onAdd, Modifier.fillMaxWidth()) },
    ) { page ->
        item("lead") {
            val lead = if (page.apps.isEmpty()) R.string.no_connected_apps else R.string.connected_apps_lead
            MutedText(stringResource(lead), Modifier.padding(bottom = 12.dp))
        }
        items(page.apps, key = ConnectedApp::id) { app ->
            App(app, page.groups, onEdit = { onEdit(page.accessOf(app)) }, onDisconnect = { leaving = app })
        }
        if (page.apps.isNotEmpty()) {
            item("usage") {
                LinkRow(stringResource(R.string.app_usage), stringResource(R.string.app_usage_detail), onUsage)
                HairRule()
            }
        }
    }
    leaving?.let { app ->
        RemoveDialog(
            stringResource(R.string.disconnect_named, app.clientName),
            stringResource(if (app.isFirstParty) R.string.disconnect_own_body else R.string.disconnect_app_body),
            onConfirm = {
                leaving = null
                model.disconnect(app)
            },
            onDismiss = { leaving = null },
            confirm = stringResource(R.string.disconnect),
        )
    }
}

@Composable
private fun App(app: ConnectedApp, groups: List<ScopeGroup>, onEdit: () -> Unit, onDisconnect: () -> Unit) = Column {
    HairRule()
    Row(Modifier.fillMaxWidth().padding(vertical = 8.dp)) {
        Column(Modifier.weight(1f).padding(top = 4.dp)) {
            Text(app.clientName, style = MaterialTheme.typography.labelLarge)
            originOf(app)?.let { MutedText(it) }
            groups.forEach { group -> accessTo(group, app)?.let { MutedText(it) } }
            if (!app.isFirstParty) {
                if (app.householdMode == HouseholdAccess.All) MutedText(stringResource(R.string.every_household))
                if (app.households.isNotEmpty()) MutedText(app.households.joinToString { it.name })
            }
            MutedText(useOf(app), Modifier.padding(top = 4.dp))
        }
        Options(app.clientName, Modifier.atEdge()) { option ->
            if (!app.isFirstParty) option(R.string.edit_access, onEdit)
            option(R.string.disconnect, onDisconnect)
        }
    }
}

@Composable
private fun originOf(app: ConnectedApp): String? = when {
    app.isFirstParty -> stringResource(R.string.app_of_mizan)
    app.verifiedHost != null -> stringResource(R.string.app_checked, app.verifiedHost)
    app.isUnverified -> stringResource(R.string.app_unverified)
    else -> null
}

@Composable
private fun accessTo(group: ScopeGroup, app: ConnectedApp): String? {
    // One of Mizan's own does what the person can do.
    if (app.isFirstParty) return null
    return when (group.levelIn(app.scopes)) {
        Level.None -> null
        Level.Read -> if (group.writeScope == null) group.title else stringResource(R.string.access_reads, group.title)
        Level.Change -> stringResource(R.string.access_changes, group.title)
    }
}

@Composable
private fun useOf(app: ConnectedApp): String {
    val used = app.lastUsedAt ?: return stringResource(R.string.not_used_yet)
    val last = stringResource(R.string.last_used, dateText(dayOf(used), "dMMM"))
    if (app.calls30Days == 0) return last
    return "$last · ${pluralStringResource(R.plurals.calls_this_month, app.calls30Days, figure(app.calls30Days))}"
}
