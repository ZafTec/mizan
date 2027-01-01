package com.zaftech.mizan.ui

import android.content.Context
import android.content.Intent
import android.os.Build
import android.provider.Settings
import androidx.compose.material3.Surface
import androidx.compose.runtime.Composable
import androidx.compose.runtime.LaunchedEffect
import androidx.compose.runtime.getValue
import androidx.compose.runtime.mutableIntStateOf
import androidx.compose.runtime.mutableStateOf
import androidx.compose.runtime.remember
import androidx.compose.runtime.saveable.rememberSaveable
import androidx.compose.runtime.saveable.rememberSaveableStateHolder
import androidx.compose.runtime.setValue
import androidx.compose.ui.Modifier
import androidx.compose.ui.platform.LocalContext
import androidx.compose.ui.res.stringResource
import androidx.core.net.toUri
import androidx.lifecycle.compose.LifecycleResumeEffect
import androidx.lifecycle.compose.collectAsStateWithLifecycle
import androidx.lifecycle.createSavedStateHandle
import androidx.lifecycle.viewmodel.compose.viewModel
import androidx.lifecycle.viewmodel.navigation3.rememberViewModelStoreNavEntryDecorator
import androidx.navigation3.runtime.NavKey
import androidx.navigation3.runtime.entryProvider
import androidx.navigation3.runtime.rememberNavBackStack
import androidx.navigation3.runtime.rememberSaveableStateHolderNavEntryDecorator
import androidx.navigation3.ui.NavDisplay
import com.zaftech.mizan.Alarms
import com.zaftech.mizan.Documents
import com.zaftech.mizan.Photos
import com.zaftech.mizan.R
import com.zaftech.mizan.Services
import com.zaftech.mizan.api.Achievement
import com.zaftech.mizan.api.Food
import com.zaftech.mizan.api.FoodPrice
import com.zaftech.mizan.api.MealPlan
import com.zaftech.mizan.api.Recipe
import com.zaftech.mizan.api.RecipeDetails
import com.zaftech.mizan.api.Reminder
import com.zaftech.mizan.api.ShoppingItem
import com.zaftech.mizan.api.SocialProfile
import com.zaftech.mizan.api.Suggestion
import com.zaftech.mizan.auth.GooglePicker
import com.zaftech.mizan.auth.Session
import com.zaftech.mizan.cooking.CookAlert
import com.zaftech.mizan.push.Place
import com.zaftech.mizan.ui.achievements.AchievementsScreen
import com.zaftech.mizan.ui.achievements.AchievementsViewModel
import com.zaftech.mizan.ui.achievements.BadgeScreen
import com.zaftech.mizan.ui.achievements.BadgeViewModel
import com.zaftech.mizan.ui.achievements.FoldScreen
import com.zaftech.mizan.ui.achievements.FoldViewModel
import com.zaftech.mizan.ui.achievements.HabitsScreen
import com.zaftech.mizan.ui.achievements.HabitsViewModel
import com.zaftech.mizan.ui.body.LogMeasurementScreen
import com.zaftech.mizan.ui.body.LogMeasurementViewModel
import com.zaftech.mizan.ui.body.MeasurementsScreen
import com.zaftech.mizan.ui.body.MeasurementsViewModel
import com.zaftech.mizan.ui.chat.ChatScreen
import com.zaftech.mizan.ui.chat.ChatViewModel
import com.zaftech.mizan.ui.chat.ChatsActions
import com.zaftech.mizan.ui.chat.ChatsScreen
import com.zaftech.mizan.ui.chat.ChatsViewModel
import com.zaftech.mizan.ui.chat.Opening
import com.zaftech.mizan.ui.chat.PermissionsScreen
import com.zaftech.mizan.ui.chat.PermissionsViewModel
import com.zaftech.mizan.ui.coach.AskClientScreen
import com.zaftech.mizan.ui.coach.AskClientViewModel
import com.zaftech.mizan.ui.coach.ClientActions
import com.zaftech.mizan.ui.coach.ClientFoodViewModel
import com.zaftech.mizan.ui.coach.ClientScreen
import com.zaftech.mizan.ui.coach.ClientViewModel
import com.zaftech.mizan.ui.coach.ClientsScreen
import com.zaftech.mizan.ui.coach.ClientsViewModel
import com.zaftech.mizan.ui.coach.CoachScreen
import com.zaftech.mizan.ui.coach.CoachViewModel
import com.zaftech.mizan.ui.coach.CoachesScreen
import com.zaftech.mizan.ui.coach.CoachesViewModel
import com.zaftech.mizan.ui.coach.Correspondent
import com.zaftech.mizan.ui.coach.CorrespondentViewModel
import com.zaftech.mizan.ui.coach.MessagesScreen
import com.zaftech.mizan.ui.coach.MessagesViewModel
import com.zaftech.mizan.ui.connections.Access
import com.zaftech.mizan.ui.connections.AddAppScreen
import com.zaftech.mizan.ui.connections.AppUsageScreen
import com.zaftech.mizan.ui.connections.AppUsageViewModel
import com.zaftech.mizan.ui.connections.ConnectedAppsScreen
import com.zaftech.mizan.ui.connections.ConnectedAppsViewModel
import com.zaftech.mizan.ui.connections.EditAccessScreen
import com.zaftech.mizan.ui.connections.EditAccessViewModel
import com.zaftech.mizan.ui.connections.TelegramScreen
import com.zaftech.mizan.ui.connections.TelegramViewModel
import com.zaftech.mizan.ui.foods.EditFoodScreen
import com.zaftech.mizan.ui.foods.EditFoodViewModel
import com.zaftech.mizan.ui.foods.FoodScreen
import com.zaftech.mizan.ui.foods.FoodViewModel
import com.zaftech.mizan.ui.foods.FoodsScreen
import com.zaftech.mizan.ui.foods.FoodsViewModel
import com.zaftech.mizan.ui.foods.ReportPriceScreen
import com.zaftech.mizan.ui.foods.ReportPriceViewModel
import com.zaftech.mizan.ui.goal.GoalScreen
import com.zaftech.mizan.ui.goal.GoalViewModel
import com.zaftech.mizan.ui.history.HistoryScreen
import com.zaftech.mizan.ui.history.HistoryViewModel
import com.zaftech.mizan.ui.history.TrendsScreen
import com.zaftech.mizan.ui.history.TrendsViewModel
import com.zaftech.mizan.ui.household.HouseholdScreen
import com.zaftech.mizan.ui.household.HouseholdViewModel
import com.zaftech.mizan.ui.household.InviteScreen
import com.zaftech.mizan.ui.household.InviteViewModel
import com.zaftech.mizan.ui.ideas.IdeasScreen
import com.zaftech.mizan.ui.ideas.IdeasViewModel
import com.zaftech.mizan.ui.log.EstimateActions
import com.zaftech.mizan.ui.log.EstimateScreen
import com.zaftech.mizan.ui.log.EstimateViewModel
import com.zaftech.mizan.ui.log.LogActions
import com.zaftech.mizan.ui.log.LogScreen
import com.zaftech.mizan.ui.log.LogViewModel
import com.zaftech.mizan.ui.log.MealSource
import com.zaftech.mizan.ui.log.mealTypeAt
import com.zaftech.mizan.ui.more.MorePage
import com.zaftech.mizan.ui.more.MoreScreen
import com.zaftech.mizan.ui.more.MoreViewModel
import com.zaftech.mizan.ui.notices.About
import com.zaftech.mizan.ui.notices.CookingSession
import com.zaftech.mizan.ui.notices.EditReminderScreen
import com.zaftech.mizan.ui.notices.EditReminderViewModel
import com.zaftech.mizan.ui.notices.NoticeSettingsScreen
import com.zaftech.mizan.ui.notices.NoticeSettingsViewModel
import com.zaftech.mizan.ui.notices.NoticeTab
import com.zaftech.mizan.ui.notices.NoticesScreen
import com.zaftech.mizan.ui.notices.NoticesViewModel
import com.zaftech.mizan.ui.notices.ReminderForm
import com.zaftech.mizan.ui.notices.RemindersScreen
import com.zaftech.mizan.ui.notices.RemindersViewModel
import com.zaftech.mizan.ui.plans.EditPlanScreen
import com.zaftech.mizan.ui.plans.EditPlanViewModel
import com.zaftech.mizan.ui.plans.EntryForm
import com.zaftech.mizan.ui.plans.NewPlanScreen
import com.zaftech.mizan.ui.plans.NewPlanViewModel
import com.zaftech.mizan.ui.plans.PlanActions
import com.zaftech.mizan.ui.plans.PlanEntryScreen
import com.zaftech.mizan.ui.plans.PlanEntryViewModel
import com.zaftech.mizan.ui.plans.PlanOutline
import com.zaftech.mizan.ui.plans.PlanScreen
import com.zaftech.mizan.ui.plans.PlanTemplatesViewModel
import com.zaftech.mizan.ui.plans.PlanViewModel
import com.zaftech.mizan.ui.plans.PlansScreen
import com.zaftech.mizan.ui.plans.PlansViewModel
import com.zaftech.mizan.ui.plans.PrepSessionScreen
import com.zaftech.mizan.ui.plans.PrepSessionViewModel
import com.zaftech.mizan.ui.plans.SessionForm
import com.zaftech.mizan.ui.recipes.CookingScreen
import com.zaftech.mizan.ui.recipes.EditRecipeScreen
import com.zaftech.mizan.ui.recipes.EditRecipeViewModel
import com.zaftech.mizan.ui.recipes.RecipeActions
import com.zaftech.mizan.ui.recipes.RecipeScreen
import com.zaftech.mizan.ui.recipes.RecipeViewModel
import com.zaftech.mizan.ui.recipes.RecipesScreen
import com.zaftech.mizan.ui.recipes.RecipesViewModel
import com.zaftech.mizan.ui.settings.BrowsersScreen
import com.zaftech.mizan.ui.settings.BrowsersViewModel
import com.zaftech.mizan.ui.settings.DeleteAccountScreen
import com.zaftech.mizan.ui.settings.DeleteAccountViewModel
import com.zaftech.mizan.ui.settings.PasswordScreen
import com.zaftech.mizan.ui.settings.PasswordViewModel
import com.zaftech.mizan.ui.settings.PriceRegionScreen
import com.zaftech.mizan.ui.settings.PriceRegionViewModel
import com.zaftech.mizan.ui.settings.SettingsActions
import com.zaftech.mizan.ui.settings.SettingsScreen
import com.zaftech.mizan.ui.settings.SettingsViewModel
import com.zaftech.mizan.ui.settings.TimeZoneScreen
import com.zaftech.mizan.ui.settings.TimeZoneViewModel
import com.zaftech.mizan.ui.shopping.PaidScreen
import com.zaftech.mizan.ui.shopping.PaidViewModel
import com.zaftech.mizan.ui.shopping.ShoppingActions
import com.zaftech.mizan.ui.shopping.ShoppingItemScreen
import com.zaftech.mizan.ui.shopping.ShoppingItemViewModel
import com.zaftech.mizan.ui.shopping.ShoppingListScreen
import com.zaftech.mizan.ui.shopping.ShoppingListViewModel
import com.zaftech.mizan.ui.shopping.ShoppingListsScreen
import com.zaftech.mizan.ui.shopping.ShoppingListsViewModel
import com.zaftech.mizan.ui.signin.ConfirmEmailScreen
import com.zaftech.mizan.ui.signin.EmailSignInScreen
import com.zaftech.mizan.ui.signin.ForgotPasswordScreen
import com.zaftech.mizan.ui.signin.RegisterScreen
import com.zaftech.mizan.ui.signin.SignInScreen
import com.zaftech.mizan.ui.signin.SignInViewModel
import com.zaftech.mizan.ui.social.CircleScreen
import com.zaftech.mizan.ui.social.CircleViewModel
import com.zaftech.mizan.ui.social.EditProfileScreen
import com.zaftech.mizan.ui.social.EditProfileViewModel
import com.zaftech.mizan.ui.social.FollowScreen
import com.zaftech.mizan.ui.social.FollowViewModel
import com.zaftech.mizan.ui.social.PeopleActions
import com.zaftech.mizan.ui.social.PeopleScreen
import com.zaftech.mizan.ui.social.PeopleViewModel
import com.zaftech.mizan.ui.social.PostScreen
import com.zaftech.mizan.ui.social.PostViewModel
import com.zaftech.mizan.ui.subscription.SubscriptionScreen
import com.zaftech.mizan.ui.subscription.SubscriptionViewModel
import com.zaftech.mizan.ui.theme.MizanTheme
import com.zaftech.mizan.ui.today.Notices
import com.zaftech.mizan.ui.today.TodayScreen
import com.zaftech.mizan.ui.today.TodayViewModel
import com.zaftech.mizan.ui.workouts.ExercisePicker
import com.zaftech.mizan.ui.workouts.ExerciseScreen
import com.zaftech.mizan.ui.workouts.ExerciseViewModel
import com.zaftech.mizan.ui.workouts.FinishedScreen
import com.zaftech.mizan.ui.workouts.ProgressScreen
import com.zaftech.mizan.ui.workouts.ProgressViewModel
import com.zaftech.mizan.ui.workouts.SessionActions
import com.zaftech.mizan.ui.workouts.SessionScreen
import com.zaftech.mizan.ui.workouts.SessionViewModel
import com.zaftech.mizan.ui.workouts.TemplateEditorScreen
import com.zaftech.mizan.ui.workouts.TemplateEditorViewModel
import com.zaftech.mizan.ui.workouts.TemplateScreen
import com.zaftech.mizan.ui.workouts.TemplateViewModel
import com.zaftech.mizan.ui.workouts.TemplatesScreen
import com.zaftech.mizan.ui.workouts.TemplatesViewModel
import com.zaftech.mizan.ui.workouts.WorkoutScreen
import com.zaftech.mizan.ui.workouts.WorkoutViewModel
import com.zaftech.mizan.ui.workouts.WorkoutsActions
import com.zaftech.mizan.ui.workouts.WorkoutsScreen
import com.zaftech.mizan.ui.workouts.WorkoutsViewModel
import com.zaftech.mizan.ui.workouts.toRow
import com.zaftech.mizan.workouts.RestAlert
import com.zaftech.mizan.workouts.add
import com.zaftech.mizan.workouts.emptyDraft
import com.zaftech.mizan.workouts.swapExercise
import java.time.LocalDate
import java.time.LocalTime
import java.util.UUID
import kotlinx.serialization.Serializable

