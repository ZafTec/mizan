package com.zaftech.mizan.ui.chat

import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.selection.toggleable
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Switch
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.Role
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.api.AiConsent
import com.zaftech.mizan.api.MizanApi
import com.zaftech.mizan.ui.HairRule
import com.zaftech.mizan.ui.Loaded
import com.zaftech.mizan.ui.LoadedPage
import com.zaftech.mizan.ui.LoadingViewModel
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.Next
import com.zaftech.mizan.ui.PrimaryButton

/** The four switches that the person sees. */
data class AiChoice(val meals: Boolean = true, val workouts: Boolean = true, val body: Boolean = false, val act: Boolean = true) {
    /** [act] turns every area of writing on or off, but leaves a finer choice alone while it stays as it was. */
    fun over(consent: AiConsent): AiConsent {
        val shared = consent.copy(
            enabled = meals || workouts || body,
            shareNutrition = meals,
            shareTraining = workouts,
            shareBody = body,
        )
        return if (act == consent.acts) {
            shared
        } else {
            shared.copy(allowWrites = act, writeNutrition = act, writeTraining = act, writeBody = act)
        }
    }

    companion object {
        fun of(consent: AiConsent) = AiChoice(
            meals = consent.enabled && consent.shareNutrition,
            workouts = consent.enabled && consent.shareTraining,
            body = consent.enabled && consent.shareBody,
            act = consent.acts,
        )

        private val AiConsent.acts get() = allowWrites && (writeNutrition || writeTraining || writeBody)
    }
}

class PermissionsViewModel(private val api: MizanApi) : LoadingViewModel<AiConsent>() {
    override suspend fun load() = api.consent()

    fun save(choice: AiChoice) = finish(Next.Close) { api.saveConsent(choice.over(api.consent())) }
}

@Composable
fun PermissionsScreen(state: Loaded<AiConsent>, onBack: () -> Unit, onRefresh: () -> Unit, onSave: (AiChoice) -> Unit) {
    var changed by remember { mutableStateOf<AiChoice?>(null) }
    val choice = changed ?: state.value?.let { AiChoice.of(it) }
    LoadedPage(
        stringResource(R.string.permissions),
        state,
        onBack,
        onRefresh,
        bottom = {
            PrimaryButton(
                stringResource(R.string.save_changes),
                { changed?.let(onSave) },
                Modifier.fillMaxWidth(),
                enabled = changed != null && !state.loading,
            )
        },
    ) {
        item("switches") { if (choice != null) PermissionSwitches(choice) { changed = it } }
    }
}

@Composable
fun PermissionSwitches(choice: AiChoice, onChange: (AiChoice) -> Unit) {
    Column {
        Group(stringResource(R.string.it_can_see))
        SwitchRow(R.string.meals_and_plans, R.string.meals_and_plans_detail, choice.meals) { onChange(choice.copy(meals = it)) }
        SwitchRow(R.string.workouts, R.string.workouts_shared_detail, choice.workouts) { onChange(choice.copy(workouts = it)) }
        SwitchRow(R.string.body_measurements, R.string.body_measurements_detail, choice.body) { onChange(choice.copy(body = it)) }
        Group(stringResource(R.string.it_can_do))
        SwitchRow(R.string.act_when_asked, R.string.act_when_asked_detail, choice.act) { onChange(choice.copy(act = it)) }
        HairRule()
        MutedText(stringResource(R.string.everything_off), Modifier.padding(vertical = 12.dp))
    }
}

@Composable
private fun Group(name: String) =
    Text(name, Modifier.padding(top = 16.dp, bottom = 8.dp).semantics { heading() }, style = MaterialTheme.typography.labelLarge)

@Composable
private fun SwitchRow(name: Int, detail: Int, on: Boolean, onChange: (Boolean) -> Unit) {
    Column(Modifier.toggleable(on, role = Role.Switch, onValueChange = onChange)) {
        HairRule()
        Row(
            Modifier.fillMaxWidth().heightIn(min = 48.dp).padding(vertical = 8.dp),
            horizontalArrangement = Arrangement.spacedBy(12.dp),
            verticalAlignment = Alignment.CenterVertically,
        ) {
            Column(Modifier.weight(1f)) {
                Text(stringResource(name))
                MutedText(stringResource(detail))
            }
            Switch(on, onCheckedChange = null)
        }
    }
}
