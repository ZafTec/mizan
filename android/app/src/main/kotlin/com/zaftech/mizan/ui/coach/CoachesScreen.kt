package com.zaftech.mizan.ui.coach

import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.text.KeyboardOptions
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.OutlinedTextField
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.pluralStringResource
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.contentDescription
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.text.input.ImeAction
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.api.CoachOnMizan
import com.zaftech.mizan.ui.HairRule
import com.zaftech.mizan.ui.Loaded
import com.zaftech.mizan.ui.LoadedPage
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.SecondaryButton

/** The coaches a person can ask. */
@Composable
fun CoachesScreen(state: Loaded<Coaches>, model: CoachesViewModel, onBack: () -> Unit) {
    var query by rememberSaveable { mutableStateOf("") }
    LoadedPage(stringResource(R.string.find_coach), state, onBack, model::refresh) { page ->
        item("search") {
            OutlinedTextField(
                query,
                { query = it },
                Modifier.fillMaxWidth(),
                label = { Text(stringResource(R.string.search_by_name)) },
                singleLine = true,
                keyboardOptions = KeyboardOptions(imeAction = ImeAction.Search),
            )
            MutedText(stringResource(R.string.find_coach_detail), Modifier.padding(vertical = 12.dp))
        }
        val found = page.all.filter { it.name.orEmpty().contains(query.trim(), ignoreCase = true) }
        if (found.isEmpty()) {
            item("none") { MutedText(stringResource(if (page.all.isEmpty()) R.string.no_coaches else R.string.no_coach_found)) }
        }
        items(found, key = { it.id }) { coach ->
            CoachRow(coach) {
                when (coach.id) {
                    page.coaching.coach?.trainerId -> MutedText(stringResource(R.string.coaches_you))
                    in page.coaching.requests.map { it.trainerId } -> MutedText(stringResource(R.string.asked))
                    else -> {
                        val ask = stringResource(R.string.ask_to_coach, coach.name.orEmpty())
                        SecondaryButton(
                            stringResource(R.string.ask),
                            { model.ask(coach) },
                            Modifier.semantics { contentDescription = ask },
                            enabled = !state.loading,
                        )
                    }
                }
            }
        }
    }
}

@Composable
private fun CoachRow(coach: CoachOnMizan, trailing: @Composable () -> Unit) = Column {
    HairRule()
    Row(Modifier.fillMaxWidth().heightIn(min = 64.dp).padding(vertical = 8.dp), verticalAlignment = Alignment.CenterVertically) {
        Column(Modifier.weight(1f)) {
            Text(coach.name ?: stringResource(R.string.coach), style = MaterialTheme.typography.labelLarge)
            MutedText(pluralStringResource(R.plurals.clients, coach.clientCount, coach.clientCount))
        }
        trailing()
    }
}