private const val PRIVACY_POLICY = "https://zaftech.co/privacy"
private const val TERMS_OF_SERVICE = "https://zaftech.co/terms"

// Not private: the serializer finds an object by reflection.
@Serializable
internal data object WelcomeKey : NavKey

@Serializable
internal data object EmailSignInKey : NavKey

@Serializable
internal data object RegisterKey : NavKey

@Serializable
internal data object ConfirmEmailKey : NavKey

@Serializable
internal data object ForgotPasswordKey : NavKey

/** [visit] differs for every sign-in, so one person never meets the screen state of another. */
@Serializable
private data class TodayKey(val visit: String) : NavKey

@Serializable
private data class LogKey(
    val visit: String,
    val date: String,
    val mealType: String,
    val food: Food? = null,
    val recipe: Recipe? = null,
    val idea: Suggestion? = null,
) : NavKey

/** A meal for the assistant to work out: what the person said it was, or the address of a [photo] of it. */
@Serializable
private data class EstimateKey(
    val visit: String,
    val date: String,
    val mealType: String,
    val words: String? = null,
    val photo: String? = null,
) : NavKey

/** A day of the diary, opened from the history. */
@Serializable
private data class DayKey(val visit: String, val date: String) : NavKey

@Serializable
private data class HabitsKey(val visit: String) : NavKey

@Serializable
private data class AchievementsKey(val visit: String) : NavKey

@Serializable
private data class BadgeKey(val visit: String, val badge: Achievement) : NavKey

@Serializable
private data class LinkedBadgeKey(val visit: String, val slug: String) : NavKey

@Serializable
private data class FoldKey(val visit: String, val slug: String) : NavKey

@Serializable
private data class HistoryKey(val visit: String) : NavKey

@Serializable
private data class TrendsKey(val visit: String) : NavKey

@Serializable
private data class NoticesKey(val visit: String, val tab: NoticeTab = NoticeTab.Received) : NavKey

@Serializable
private data class NoticeSettingsKey(val visit: String) : NavKey

/** Without a [reminder] it makes one, whose person says what it is [about] when the page before does not. */
@Serializable
private data class EditReminderKey(
    val visit: String,
    val reminder: Reminder? = null,
    val about: About? = null,
    val cooking: CookingSession? = null,
) : NavKey

@Serializable
private data class MoreKey(val visit: String) : NavKey

/** Without [thread] the conversation that goes on, or a new one when [fresh], which differs for each, is set. */
@Serializable
private data class AskKey(val visit: String, val thread: String? = null, val fresh: String? = null) : NavKey

@Serializable
private data class SetupKey(val visit: String) : NavKey

@Serializable
private data class IdeasKey(val visit: String) : NavKey

@Serializable
private data class ChatsKey(val visit: String) : NavKey

@Serializable
private data class HouseholdKey(val visit: String) : NavKey

@Serializable
private data class SubscriptionKey(val visit: String) : NavKey

@Serializable
private data class InviteKey(val visit: String, val household: String) : NavKey

@Serializable
private data class CoachKey(val visit: String) : NavKey

@Serializable
private data class CoachesKey(val visit: String) : NavKey

@Serializable
private data class MessagesKey(val visit: String, val other: Correspondent) : NavKey

/** [person] is their id or the name in an address. */
@Serializable
private data class LinkedMessagesKey(val visit: String, val person: String) : NavKey

