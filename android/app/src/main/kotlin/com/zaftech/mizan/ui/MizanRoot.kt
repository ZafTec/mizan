package com.zaftech.mizan.ui

import androidx.compose.material3.Surface
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.ui.Modifier
import androidx.lifecycle.compose.LifecycleResumeEffect
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import androidx.lifecycle.viewmodel.compose.viewModel
import androidx.lifecycle.viewmodel.navigation3.rememberViewModelStoreNavEntryDecorator
import androidx.navigation3.runtime.NavKey
import androidx.navigation3.runtime.entryProvider
import androidx.navigation3.runtime.rememberNavBackStack
import androidx.navigation3.runtime.rememberSaveableStateHolderNavEntryDecorator
import androidx.navigation3.ui.NavDisplay
import com.zaftech.mizan.Services
import com.zaftech.mizan.auth.GooglePicker
import com.zaftech.mizan.auth.Session
import com.zaftech.mizan.ui.body.LogMeasurementScreen
import com.zaftech.mizan.ui.body.LogMeasurementViewModel
import com.zaftech.mizan.ui.body.MeasurementsScreen
import com.zaftech.mizan.ui.body.MeasurementsViewModel
import com.zaftech.mizan.ui.log.LogActions
import com.zaftech.mizan.ui.log.LogScreen
import com.zaftech.mizan.ui.log.LogViewModel
import com.zaftech.mizan.ui.log.mealTypeAt
import com.zaftech.mizan.ui.signin.SignInScreen
import com.zaftech.mizan.ui.signin.SignInViewModel
import com.zaftech.mizan.ui.theme.MizanTheme
import com.zaftech.mizan.ui.today.Notices
import com.zaftech.mizan.ui.today.TodayScreen
import com.zaftech.mizan.ui.today.TodayViewModel
import kotlinx.serialization.Serializable
import java.time.LocalDate
import java.time.LocalTime
import java.util.UUID

private const val PRIVACY_POLICY = "https://zaftech.co/privacy"

/** [visit] differs for every sign-in, so one person never meets the screen state of another. */
@Serializable
private data class TodayKey(val visit: String) : NavKey

@Serializable
private data class LogKey(val visit: String, val date: String, val mealType: String) : NavKey

@Serializable
private data class MeasurementsKey(val visit: String) : NavKey

@Serializable
private data class LogMeasurementKey(val visit: String, val date: String) : NavKey

@Composable
fun MizanRoot(
    services: Services,
    signIn: SignInViewModel,
    google: GooglePicker,
    openBrowser: (String) -> Boolean,
    notices: Notices = Notices(),
) {
    val openPage: (String) -> Unit = { val _ = openBrowser(it) }
    val session by services.auth.session.collectAsStateWithLifecycle()
    MizanTheme {
        Surface(Modifier) {
            when (session) {
                Session.Loading -> Unit
                Session.SignedOut -> {
                    val state by signIn.state.collectAsStateWithLifecycle()
                    SignInScreen(
                        state,
                        onGoogle = { signIn.signInWithGoogle(google) },
                        onEmail = { signIn.signIn(openBrowser) },
                        onPrivacy = { openPage(PRIVACY_POLICY) },
                    )
                }
                Session.SignedIn -> SignedIn(services, openPage, notices)
            }
        }
    }
}

@Composable
private fun SignedIn(services: Services, openPage: (String) -> Unit, notices: Notices) {
    val visit = rememberSaveable { UUID.randomUUID().toString() }
    val backStack = rememberNavBackStack(TodayKey(visit))
    // A second tap during the transition must not open or close a screen twice.
    val open = { from: NavKey, to: NavKey -> if (backStack.lastOrNull() == from) backStack.add(to) }
    val close = { key: NavKey -> if (backStack.lastOrNull() == key) backStack.removeLastOrNull() }

    NavDisplay(
        backStack = backStack,
        onBack = { backStack.removeLastOrNull() },
        entryDecorators = listOf(
            rememberSaveableStateHolderNavEntryDecorator(),
            rememberViewModelStoreNavEntryDecorator(),
        ),
        entryProvider = entryProvider {
            entry<TodayKey> { key ->
                val model = viewModel { TodayViewModel(services.api) }
                val state by model.state.collectAsStateWithLifecycle()
                // Covers opening the app, coming back to it, and returning from the log screen.
                LifecycleResumeEffect(model) {
                    model.refresh()
                    onPauseOrDispose { }
                }
                TodayScreen(
                    state,
                    notices,
                    onMove = model::move,
                    onRefresh = model::refresh,
                    onLog = { meal ->
                        open(key, LogKey(visit, state.date.toString(), meal ?: mealTypeAt(LocalTime.now().hour)))
                    },
                    onAddWater = model::addWater,
                    onRemove = model::remove,
                    onAddMeasurement = { open(key, LogMeasurementKey(visit, state.date.toString())) },
                    onMeasurements = { open(key, MeasurementsKey(visit)) },
                    onPrivacy = { openPage(PRIVACY_POLICY) },
                    onDeleteAccount = { openPage(services.deleteAccountPage) },
                    onSignOut = { services.signOut() },
                )
            }
            entry<LogKey> { key ->
                val model = viewModel { LogViewModel(services.api, LocalDate.parse(key.date), key.mealType) }
                val state by model.state.collectAsStateWithLifecycle()
                val actions = remember(model) {
                    LogActions(
                        onBack = { close(key) },
                        onMealType = model::setMealType,
                        onSearch = model::search,
                        onRetry = model::retry,
                        onFood = model::choose,
                        onRecipe = model::choose,
                        onSuggestion = model::choose,
                        onAmount = model::setAmount,
                        onClearChoice = model::clearChoice,
                        onSave = model::save,
                    )
                }
                LaunchedEffect(state.saved) { if (state.saved) close(key) }
                LogScreen(state, actions)
            }
            entry<MeasurementsKey> { key ->
                val model = viewModel { MeasurementsViewModel(services.api) }
                val state by model.state.collectAsStateWithLifecycle()
                LifecycleResumeEffect(model) {
                    model.refresh()
                    onPauseOrDispose { }
                }
                MeasurementsScreen(
                    state,
                    onBack = { close(key) },
                    onAdd = { open(key, LogMeasurementKey(visit, LocalDate.now().toString())) },
                    onRefresh = model::refresh,
                    onOlder = model::older,
                    onRemove = model::remove,
                )
            }
            entry<LogMeasurementKey> { key ->
                val model = viewModel { LogMeasurementViewModel(services.api, LocalDate.parse(key.date)) }
                val state by model.state.collectAsStateWithLifecycle()
                LaunchedEffect(state.saved) { if (state.saved) close(key) }
                LogMeasurementScreen(state, onBack = { close(key) }, model::setAmount, model::setNotes, model::save)
            }
        },
    )
}
