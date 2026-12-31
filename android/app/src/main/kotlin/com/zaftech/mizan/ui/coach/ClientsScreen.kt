package com.zaftech.mizan.ui.coach

import androidx.annotation.StringRes
import androidx.compose.foundation.clickable
import androidx.compose.foundation.layout.Arrangement
import androidx.compose.foundation.layout.Column
import androidx.compose.foundation.layout.PaddingValues
import androidx.compose.foundation.layout.Row
import androidx.compose.foundation.layout.fillMaxSize
import androidx.compose.foundation.layout.fillMaxWidth
import androidx.compose.foundation.layout.heightIn
import androidx.compose.foundation.layout.imePadding
import androidx.compose.foundation.layout.padding
import androidx.compose.foundation.lazy.LazyColumn
import androidx.compose.foundation.lazy.LazyListScope
import androidx.compose.foundation.lazy.items
import androidx.compose.foundation.lazy.itemsIndexed
import androidx.compose.foundation.lazy.rememberLazyListState
import androidx.compose.material3.MaterialTheme
import androidx.compose.material3.Text
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.setValue
import androidx.compose.ui.Alignment
import androidx.compose.ui.Modifier
import androidx.compose.ui.res.stringResource
import androidx.compose.ui.semantics.LiveRegionMode
import androidx.compose.ui.semantics.heading
import androidx.compose.ui.semantics.liveRegion
import androidx.compose.ui.semantics.semantics
import androidx.compose.ui.unit.dp
import com.zaftech.mizan.R
import com.zaftech.mizan.api.Client
import com.zaftech.mizan.api.ClientFoodLog
import com.zaftech.mizan.api.Totals
import com.zaftech.mizan.api.Workout
import com.zaftech.mizan.ui.BarPage
import com.zaftech.mizan.ui.Bubble
import com.zaftech.mizan.ui.ErrorNote
import com.zaftech.mizan.ui.HairRule
import com.zaftech.mizan.ui.IconAction
import com.zaftech.mizan.ui.LinkRow
import com.zaftech.mizan.ui.Loaded
import com.zaftech.mizan.ui.LoadedPage
import com.zaftech.mizan.ui.LoadingRows
import com.zaftech.mizan.ui.MessageField
import com.zaftech.mizan.ui.MutedText
import com.zaftech.mizan.ui.PrimaryButton
import com.zaftech.mizan.ui.QuietButton
import com.zaftech.mizan.ui.ScreenPadding
import com.zaftech.mizan.ui.SecondaryButton
import com.zaftech.mizan.ui.SectionHeader
import com.zaftech.mizan.ui.Tabs
import com.zaftech.mizan.ui.atEdge
import com.zaftech.mizan.ui.chat.AnswerActions
import com.zaftech.mizan.ui.chat.ReplyText
import com.zaftech.mizan.ui.chat.ReportDialog
import com.zaftech.mizan.ui.dateText
import com.zaftech.mizan.ui.dayName
import com.zaftech.mizan.ui.figure
import com.zaftech.mizan.ui.measured
import com.zaftech.mizan.ui.pageWidth
import com.zaftech.mizan.ui.settings.dayOf
import com.zaftech.mizan.ui.today.macros
import com.zaftech.mizan.ui.workouts.ExerciseLine
import com.zaftech.mizan.ui.workouts.setsDoneText
import com.zaftech.mizan.ui.workouts.shortDate
import com.zaftech.mizan.ui.workouts.summaryText
import com.zaftech.mizan.ui.workouts.workoutName
import java.time.LocalDate

/** The people whom the person coaches, and who asked to be. */
@Composable
fun ClientsScreen(state: Loaded<ClientList>, model: ClientsViewModel, onClient: (Client) -> Unit, onBack: () -> Unit) =
    LoadedPage(stringResource(R.string.your_clients), state, onBack, model::refresh) { page ->
        items(page.requests, key = { it.relationshipId }) { request ->
            Column(Modifier.padding(bottom = 16.dp)) {
                Text(stringResource(R.string.wants_coaching, request.name), style = MaterialTheme.typography.titleMedium)
                MutedText(stringResource(R.string.asked_on, dateText(dayOf(request.requestedAt), "dMMM")))
                Row(Modifier.padding(top = 8.dp), horizontalArrangement = Arrangement.spacedBy(8.dp)) {
                    PrimaryButton(stringResource(R.string.accept_plan), { model.answer(request, true) }, enabled = !state.changing)
                    QuietButton(stringResource(R.string.decline_plan), { model.answer(request, false) }, enabled = !state.changing)
                }
            }
        }
        if (page.clients.isEmpty()) item("none") { MutedText(stringResource(R.string.no_clients), Modifier.padding(vertical = 12.dp)) }
        items(page.clients, key = { it.relationshipId }) { client -> LinkRow(client.name, sharesText(client), { onClient(client) }) }
    }