@Serializable
private data class ClientsKey(val visit: String) : NavKey

/** [client] is their id or the name in an address. */
@Serializable
private data class ClientKey(val visit: String, val client: String) : NavKey

@Serializable
private data class AskClientKey(val visit: String, val client: String, val name: String) : NavKey

@Serializable
private data class CircleKey(val visit: String) : NavKey

@Serializable
private data class PostKey(val visit: String, val post: String) : NavKey

@Serializable
private data class PeopleKey(val visit: String) : NavKey

@Serializable
private data class EditProfileKey(val visit: String, val profile: SocialProfile?) : NavKey

@Serializable
private data class FollowKey(val visit: String) : NavKey

@Serializable
private data class SettingsKey(val visit: String) : NavKey

@Serializable
private data class TimeZoneKey(val visit: String) : NavKey

@Serializable
private data class PriceRegionKey(val visit: String) : NavKey

@Serializable
private data class BrowsersKey(val visit: String) : NavKey

@Serializable
private data class PasswordKey(val visit: String, val hasPassword: Boolean) : NavKey

@Serializable
private data class DeleteAccountKey(val visit: String) : NavKey

@Serializable
private data class ConnectedAppsKey(val visit: String) : NavKey

@Serializable
private data class EditAccessKey(val visit: String, val access: Access) : NavKey

@Serializable
private data class AppUsageKey(val visit: String) : NavKey

@Serializable
private data class AddAppKey(val visit: String) : NavKey

@Serializable
private data class TelegramKey(val visit: String) : NavKey

@Serializable
private data class PermissionsKey(val visit: String) : NavKey

@Serializable
private data class FoodsKey(val visit: String) : NavKey

@Serializable
private data class FoodKey(val visit: String, val id: String) : NavKey

/** Without a [food] it adds one, called [name] to begin with and logged next when it was missing in [log]. */
@Serializable
private data class EditFoodKey(val visit: String, val food: Food? = null, val name: String = "", val log: LogKey? = null) : NavKey

@Serializable
private data class RecipesKey(val visit: String) : NavKey

@Serializable
private data class RecipeKey(val visit: String, val id: String) : NavKey

/** Without a [recipe] it writes a new one. */
@Serializable
private data class EditRecipeKey(val visit: String, val recipe: RecipeDetails? = null) : NavKey

@Serializable
private data class CookKey(val visit: String, val id: String) : NavKey

@Serializable
private data class PlansKey(val visit: String) : NavKey

@Serializable
private data class PlanKey(val visit: String, val id: String, val day: String? = null) : NavKey

@Serializable
private data class NewPlanKey(val visit: String, val client: String? = null, val clientName: String? = null) : NavKey

/** The [plan] without its days, which the form does not change. */
@Serializable
private data class EditPlanKey(val visit: String, val plan: MealPlan) : NavKey

@Serializable
private data class PlanEntryKey(val visit: String, val plan: PlanOutline, val entry: EntryForm) : NavKey

@Serializable
private data class PrepSessionKey(val visit: String, val plan: PlanOutline, val session: SessionForm) : NavKey

@Serializable
private data class ShoppingListsKey(val visit: String) : NavKey

@Serializable
private data class ShoppingListKey(val visit: String, val id: String) : NavKey

/** Without an [item] it adds to the list. */
@Serializable
private data class ShoppingItemKey(val visit: String, val list: String, val item: ShoppingItem? = null) : NavKey

@Serializable
private data class PaidKey(val visit: String, val item: ShoppingItem, val currency: String) : NavKey

@Serializable
private data class ReportPriceKey(val visit: String, val food: Food, val price: FoodPrice) : NavKey

@Serializable
private data class MeasurementsKey(val visit: String) : NavKey

@Serializable
private data class LogMeasurementKey(val visit: String, val date: String) : NavKey

@Serializable
private data class GoalKey(val visit: String) : NavKey

@Serializable
private data class WorkoutsKey(val visit: String) : NavKey

@Serializable
private data class WorkoutKey(val visit: String, val id: String) : NavKey

@Serializable
private data class SessionKey(val visit: String) : NavKey

@Serializable
private data class TemplatesKey(val visit: String) : NavKey

@Serializable
private data class TemplateKey(val visit: String, val id: String) : NavKey

/** Without ids it makes a new template; [workoutId] is a workout to make one from. */
@Serializable
private data class EditTemplateKey(val visit: String, val templateId: String? = null, val workoutId: String? = null) : NavKey

@Serializable
private data class ExerciseKey(val visit: String, val id: String, val name: String) : NavKey

@Serializable
private data class ProgressKey(val visit: String) : NavKey

@Composable
fun MizanRoot(
    services: Services,
    google: GooglePicker,
    openBrowser: (String) -> Boolean,
    notices: Notices = Notices(),
) {
    val openPage: (String) -> Unit = { val _ = openBrowser(it) }
    val session by services.auth.session.collectAsStateWithLifecycle()
    val theme by services.themeChoice.theme.collectAsStateWithLifecycle()
    MizanTheme(theme.isDark()) {
        Surface(Modifier) {
            when (session) {
                Session.Loading -> Unit
                Session.SignedOut -> SignedOut(services, google, openPage)
                Session.SignedIn -> SignedIn(services, openPage, notices)
            }
        }
    }
}

@Composable
private fun SignedOut(services: Services, google: GooglePicker, openPage: (String) -> Unit) {
    val model = viewModel { SignInViewModel(services.auth, createSavedStateHandle()) }
    val state by model.state.collectAsStateWithLifecycle()
    val backStack = rememberNavBackStack(WelcomeKey)
    val open = { from: NavKey, to: NavKey ->
        if (backStack.lastOrNull() == from) {
            model.turnPage()
            backStack.add(to)
        }
    }
    val back = {
        if (backStack.size > 1) {
            model.turnPage()
            backStack.removeLastOrNull()
        }
    }
    // Signing in and registering lead to each other; Back leaves both.
    val swap = { from: NavKey, to: NavKey ->
        if (backStack.lastOrNull() == from) {
            model.turnPage()
            backStack[backStack.lastIndex] = to
        }
    }

    NavDisplay(
        backStack = backStack,
        onBack = { back() },
        transitionSpec = { pageFade() },
        popTransitionSpec = { pageFade() },
        predictivePopTransitionSpec = { _ -> pageFade() },
        entryProvider = entryProvider {
            entry<WelcomeKey> { key ->
                SignInScreen(
                    state,
                    onGoogle = { model.signInWithGoogle(google) },
                    onEmail = { open(key, EmailSignInKey) },
                    onRegister = { open(key, RegisterKey) },
                    onPrivacy = { openPage(PRIVACY_POLICY) },
                )
            }
            entry<EmailSignInKey> { key ->
                EmailSignInScreen(
                    state,
                    model,
                    onBack = back,
                    onRegister = { swap(key, RegisterKey) },
                    onForgot = { open(key, ForgotPasswordKey) },
                )
            }
            entry<RegisterKey> { key ->
                LaunchedEffect(state.registered) { if (state.registered) swap(key, ConfirmEmailKey) }
                RegisterScreen(
                    state,
                    model,
                    onBack = back,
                    onSignIn = { swap(key, EmailSignInKey) },
                    onTerms = { openPage(TERMS_OF_SERVICE) },
                    onPrivacy = { openPage(PRIVACY_POLICY) },
                )
            }
            entry<ConfirmEmailKey> { key ->
                ConfirmEmailScreen(state, model, onBack = back, onSignIn = { swap(key, EmailSignInKey) })
            }
            entry<ForgotPasswordKey> { ForgotPasswordScreen(state, model, onBack = back) }
        },
    )
}

@Composable
private fun SignedIn(services: Services, openPage: (String) -> Unit, notices: Notices) {
    val visit = rememberSaveable { UUID.randomUUID().toString() }
    val backStack = rememberNavBackStack(TodayKey(visit))
    // A second tap during the transition must not open or close a screen twice.
    val open = { from: NavKey, to: NavKey -> if (backStack.lastOrNull() == from) backStack.add(to) }
    val close = { key: NavKey -> if (backStack.lastOrNull() == key) backStack.removeLastOrNull() }

    // The website may have gone on with the workout meanwhile, or this phone may be back online.
    LifecycleResumeEffect(services) {
        services.workouts.refresh()
        services.inbox.refresh()
        onPauseOrDispose { }
    }
    val training by services.workouts.state.collectAsStateWithLifecycle()

    val cookAsked by services.cookAsked.collectAsStateWithLifecycle()
    LaunchedEffect(cookAsked) {
        val key = CookKey(visit, cookAsked ?: return@LaunchedEffect)
        services.cookAsked.value = null
        // The one page of this recipe may lie under others, such as the log.
        backStack.remove(key)
        backStack.add(key)
    }

    val unread by services.inbox.unread.collectAsStateWithLifecycle()

    fun goTo(place: Place) {
        val key = when (place) {
            Place.Today -> null
            Place.LogMeal -> LocalTime.now().let { LogKey(visit, LocalDate.now().toString(), mealTypeAt(it.hour)) }
            Place.Goal -> GoalKey(visit)
            Place.Achievements -> AchievementsKey(visit)
            is Place.Badge -> LinkedBadgeKey(visit, place.slug)
            Place.Workouts -> WorkoutsKey(visit)
            Place.Measurements -> MeasurementsKey(visit)
            Place.Household -> HouseholdKey(visit)
            Place.Subscription -> SubscriptionKey(visit)
            Place.Coach -> CoachKey(visit)
            Place.Clients -> ClientsKey(visit)
            is Place.Client -> ClientKey(visit, place.client)
            is Place.Messages -> LinkedMessagesKey(visit, place.person)
            Place.Circle -> CircleKey(visit)
            Place.People -> PeopleKey(visit)
            is Place.Plan -> PlanKey(visit, place.slug, place.day)
            is Place.Food -> FoodKey(visit, place.slug)
            is Place.Recipe -> RecipeKey(visit, place.slug)
            is Place.Website -> return openPage(place.address)
        }
        if (key == null) {
            while (backStack.size > 1) backStack.removeLastOrNull()
        } else {
            backStack.remove(key)
            backStack.add(key)
        }
    }
    val placeAsked by services.placeAsked.collectAsStateWithLifecycle()
    LaunchedEffect(placeAsked) {
        val place = placeAsked ?: return@LaunchedEffect
        services.placeAsked.value = null
        goTo(place)
    }

    @Composable
    fun DayPage(key: NavKey, date: LocalDate?, onBack: (() -> Unit)?) {
        val model = viewModel { TodayViewModel(services.api, date) }
        val state by model.state.collectAsStateWithLifecycle()
        val logging by model.logging.collectAsStateWithLifecycle()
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
            onGoal = { open(key, GoalKey(visit)) },
            onSetup = { open(key, SetupKey(visit)) },
            onIdeas = { open(key, IdeasKey(visit)) },
            onAddWater = model::addWater,
            onRemove = model::remove,
            onAddMeasurement = { open(key, LogMeasurementKey(visit, state.date.toString())) },
            onMeasurements = { open(key, MeasurementsKey(visit)) },
            unfinished = training.draft,
            onWorkout = { open(key, WorkoutKey(visit, it.id)) },
            onResumeWorkout = { open(key, SessionKey(visit)) },
            onWorkouts = { open(key, WorkoutsKey(visit)) },
            logging = logging,
            onPlan = { open(key, PlanKey(visit, it)) },
            onLogPlanned = { entries -> state.day?.plan?.let { model.logPlanned(it.planId, entries) } },
            onAsk = { open(key, AskKey(visit)) },
            onMore = { open(key, MoreKey(visit)) },
            unread = unread,
            onNotices = { open(key, NoticesKey(visit)) },
            onBack = onBack,
        )
    }

    @Composable
    fun ChatPage(opening: Opening, onBack: () -> Unit, onChats: (() -> Unit)?) {
        val context = LocalContext.current
        val photos = remember(context) { Photos(context) }
        val model = viewModel { ChatViewModel(services.api, photos, opening, createSavedStateHandle()) }
        val state by model.state.collectAsStateWithLifecycle()
        LifecycleResumeEffect(model) {
            model.refresh()
            onPauseOrDispose { }
        }
        ChatScreen(state, model, photos::picture, onBack, onChats)
    }

    NavDisplay(
        backStack = backStack,
        onBack = { backStack.removeLastOrNull() },
        entryDecorators = listOf(
            rememberSaveableStateHolderNavEntryDecorator(),
            rememberViewModelStoreNavEntryDecorator(),
        ),
        transitionSpec = { pageFade() },
        popTransitionSpec = { pageFade() },
        predictivePopTransitionSpec = { _ -> pageFade() },
        entryProvider = entryProvider {
            entry<TodayKey> { key -> DayPage(key, null, null) }
            entry<DayKey> { key -> DayPage(key, LocalDate.parse(key.date)) { close(key) } }
            entry<MoreKey> { key ->
                val model = viewModel { MoreViewModel(services.api) }
                val trainer by model.trainer.collectAsStateWithLifecycle()
                MoreScreen(unread, trainer, onBack = { close(key) }) { page ->
                    when (page) {
                        MorePage.Ideas -> open(key, IdeasKey(visit))
                        MorePage.Plans -> open(key, PlansKey(visit))
                        MorePage.Recipes -> open(key, RecipesKey(visit))
                        MorePage.ShoppingLists -> open(key, ShoppingListsKey(visit))
                        MorePage.Foods -> open(key, FoodsKey(visit))
                        MorePage.Workouts -> open(key, WorkoutsKey(visit))
                        MorePage.Circle -> open(key, CircleKey(visit))
                        MorePage.Coach -> open(key, CoachKey(visit))
                        MorePage.Clients -> open(key, ClientsKey(visit))
                        MorePage.Goal -> open(key, GoalKey(visit))
                        MorePage.Trends -> open(key, TrendsKey(visit))
                        MorePage.History -> open(key, HistoryKey(visit))
                        MorePage.Measurements -> open(key, MeasurementsKey(visit))
                        MorePage.Habits -> open(key, HabitsKey(visit))
                        MorePage.Achievements -> open(key, AchievementsKey(visit))
                        MorePage.Settings -> open(key, SettingsKey(visit))
                        MorePage.Subscription -> open(key, SubscriptionKey(visit))
                        MorePage.Household -> open(key, HouseholdKey(visit))
                        MorePage.Privacy -> openPage(PRIVACY_POLICY)
                        MorePage.SignOut -> services.signOut()
                        MorePage.Ask -> open(key, AskKey(visit))
                        MorePage.Notices -> open(key, NoticesKey(visit))
                        MorePage.Reminders -> open(key, NoticesKey(visit, NoticeTab.Reminders))
                        MorePage.NoticeSettings -> open(key, NoticeSettingsKey(visit))
                        MorePage.Apps -> open(key, ConnectedAppsKey(visit))
                        MorePage.Telegram -> open(key, TelegramKey(visit))
                    }
                }
            }
            entry<AskKey> { key ->
                val opening = when {
                    key.thread != null -> Opening.Thread(key.thread)
                    key.fresh != null -> Opening.New
                    else -> Opening.Current
                }
                ChatPage(opening, onBack = { close(key) }, onChats = { open(key, ChatsKey(visit)) })
            }
            entry<SetupKey> { key -> ChatPage(Opening.Setup, onBack = { close(key) }, onChats = null) }
            entry<IdeasKey> { key ->
                val model = viewModel { IdeasViewModel(services.api) }
                val state by model.state.collectAsStateWithLifecycle()
                IdeasScreen(
                    state,
                    onBack = { close(key) },
                    onAsk = model::ask,
                    onAllow = model::allow,
                    onLog = { idea ->
                        if (idea.isPlanned) {
                            model.log(idea)
                        } else {
                            val meal = mealTypeAt(LocalTime.now().hour)
                            open(key, LogKey(visit, LocalDate.now().toString(), meal, idea = idea.toLog()))
                        }
                    },
                )
            }
            entry<ChatsKey> { key ->
                val model = viewModel { ChatsViewModel(services.api) }
                // The chosen conversation takes the place of the one that led here.
                val goTo = { chat: AskKey ->
                    if (backStack.lastOrNull() == key) {
                        backStack.removeLastOrNull()
                        backStack[backStack.lastIndex] = chat
                    }
                }
                ChatsScreen(
                    loaded(model) { },
                    ChatsActions(
                        onBack = { close(key) },
                        onRefresh = model::refresh,
                        onNew = { goTo(AskKey(visit, fresh = UUID.randomUUID().toString())) },
                        onOpen = { goTo(AskKey(visit, thread = it.id)) },
                        onRename = model::rename,
                        onDelete = model::delete,
                        onPermissions = { open(key, PermissionsKey(visit)) },
                    ),
                )
            }
            entry<SettingsKey> { key ->
                val context = LocalContext.current
                val model = viewModel { SettingsViewModel(services.api, Photos(context), Documents(context)) }
                val picture by model.picture.collectAsStateWithLifecycle()
                val downloaded by model.downloaded.collectAsStateWithLifecycle()
                val theme by services.themeChoice.theme.collectAsStateWithLifecycle()
                SettingsScreen(
                    loaded(model) { },
                    picture,
                    theme,
                    downloaded,
                    model,
                    SettingsActions(
                        onBack = { close(key) },
                        onTimeZone = { open(key, TimeZoneKey(visit)) },
                        onPriceRegion = { open(key, PriceRegionKey(visit)) },
                        onPermissions = { open(key, PermissionsKey(visit)) },
                        onNotices = { open(key, NoticeSettingsKey(visit)) },
                        onReminders = { open(key, NoticesKey(visit, NoticeTab.Reminders)) },
                        onApps = { open(key, ConnectedAppsKey(visit)) },
                        onTelegram = { open(key, TelegramKey(visit)) },
                        onTheme = services.themeChoice::choose,
                        onBrowsers = { open(key, BrowsersKey(visit)) },
                        onPassword = { open(key, PasswordKey(visit, it)) },
                        onDelete = { open(key, DeleteAccountKey(visit)) },
                    ),
                )
            }
            entry<SubscriptionKey> { key ->
                val model = viewModel { SubscriptionViewModel(services.api) }
                val invoice by model.invoice.collectAsStateWithLifecycle()
                LaunchedEffect(invoice) {
                    openPage(invoice ?: return@LaunchedEffect)
                    model.invoiceOpened()
                }
                SubscriptionScreen(loaded(model) { }, model, onBack = { close(key) })
            }
            entry<HouseholdKey> { key ->
                val model = viewModel { HouseholdViewModel(services.api) }
                HouseholdScreen(loaded(model) { }, model, onInvite = { open(key, InviteKey(visit, it)) }, onBack = { close(key) })
            }
            entry<CoachKey> { key ->
                val model = viewModel { CoachViewModel(services.api) }
                CoachScreen(
                    loaded(model) { },
                    model,
                    onMessages = { open(key, MessagesKey(visit, Correspondent(it.relationshipId, it.trainerId, it.name, it.canMessage))) },
                    onFind = { open(key, CoachesKey(visit)) },
                    onBack = { close(key) },
                )
            }
            entry<CoachesKey> { key ->
                val model = viewModel { CoachesViewModel(services.api) }
                CoachesScreen(loaded(model) { }, model, onBack = { close(key) })
            }
            entry<MessagesKey> { key -> Messages(services, key.other, onBack = { close(key) }) }
            entry<LinkedMessagesKey> { key ->
                val model = viewModel { CorrespondentViewModel(services.api, key.person) }
                val state = loaded(model) { }
                val other = state.value
                if (other == null) {
                    LoadedPage(stringResource(R.string.messages), state, { close(key) }, model::refresh) { }
                } else {
                    Messages(services, other, onBack = { close(key) })
                }
            }
            entry<ClientsKey> { key ->
                val model = viewModel { ClientsViewModel(services.api) }
                ClientsScreen(loaded(model) { }, model, onClient = { open(key, ClientKey(visit, it.clientId)) }, onBack = { close(key) })
            }
            entry<ClientKey> { key ->
                val model = viewModel { ClientViewModel(services.api, key.client) }
                ClientScreen(
                    loaded(model) { },
                    model,
                    food = { client ->
                        val food = viewModel { ClientFoodViewModel(services.api, client.clientId) }
                        val day by food.state.collectAsStateWithLifecycle()
                        day to food
                    },
                    ClientActions(
                        onBack = { close(key) },
                        onMessages = { open(key, MessagesKey(visit, Correspondent(it.relationshipId, it.clientId, it.name, it.canMessage))) },
                        onAsk = { open(key, AskClientKey(visit, it.clientId, it.name)) },
                        onDraft = { open(key, NewPlanKey(visit, it.clientId, it.name)) },
                    ),
                )
            }
            entry<AskClientKey> { key ->
                val model = viewModel { AskClientViewModel(services.api, key.client) }
                val state by model.state.collectAsStateWithLifecycle()
                AskClientScreen(key.name, state, model, onBack = { close(key) })
            }
            entry<CircleKey> { key ->
                val model = viewModel { CircleViewModel(services.api) }
                CircleScreen(
                    loaded(model) { },
                    model,
                    onJoin = { open(key, EditProfileKey(visit, profile = null)) },
                    onPeople = { open(key, PeopleKey(visit)) },
                    onPost = { open(key, PostKey(visit, it.id)) },
                    onBack = { close(key) },
                )
            }
            entry<PostKey> { key ->
                val model = viewModel { PostViewModel(services.api, key.post) }
                PostScreen(loaded(model) { close(key) }, model, onBack = { close(key) })
            }
            entry<PeopleKey> { key ->
                val model = viewModel { PeopleViewModel(services.api) }
                val context = LocalContext.current
                val title = stringResource(R.string.follow_me)
                PeopleScreen(
                    loaded(model) { },
                    model,
                    PeopleActions(
                        onBack = { close(key) },
                        onEdit = { open(key, EditProfileKey(visit, it)) },
                        onFollow = { open(key, FollowKey(visit)) },
                        onShare = { shareLink(context, title, it) },
                        linkOf = services::followPage,
                    ),
                )
            }
            entry<EditProfileKey> { key ->
                val model = viewModel { EditProfileViewModel(services.api, key.profile) }
                val state by model.state.collectAsStateWithLifecycle()
                LaunchedEffect(state.saved) { if (state.saved != null) close(key) }
                EditProfileScreen(state, model, new = key.profile == null, onBack = { close(key) })
            }
            entry<FollowKey> { key ->
                val model = viewModel { FollowViewModel(services.api) }
                val state by model.state.collectAsStateWithLifecycle()
                LaunchedEffect(state.saved) { if (state.saved != null) close(key) }
                FollowScreen(state, model, onBack = { close(key) })
            }
            entry<InviteKey> { key ->
                val model = viewModel { InviteViewModel(services.api, key.household) }
                val state by model.state.collectAsStateWithLifecycle()
                LaunchedEffect(state.saved) { if (state.saved != null) close(key) }
                InviteScreen(state, model, onBack = { close(key) })
            }
            entry<TimeZoneKey> { key ->
                val model = viewModel { TimeZoneViewModel(services.api) }
                TimeZoneScreen(loaded(model) { close(key) }, onBack = { close(key) }, model::refresh, model::choose)
            }
            entry<PriceRegionKey> { key ->
                val model = viewModel { PriceRegionViewModel(services.api) }
                PriceRegionScreen(loaded(model) { close(key) }, onBack = { close(key) }, model::refresh, model::choose)
            }
            entry<BrowsersKey> { key ->
                val model = viewModel { BrowsersViewModel(services.api) }
                BrowsersScreen(loaded(model) { }, onBack = { close(key) }, model::refresh, model::signOut)
            }
            entry<PasswordKey> { key ->
                // A workout in progress goes to the server while this phone may still send it.
                val model = viewModel { PasswordViewModel(services.api, key.hasPassword, services.workouts::push) }
                val state by model.state.collectAsStateWithLifecycle()
                LaunchedEffect(state.saved) { if (state.saved != null) services.signOut() }
                PasswordScreen(model, onBack = { close(key) })
            }
            entry<DeleteAccountKey> { key ->
                val model = viewModel { DeleteAccountViewModel(services.api) }
                val state by model.state.collectAsStateWithLifecycle()
                LaunchedEffect(state.saved) { if (state.saved != null) services.signOut() }
                DeleteAccountScreen(model, onBack = { close(key) }, onDetails = { openPage(services.deleteAccountPage) })
            }
            entry<ConnectedAppsKey> { key ->
                val model = viewModel { ConnectedAppsViewModel(services.api) }
                ConnectedAppsScreen(
                    loaded(model) { },
                    model,
                    onEdit = { open(key, EditAccessKey(visit, it)) },
                    onUsage = { open(key, AppUsageKey(visit)) },
                    onAdd = { open(key, AddAppKey(visit)) },
                    onBack = { close(key) },
                )
            }
            entry<EditAccessKey> { key ->
                val model = viewModel { EditAccessViewModel(services.api, key.access) }
                val state by model.state.collectAsStateWithLifecycle()
                LaunchedEffect(state.saved) { if (state.saved != null) close(key) }
                EditAccessScreen(key.access, state, model, onBack = { close(key) })
            }
            entry<AppUsageKey> { key ->
                val model = viewModel { AppUsageViewModel(services.api) }
                AppUsageScreen(loaded(model) { }, onBack = { close(key) }, model::refresh)
            }
            entry<AddAppKey> { key -> AddAppScreen(services.assistantAddress, onBack = { close(key) }) }
            entry<TelegramKey> { key ->
                val model = viewModel { TelegramViewModel(services.api) }
                TelegramScreen(loaded(model) { }, model, onBack = { close(key) })
            }
            entry<PermissionsKey> { key ->
                val model = viewModel { PermissionsViewModel(services.api) }
                PermissionsScreen(loaded(model) { close(key) }, onBack = { close(key) }, model::refresh, model::save)
            }
            entry<FoodsKey> { key ->
                val model = viewModel { FoodsViewModel(services.api) }
                val state by model.state.collectAsStateWithLifecycle()
                LifecycleResumeEffect(model) {
                    model.refresh()
                    onPauseOrDispose { }
                }
                FoodsScreen(
                    state,
                    model,
                    onBack = { close(key) },
                    onFood = { open(key, FoodKey(visit, it.id)) },
                    onAdd = { open(key, EditFoodKey(visit, name = state.query.trim())) },
                )
            }
            entry<FoodKey> { key ->
                val model = viewModel { FoodViewModel(services.api, key.id) }
                FoodScreen(
                    loaded(model) { close(key) },
                    onBack = { close(key) },
                    onRefresh = model::refresh,
                    onLog = { open(key, LogKey(visit, LocalDate.now().toString(), mealTypeAt(LocalTime.now().hour), it)) },
                    onEdit = { open(key, EditFoodKey(visit, it)) },
                    onDelete = model::delete,
                    onReportPrice = { food, price -> open(key, ReportPriceKey(visit, food, price)) },
                )
            }
            entry<EditFoodKey> { key ->
                val model = viewModel { EditFoodViewModel(services.api, key.food, key.name) }
                val state by model.state.collectAsStateWithLifecycle()
                LaunchedEffect(state.saved) {
                    val saved = state.saved ?: return@LaunchedEffect
                    if (backStack.lastOrNull() != key) return@LaunchedEffect
                    backStack.removeLastOrNull()
                    when {
                        // The log goes on with the food that it missed.
                        key.log != null -> backStack[backStack.lastIndex] = key.log.copy(food = saved)
                        key.food == null -> backStack.add(FoodKey(visit, saved.id))
                    }
                }
                EditFoodScreen(state, isNew = key.food == null, onBack = { close(key) }, model::change, model::save)
            }
            entry<RecipesKey> { key ->
                val model = viewModel { RecipesViewModel(services.api) }
                val state by model.state.collectAsStateWithLifecycle()
                LifecycleResumeEffect(model) {
                    model.refresh()
                    onPauseOrDispose { }
                }
                RecipesScreen(
                    state,
                    model,
                    onBack = { close(key) },
                    onRecipe = { open(key, RecipeKey(visit, it.id)) },
                    onAdd = { open(key, EditRecipeKey(visit)) },
                )
            }
            entry<RecipeKey> { key ->
                val context = LocalContext.current
                val model = viewModel { RecipeViewModel(services.api, key.id) }
                val picture by model.picture.collectAsStateWithLifecycle()
                val kitchen by services.kitchen.state.collectAsStateWithLifecycle()
                RecipeScreen(
                    loaded(model) { close(key) },
                    picture,
                    isCooking = kitchen.orEmpty().any { it.recipe.id == key.id && !it.isIdle },
                    RecipeActions(
                        onBack = { close(key) },
                        onRefresh = model::refresh,
                        onLog = {
                            val recipe = Recipe(it.id, it.title, it.nutrition)
                            open(key, LogKey(visit, LocalDate.now().toString(), mealTypeAt(LocalTime.now().hour), recipe = recipe))
                        },
                        onCook = {
                            services.kitchen.open(it)
                            open(key, CookKey(visit, it.id))
                        },
                        onPin = model::togglePin,
                        onShare = { shareLink(context, it.title, services.recipePage(it.slug)) },
                        onEdit = { open(key, EditRecipeKey(visit, it)) },
                        onSaveAsFood = model::saveAsFood,
                        onDelete = model::delete,
                        onSource = openPage,
                    ),
                )
            }
            entry<EditRecipeKey> { key ->
                val model = viewModel { EditRecipeViewModel(services.api, key.recipe) }
                val state by model.state.collectAsStateWithLifecycle()
                val search = viewModel { FoodsViewModel(services.api).also { it.refresh() } }
                val foods by search.state.collectAsStateWithLifecycle()
                LaunchedEffect(state.saved) {
                    val saved = state.saved ?: return@LaunchedEffect
                    if (backStack.lastOrNull() != key) return@LaunchedEffect
                    backStack.removeLastOrNull()
                    if (key.recipe == null) backStack.add(RecipeKey(visit, saved))
                }
                EditRecipeScreen(
                    state, foods, isNew = key.recipe == null, onBack = { close(key) }, model::change, search::search, model::save,
                )
            }
            entry<CookKey> { key ->
                val kitchen by services.kitchen.state.collectAsStateWithLifecycle()
                val alert = askForAlerts(
                    services.cookAlert?.alarms,
                    { CookAlert.watched = if (it) key.id else null },
                    notices.onNotifications,
                )
                val cooking = kitchen?.find { it.recipe.id == key.id }
                val gone = kitchen != null && cooking == null
                LaunchedEffect(gone) { if (gone) close(key) }
                if (cooking != null) {
                    CookingScreen(cooking, alert, onBack = { close(key) }, onChange = { services.kitchen.update(key.id, it) })
                }
            }
            entry<PlansKey> { key ->
                val model = viewModel { PlansViewModel(services.api) }
                PlansScreen(
                    loaded(model) { },
                    onBack = { close(key) },
                    model::refresh,
                    onNew = { open(key, NewPlanKey(visit)) },
                    onPlan = { open(key, PlanKey(visit, it.id)) },
                )
            }
            entry<NewPlanKey> { key ->
                val model = viewModel { NewPlanViewModel(services.api, key.client) }
                val templates = viewModel { PlanTemplatesViewModel(services.api) }
                val state by model.state.collectAsStateWithLifecycle()
                LaunchedEffect(state.saved) {
                    val saved = state.saved ?: return@LaunchedEffect
                    if (backStack.lastOrNull() != key) return@LaunchedEffect
                    backStack.removeLastOrNull()
                    backStack.add(PlanKey(visit, saved))
                }
                NewPlanScreen(model, loaded(templates) { }, templates::delete, onBack = { close(key) }, key.clientName)
            }
            entry<EditPlanKey> { key ->
                val model = viewModel { EditPlanViewModel(services.api, key.plan) }
                val state by model.state.collectAsStateWithLifecycle()
                LaunchedEffect(state.saved) { if (state.saved != null) close(key) }
                EditPlanScreen(model, onBack = { close(key) })
            }
            entry<PlanEntryKey> { key ->
                val model = viewModel { PlanEntryViewModel(services.api, key.plan, key.entry) }
                val state by model.state.collectAsStateWithLifecycle()
                LaunchedEffect(state.saved) { if (state.saved != null) close(key) }
                PlanEntryScreen(key.plan, model, onBack = { close(key) })
            }
            entry<PrepSessionKey> { key ->
                val model = viewModel { PrepSessionViewModel(services.api, key.plan.id, key.session) }
                val state by model.state.collectAsStateWithLifecycle()
                LaunchedEffect(state.saved) { if (state.saved != null) close(key) }
                PrepSessionScreen(key.plan, model, onBack = { close(key) })
            }
            entry<PlanKey> { key ->
                val model = viewModel { PlanViewModel(services.api, key.id) }
                val logging by model.logging.collectAsStateWithLifecycle()
                val list by model.list.collectAsStateWithLifecycle()
                LaunchedEffect(list) {
                    val made = list ?: return@LaunchedEffect
                    model.listOpened()
                    open(key, ShoppingListKey(visit, made))
                }
                PlanScreen(
                    loaded(model) { close(key) },
                    logging,
                    model,
                    PlanActions(
                        onBack = { close(key) },
                        onRecipe = { open(key, RecipeKey(visit, it)) },
                        onFood = { open(key, FoodKey(visit, it)) },
                        onList = { open(key, ShoppingListKey(visit, it)) },
                        onChange = { open(key, EditPlanKey(visit, it.copy(days = emptyList()))) },
                        onEntry = { plan, entry -> open(key, PlanEntryKey(visit, PlanOutline.of(plan), entry)) },
                        onSession = { plan, session -> open(key, PrepSessionKey(visit, PlanOutline.of(plan), session)) },
                        onRemind = { open(key, EditReminderKey(visit, about = About.Cooking, cooking = it)) },
                    ),
                    key.day,
                )
            }
            entry<ShoppingListsKey> { key ->
                val model = viewModel { ShoppingListsViewModel(services.api, services.shoppingTicks) }
                val made by model.made.collectAsStateWithLifecycle()
                LaunchedEffect(made) {
                    val list = made ?: return@LaunchedEffect
                    model.opened()
                    if (backStack.lastOrNull() != key) return@LaunchedEffect
                    // A new list is empty, so what comes next is its first item.
                    backStack.add(ShoppingListKey(visit, list))
                    backStack.add(ShoppingItemKey(visit, list))
                }
                ShoppingListsScreen(
                    loaded(model) { },
                    onBack = { close(key) },
                    onRefresh = model::refresh,
                    onList = { open(key, ShoppingListKey(visit, it.id)) },
                    onCreate = model::create,
                )
            }
            entry<ShoppingListKey> { key ->
                val model = viewModel { ShoppingListViewModel(services.api, services.shoppingTicks, key.id) }
                val ticks by services.shoppingTicks.state.collectAsStateWithLifecycle()
                ShoppingListScreen(
                    loaded(model) { close(key) },
                    ticks,
                    model,
                    ShoppingActions(
                        onBack = { close(key) },
                        onAdd = { open(key, ShoppingItemKey(visit, key.id)) },
                        onEdit = { open(key, ShoppingItemKey(visit, key.id, it)) },
                        onPaid = { item, currency -> open(key, PaidKey(visit, item, currency)) },
                    ),
                )
            }
            entry<ShoppingItemKey> { key ->
                val model = viewModel { ShoppingItemViewModel(services.api, key.list, key.item) }
                val form by model.state.collectAsStateWithLifecycle()
                LaunchedEffect(form.saved) { if (form.saved) close(key) }
                ShoppingItemScreen(form, isNew = key.item == null, onBack = { close(key) }, model::change, model::save)
            }
            entry<PaidKey> { key ->
                val model = viewModel { PaidViewModel(services.api, key.item) }
                val form by model.state.collectAsStateWithLifecycle()
                LaunchedEffect(form.saved) { if (form.saved) close(key) }
                PaidScreen(key.item, key.currency, form, onBack = { close(key) }, model::change, model::save, model::clear)
            }
            entry<ReportPriceKey> { key ->
                val model = viewModel { ReportPriceViewModel(services.api, key.food.id, key.price.quantity, key.price.unit) }
                val state by model.state.collectAsStateWithLifecycle()
                ReportPriceScreen(key.food.name, key.price.currency, state, onBack = { close(key) }, model::change, model::send)
            }
            entry<LogKey> { key ->
                val context = LocalContext.current
                val model = viewModel { LogViewModel(services.api, LocalDate.parse(key.date), key.mealType, key.food, key.recipe, key.idea) }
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
                        // Opened for one food or recipe, there is no search to go back to.
                        onClearChoice = { if (key.food == null && key.recipe == null && key.idea == null) model.clearChoice() else close(key) },
                        onSave = model::save,
                        onAddFood = { name ->
                            open(key, EditFoodKey(visit, name = name, log = key.copy(mealType = model.state.value.mealType)))
                        },
                        onDescribe = { words -> open(key, EstimateKey(visit, key.date, model.state.value.mealType, words = words)) },
                        onPhoto = { photo ->
                            open(key, EstimateKey(visit, key.date, model.state.value.mealType, photo = photo.toString()))
                        },
                        picture = Photos(context)::picture,
                    )
                }
                LaunchedEffect(state.saved) { if (state.saved) close(key) }
                LogScreen(state, actions)
            }
            entry<EstimateKey> { key ->
                val context = LocalContext.current
                val model = viewModel {
                    val meal = key.photo?.let { MealSource.Photo(it) } ?: MealSource.Words(key.words.orEmpty())
                    EstimateViewModel(services.api, Photos(context), meal, key.date, key.mealType, createSavedStateHandle())
                }
                val state by model.state.collectAsStateWithLifecycle()
                LaunchedEffect(state.saved) {
                    if (!state.saved || backStack.lastOrNull() != key) return@LaunchedEffect
                    backStack.removeLastOrNull()
                    if (backStack.lastOrNull() is LogKey) backStack.removeLastOrNull()
                }
                EstimateScreen(
                    state,
                    EstimateActions(
                        onBack = { close(key) },
                        onRetry = model::ask,
                        onMealType = model::setMealType,
                        onAmount = model::setAmount,
                        onRemove = model::remove,
                        onDeletePhoto = model::deletePhoto,
                        onSave = model::save,
                    ),
                )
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
                    onRemind = { open(key, EditReminderKey(visit, about = About.Measurements)) },
                )
            }
            entry<LogMeasurementKey> { key ->
                val model = viewModel { LogMeasurementViewModel(services.api, LocalDate.parse(key.date)) }
                val state by model.state.collectAsStateWithLifecycle()
                LaunchedEffect(state.saved) { if (state.saved) close(key) }
                LogMeasurementScreen(state, onBack = { close(key) }, model::setAmount, model::setNotes, model::save)
            }
            entry<GoalKey> { key ->
                val model = viewModel { GoalViewModel(services.api) }
                val state by model.state.collectAsStateWithLifecycle()
                LaunchedEffect(state.finished) { if (state.finished) close(key) }
                GoalScreen(state, model, onBack = { close(key) }, onSetup = { open(key, SetupKey(visit)) })
            }
            entry<WorkoutsKey> { key ->
                val model = viewModel { WorkoutsViewModel(services.api, services.workouts) }
                val state = loaded(model) { open(key, SessionKey(visit)) }
                WorkoutsScreen(
                    state,
                    training,
                    WorkoutsActions(
                        onBack = { close(key) },
                        onRefresh = model::refresh,
                        onStartEmpty = {
                            // Needs no answer from the server, so it does not wait for one.
                            services.workouts.start(emptyDraft())
                            open(key, SessionKey(visit))
                        },
                        onStart = model::start,
                        onResume = { open(key, SessionKey(visit)) },
                        onDiscard = services.workouts::end,
                        onTemplates = { open(key, TemplatesKey(visit)) },
                        onProgress = { open(key, ProgressKey(visit)) },
                        onWorkout = { open(key, WorkoutKey(visit, it.id)) },
                        onOlder = model::older,
                        onRemind = { open(key, EditReminderKey(visit, about = About.Workout)) },
                    ),
                )
            }
            entry<WorkoutKey> { key ->
                val model = viewModel { WorkoutViewModel(services.api, services.workouts, key.id) }
                val state = loaded(model) { if (it == Next.Close) close(key) else open(key, SessionKey(visit)) }
                WorkoutScreen(
                    state,
                    unfinished = training.draft != null,
                    onBack = { close(key) },
                    onRefresh = model::refresh,
                    onRepeat = model::repeat,
                    onEdit = model::edit,
                    onSaveAsTemplate = { open(key, EditTemplateKey(visit, workoutId = key.id)) },
                    onExercise = { open(key, ExerciseKey(visit, it.exerciseId, it.exerciseName)) },
                    onRemove = model::remove,
                )
            }
            entry<SessionKey> { key ->
                val model = viewModel { SessionViewModel(services.api, services.workouts) }
                val end by model.state.collectAsStateWithLifecycle()
                val performance by model.performance.collectAsStateWithLifecycle()
                val unnamed = stringResource(R.string.workout)
                val alert = askForAlerts(services.restAlert?.alarms, { RestAlert.watched = it }, notices.onNotifications)
                // Counts the visits to the exercises; not set while the session itself shows.
                var picks by rememberSaveable { mutableIntStateOf(0) }
                var picking by rememberSaveable { mutableStateOf(false) }
                // Keeps the place in the workout, and what is open there, while an exercise is picked.
                val kept = rememberSaveableStateHolder()
                // The exercise that gives its place to the picked one.
                var swapping by rememberSaveable { mutableStateOf<String?>(null) }
                val pick = { inPlaceOf: String? ->
                    swapping = inPlaceOf
                    picks++
                    picking = true
                }
                val draft = training.draft
                val logged = end.logged
                val over = training.ready && draft == null && logged == null
                LaunchedEffect(over) { if (over) close(key) }
                when {
                    logged != null -> FinishedScreen(
                        logged,
                        end,
                        onDone = { close(key) },
                        onShare = model::share,
                        onSaveAsTemplate = { open(key, EditTemplateKey(visit, workoutId = logged.id)) },
                    )
                    draft == null -> Unit
                    picking -> ExercisePicker(
                        services.api,
                        picks,
                        onPick = { exercise ->
                            val old = swapping
                            model.change { if (old == null) it.add(exercise) else it.swapExercise(old, exercise) }
                            picking = false
                        },
                        onBack = { picking = false },
                        onShow = { open(key, ExerciseKey(visit, it.id, it.name)) },
                        title = if (swapping == null) R.string.add_exercise else R.string.swap_exercise,
                    )
                    else -> kept.SaveableStateProvider("session") {
                        SessionScreen(
                            draft,
                            training.note,
                            performance,
                            end,
                            SessionActions(
                                onBack = { close(key) },
                                onChange = model::change,
                                onAddExercise = { pick(null) },
                                onSwapExercise = { pick(it.uid) },
                                onExercise = { open(key, ExerciseKey(visit, it.exerciseId, it.name)) },
                                onFinish = { model.finish(it, unnamed) },
                                onDiscard = model::discard,
                                onAlert = alert,
                            ),
                        )
                    }
                }
            }
            entry<TemplatesKey> { key ->
                val model = viewModel { TemplatesViewModel(services.api) }
                TemplatesScreen(
                    loaded(model) { },
                    onBack = { close(key) },
                    onRefresh = model::refresh,
                    onNew = { open(key, EditTemplateKey(visit)) },
                    onTemplate = { open(key, TemplateKey(visit, it.id)) },
                )
            }
            entry<TemplateKey> { key ->
                val model = viewModel { TemplateViewModel(services.api, services.workouts, key.id) }
                val state = loaded(model) { if (it == Next.Close) close(key) else open(key, SessionKey(visit)) }
                TemplateScreen(
                    state,
                    unfinished = training.draft != null,
                    onBack = { close(key) },
                    onRefresh = model::refresh,
                    onStart = model::start,
                    onEdit = { open(key, EditTemplateKey(visit, templateId = key.id)) },
                    onCopy = model::copy,
                    onRemove = model::remove,
                )
            }
            entry<EditTemplateKey> { key ->
                val unnamed = stringResource(R.string.my_workout)
                val model = viewModel { TemplateEditorViewModel(services.api, key.templateId, key.workoutId, unnamed) }
                val state by model.state.collectAsStateWithLifecycle()
                var picks by rememberSaveable { mutableIntStateOf(0) }
                var picking by rememberSaveable { mutableStateOf(false) }
                LaunchedEffect(state.saved) { if (state.saved) close(key) }
                if (picking) {
                    ExercisePicker(
                        services.api,
                        picks,
                        onPick = { exercise ->
                            model.change { it.copy(rows = it.rows + exercise.toRow()) }
                            picking = false
                        },
                        onBack = { picking = false },
                        onShow = { open(key, ExerciseKey(visit, it.id, it.name)) },
                    )
                } else {
                    TemplateEditorScreen(
                        state,
                        isNew = key.templateId == null,
                        onBack = { close(key) },
                        onRetry = model::load,
                        onChange = model::change,
                        onAddExercise = {
                            picks++
                            picking = true
                        },
                        onSave = model::save,
                    )
                }
            }
            entry<HabitsKey> { key ->
                val model = viewModel { HabitsViewModel(services.api) }
                HabitsScreen(
                    loaded(model) { },
                    onBack = { close(key) },
                    onRefresh = model::refresh,
                    onMeal = { open(key, LogKey(visit, LocalDate.now().toString(), it)) },
                    onGoal = { open(key, GoalKey(visit)) },
                )
            }
            entry<NoticesKey> { key ->
                var tab by rememberSaveable { mutableStateOf(key.tab) }
                val tabs = @Composable { Tabs(NoticeTab.entries, tab, { stringResource(it.title) }, { tab = it }) }
                when (tab) {
                    NoticeTab.Received -> {
                        val model = viewModel { NoticesViewModel(services.api, services.inbox) }
                        NoticesScreen(
                            loaded(model) { },
                            services.badges,
                            model,
                            onBack = { close(key) },
                            onSettings = { open(key, NoticeSettingsKey(visit)) },
                            onOpen = { notices, link ->
                                val unread = notices.filter { it.readAt == null }.map { it.id }
                                if (unread.isNotEmpty()) services.inbox.read(unread)
                                if (backStack.lastOrNull() == key) services.placeOf(link)?.let(::goTo)
                            },
                            tabs = tabs,
                        )
                    }
                    NoticeTab.Reminders -> {
                        val model = viewModel { RemindersViewModel(services.api) }
                        RemindersScreen(
                            loaded(model) { },
                            model,
                            onBack = { close(key) },
                            onAdd = { open(key, EditReminderKey(visit)) },
                            onEdit = { open(key, EditReminderKey(visit, it)) },
                            tabs = tabs,
                        )
                    }
                }
            }
            entry<NoticeSettingsKey> { key ->
                val model = viewModel { NoticeSettingsViewModel(services.api) }
                val state by model.state.collectAsStateWithLifecycle()
                LifecycleResumeEffect(model) {
                    model.refresh()
                    onPauseOrDispose { }
                }
                NoticeSettingsScreen(state, model, onBack = { close(key) })
            }
            entry<EditReminderKey> { key ->
                val model = viewModel {
                    val today = LocalDate.now()
                    EditReminderViewModel(services.api, key.reminder?.let { ReminderForm.of(it, today) } ?: ReminderForm.new(key.about, key.cooking, today))
                }
                val state by model.state.collectAsStateWithLifecycle()
                LaunchedEffect(state.saved) {
                    if (state.saved == null || backStack.lastOrNull() != key) return@LaunchedEffect
                    // The list says when it comes first.
                    val list = NoticesKey(visit, NoticeTab.Reminders)
                    if (list !in backStack && backStack.getOrNull(backStack.lastIndex - 1) !is NoticesKey) backStack.add(backStack.lastIndex, list)
                    close(key)
                }
                EditReminderScreen(model, choosesAbout = key.reminder == null && key.about == null, onBack = { close(key) })
            }
            entry<AchievementsKey> { key ->
                val model = viewModel { AchievementsViewModel(services.api) }
                AchievementsScreen(
                    loaded(model) { },
                    services.badges,
                    onBack = { close(key) },
                    onRefresh = model::refresh,
                    onBadge = { open(key, BadgeKey(visit, it)) },
                )
            }
            entry<BadgeKey> { key ->
                BadgeScreen(key.badge, services.badges, onBack = { close(key) }, onFold = { open(key, FoldKey(visit, key.badge.slug)) })
            }
            entry<LinkedBadgeKey> { key ->
                val model = viewModel { BadgeViewModel(services.api, key.slug) }
                val state = loaded(model) { }
                val badge = state.value
                if (badge == null) {
                    LoadedPage(stringResource(R.string.badge), state, { close(key) }, model::refresh) { }
                } else {
                    BadgeScreen(badge, services.badges, onBack = { close(key) }, onFold = { open(key, FoldKey(visit, badge.slug)) })
                }
            }
            entry<FoldKey> { key ->
                val model = viewModel { FoldViewModel(services.api, key.slug) }
                FoldScreen(loaded(model) { }, onBack = { close(key) }, onRetry = model::refresh)
            }
            entry<HistoryKey> { key ->
                val model = viewModel { HistoryViewModel(services.api) }
                HistoryScreen(
                    loaded(model) { },
                    onBack = { close(key) },
                    onRefresh = model::refresh,
                    onEarlier = model::earlier,
                    onLater = model::later,
                    onDay = { open(key, DayKey(visit, it.toString())) },
                )
            }
            entry<TrendsKey> { key ->
                val model = viewModel { TrendsViewModel(services.api) }
                TrendsScreen(
                    loaded(model) { },
                    onBack = { close(key) },
                    onRefresh = model::refresh,
                    onPeriod = model::show,
                    onTraining = { open(key, ProgressKey(visit)) },
                )
            }
            entry<ProgressKey> { key ->
                val model = viewModel { ProgressViewModel(services.api) }
                ProgressScreen(
                    loaded(model) { },
                    onBack = { close(key) },
                    onRefresh = model::refresh,
                    onRange = model::show,
                    onExercise = { open(key, ExerciseKey(visit, it.exerciseId, it.name)) },
                )
            }
            entry<ExerciseKey> { key ->
                val model = viewModel { ExerciseViewModel(services.api, key.id) }
                ExerciseScreen(
                    key.name,
                    loaded(model) { },
                    onBack = { close(key) },
                    onRefresh = model::refresh,
                    onOlder = model::older,
                    onVideo = openPage,
                )
            }
        },
    )
}