@Composable
private fun sharesText(client: Client): String = when {
    client.canViewNutrition && client.canViewWorkouts -> stringResource(R.string.shares_food_and_workouts)
    client.canViewNutrition -> stringResource(R.string.shares_food)
    client.canViewWorkouts -> stringResource(R.string.shares_workouts)
    else -> stringResource(R.string.shares_nothing)
}

private enum class ClientTab(@get:StringRes val title: Int) {
    Food(R.string.food),
    Workouts(R.string.workouts),
}

class ClientActions(
    val onBack: () -> Unit,
    val onMessages: (Client) -> Unit,
    val onAsk: (Client) -> Unit,
    val onDraft: (Client) -> Unit,
)

/** What a client shares, and what the person can do for them. [food] is asked for only when they share it. */
@Composable
fun ClientScreen(state: Loaded<ClientPage>, model: ClientViewModel, food: @Composable (Client) -> Pair<ClientDay, ClientFoodViewModel>, actions: ClientActions) {
    val client = state.value?.client
    val shared = listOfNotNull(
        ClientTab.Food.takeIf { client?.canViewNutrition == true },
        ClientTab.Workouts.takeIf { client?.canViewWorkouts == true },
    )
    var picked by rememberSaveable { mutableStateOf(ClientTab.Food) }
    var opened by rememberSaveable { mutableStateOf<String?>(null) }
    val tab = picked.takeIf { it in shared } ?: shared.firstOrNull()
    val day = if (client != null && tab == ClientTab.Food) food(client) else null
    LoadedPage(
        client?.name ?: stringResource(R.string.client),
        state,
        actions.onBack,
        {
            model.refresh()
            day?.second?.refresh()
        },
        bottom = client?.takeIf { it.canPlanMeals }?.let {
            { PrimaryButton(stringResource(R.string.draft_client_plan), { actions.onDraft(it) }, Modifier.fillMaxWidth()) }
        },
        trailing = {
            if (it.client != null) {
                IconAction(R.drawable.ic_sparkles, stringResource(R.string.ask_about_client, it.client.name), { actions.onAsk(it.client) })
                if (it.client.canMessage) {
                    IconAction(R.drawable.ic_message_circle, stringResource(R.string.messages), { actions.onMessages(it.client) })
                }
            }
        },
        tabs = { if (tab != null && shared.size > 1) Tabs(shared, tab, { stringResource(it.title) }, { picked = it }) },
    ) { page ->
        when {
            page.client == null -> item("gone") { MutedText(stringResource(R.string.not_your_client), Modifier.padding(vertical = 12.dp)) }
            day != null -> food(day.first, day.second)
            page.workouts != null -> workouts(page, model, state.loading, opened) { id -> opened = id.takeIf { it != opened } }
            else -> item("nothing") { MutedText(stringResource(R.string.client_shares_nothing), Modifier.padding(vertical = 12.dp)) }
        }
    }
}

private fun LazyListScope.food(day: ClientDay, model: ClientFoodViewModel) {
    item("day") {
        Row(Modifier.fillMaxWidth(), verticalAlignment = Alignment.CenterVertically) {
            Text(dayName(day.date, LocalDate.now()), Modifier.weight(1f).semantics { heading() }, style = MaterialTheme.typography.titleLarge)
            IconAction(R.drawable.ic_chevron_left, stringResource(R.string.previous_day), { model.move(-1) })
            IconAction(R.drawable.ic_chevron_right, stringResource(R.string.next_day), { model.move(1) }, Modifier.atEdge())
        }
        day.error?.let { ErrorNote(it, onRetry = model::refresh) }
        if (day.food == null && day.error == null) LoadingRows()
    }
    val food = day.food ?: return
    if (food.foodLogs.isEmpty()) {
        item("empty") { MutedText(stringResource(R.string.nothing_logged), Modifier.padding(vertical = 12.dp)) }
        return
    }
    item("totals") {
        val totals = food.summary
        Column(Modifier.padding(top = 4.dp, bottom = 16.dp).semantics(mergeDescendants = true) {}) {
            Text(stringResource(R.string.kcal, figure(totals.totalCalories)), style = MaterialTheme.typography.headlineLarge)
            MutedText(macros(Totals(totals.totalCalories, totals.totalProtein, totals.totalCarbs, totals.totalFat)))
        }
    }
    items(food.foodLogs, key = { it.id }) { Eaten(it) }
}