@Composable
private fun Messages(services: Services, other: Correspondent, onBack: () -> Unit) {
    val model = viewModel { MessagesViewModel(services.api, other.relationship, onSeen = services.inbox::refresh) }
    val state by model.state.collectAsStateWithLifecycle()
    MessagesScreen(state, model, other, onBack)
}

private fun shareLink(context: Context, title: String, address: String) {
    val link = Intent(Intent.ACTION_SEND).setType("text/plain").putExtra(Intent.EXTRA_SUBJECT, title).putExtra(Intent.EXTRA_TEXT, address)
    context.startActivity(Intent.createChooser(link, null))
}

/**
 * While the page shows, [onWatched] says so: the end of a rest or a timer then needs no notification. The
 * answer asks the person to let the phone alert them the rest of the time: null once it does.
 */
@Composable
private fun askForAlerts(alarms: Alarms?, onWatched: (Boolean) -> Unit, onNotifications: () -> Unit): (() -> Unit)? {
    val context = LocalContext.current
    var notifications by remember { mutableStateOf(true) }
    var exact by remember { mutableStateOf(true) }
    LifecycleResumeEffect(alarms) {
        onWatched(true)
        // Both change only in a dialog or the settings, from which the person comes back.
        if (alarms != null) {
            notifications = alarms.notificationsAllowed
            exact = alarms.exactAllowed
        }
        onPauseOrDispose { onWatched(false) }
    }
    return when {
        !notifications -> onNotifications
        !exact && Build.VERSION.SDK_INT >= Build.VERSION_CODES.S -> {
            { context.startActivity(Intent(Settings.ACTION_REQUEST_SCHEDULE_EXACT_ALARM, "package:${context.packageName}".toUri())) }
        }
        else -> null
    }
}

/** The state of [model], loaded again whenever its screen shows, and [onNext] once its task is done. */
@Composable
private fun <T> loaded(model: LoadingViewModel<T>, onNext: (Next) -> Unit): Loaded<T> {
    val state by model.state.collectAsStateWithLifecycle()
    LifecycleResumeEffect(model) {
        model.refresh()
        onPauseOrDispose { }
    }
    LaunchedEffect(state.next) {
        state.next?.let {
            model.resume()
            onNext(it)
        }
    }
    return state
}