@Composable
private fun Eaten(log: ClientFoodLog) {
    HairRule()
    Row(
        Modifier.fillMaxWidth().heightIn(min = 48.dp).padding(vertical = 8.dp).semantics(mergeDescendants = true) {},
        horizontalArrangement = Arrangement.spacedBy(12.dp),
        verticalAlignment = Alignment.CenterVertically,
    ) {
        Column(Modifier.weight(1f)) {
            Text(log.foodName, style = MaterialTheme.typography.labelLarge)
            val amount = when (log.servingUnit) {
                "serving" -> stringResource(if (log.servingSize == 1.0) R.string.one_serving else R.string.n_servings, measured(log.servingSize))
                else -> listOfNotNull(measured(log.servingSize), log.servingUnit?.ifBlank { null }).joinToString(" ")
            }
            MutedText("$amount · ${macros(Totals(log.calories, log.protein, log.carbs, log.fat))}")
        }
        Text(figure(log.calories), style = MaterialTheme.typography.labelLarge)
    }
}

private fun LazyListScope.workouts(page: ClientPage, model: ClientViewModel, busy: Boolean, opened: String?, onOpen: (String) -> Unit) {
    val workouts = page.workouts?.items.orEmpty()
    if (workouts.isEmpty()) item("rest") { MutedText(stringResource(R.string.no_workouts), Modifier.padding(vertical = 12.dp)) }
    items(workouts, key = { it.id }) { WorkoutDone(it, it.id == opened) { onOpen(it.id) } }
    if (page.hasOlder) {
        item("older") {
            SecondaryButton(stringResource(R.string.older_workouts), model::olderWorkouts, Modifier.fillMaxWidth().padding(top = 16.dp), !busy)
        }
    }
}

/** A tap shows what they did in it. */
@Composable
private fun WorkoutDone(workout: Workout, open: Boolean, onOpen: () -> Unit) = Column {
    LinkRow(workoutName(workout.name), summaryText(workout), onOpen, trailing = shortDate(workout.day), opens = false)
    if (open) {
        Column(Modifier.padding(start = 16.dp, bottom = 12.dp)) {
            workout.exercises.forEach { ExerciseLine(it.exerciseName, setsDoneText(it), it.notes, it.supersetWithNext) }
        }
    }
}

/** Questions to the assistant about a client. It reads what they share with it, and changes nothing. */
@Composable
fun AskClientScreen(name: String, state: AskClientState, model: AskClientViewModel, onBack: () -> Unit) {
    ReportDialog(model.reports)
    val list = rememberLazyListState()
    // The question that waits comes into view, and later the start of its answer.
    LaunchedEffect(state.turns.size, state.asked) {
        if (state.turns.isNotEmpty() || state.asked != null) list.animateScrollToItem(state.turns.size + if (state.asked != null) 1 else 0)
    }
    BarPage(
        name,
        onBack,
        Modifier.imePadding(),
        bottom = {
            state.error?.let { ErrorNote(it) }
            MessageField(state.draft, model::write, stringResource(R.string.ask_client_hint), state.canAsk, model::ask)
        },
    ) { insets ->
        LazyColumn(
            Modifier.fillMaxSize().padding(insets).pageWidth(),
            list,
            contentPadding = PaddingValues(horizontal = ScreenPadding, vertical = 12.dp),
            verticalArrangement = Arrangement.spacedBy(16.dp),
        ) {
            item("about") { MutedText(stringResource(R.string.ask_client_lead, name)) }
            itemsIndexed(state.turns) { _, turn ->
                Column(verticalArrangement = Arrangement.spacedBy(12.dp)) {
                    Bubble(turn.question)
                    ReplyText(turn.reply.content)
                    MutedText(sawText(turn.saw))
                    AnswerActions(turn.reply, model.reports)
                }
            }
            state.asked?.let { question ->
                item("asked") {
                    Column(verticalArrangement = Arrangement.spacedBy(12.dp)) {
                        Bubble(question)
                        MutedText(stringResource(R.string.assistant_writing), Modifier.semantics { liveRegion = LiveRegionMode.Polite })
                    }
                }
            }
        }
    }
}

@Composable
private fun sawText(saw: List<String>): String {
    if (saw.isEmpty()) return stringResource(R.string.saw_nothing)
    val names = saw.map {
        when (it) {
            "nutrition" -> stringResource(R.string.saw_food)
            "training" -> stringResource(R.string.saw_workouts)
            "body" -> stringResource(R.string.saw_body)
            else -> it
        }
    }
    return stringResource(R.string.saw, names.joinToString())
}
