package com.zaftech.mizan.api

import com.zaftech.mizan.auth.Auth
import kotlinx.coroutines.CoroutineDispatcher
import kotlinx.coroutines.withContext
import okhttp3.HttpUrl
import okhttp3.HttpUrl.Companion.toHttpUrl
import okhttp3.HttpUrl.Companion.toHttpUrlOrNull
import okhttp3.MediaType.Companion.toMediaType
import okhttp3.MultipartBody
import okhttp3.OkHttpClient
import okhttp3.Request
import okhttp3.RequestBody.Companion.toRequestBody
import java.io.FileNotFoundException
import java.time.Duration
import java.time.LocalDate

class MizanApi(
    apiOrigin: String,
    private val http: OkHttpClient,
    private val auth: Auth,
    private val io: CoroutineDispatcher,
) {
    private val base = "$apiOrigin/api/".toHttpUrl()

    /** The assistant thinks for longer than any other answer takes. */
    private val patient = http.newBuilder().readTimeout(ASSISTANT_TIMEOUT).build()

    /** An answer in a conversation may look things up and write them down on the way. */
    private val conversing = http.newBuilder().readTimeout(CHAT_TIMEOUT).build()

    suspend fun diary(date: LocalDate): Diary = read(url("Meals", "date" to date))

    suspend fun nutrition(date: LocalDate): DailyNutrition = read(url("Nutrition/daily", "date" to date))

    suspend fun loggedDays(days: Int, end: LocalDate): LoggedDays = read(url("Meals/range", "days" to days, "endDate" to end))

    suspend fun dailyHabits(date: LocalDate): DailyHabits = read(url("Nutrition/habits", "date" to date))

    suspend fun streak(): Streak = read(url("Achievements/streak", "streakType" to "nutrition"))

    suspend fun achievements(): AchievementPage = read(url("Achievements", "Page" to 1, "PageSize" to ALL_BADGES))

    suspend fun foldGuide(slug: String): FoldGuide = read(url("Achievements/$slug/fold-guide"))

    suspend fun foldVideo(slug: String): ByteArray =
        sendForBytes(Request.Builder().url(url("Achievements/$slug/fold-guide/video")), patient)

    suspend fun hydration(date: LocalDate): Hydration = read(url("Hydration", "date" to date))

    suspend fun searchFoods(term: String): List<Food> =
        read<FoodPage>(url("Foods/search", "SearchTerm" to term, "Page" to 1, "PageSize" to RESULTS)).items

    /** Without an order, the foods the person logged last come first. */
    suspend fun foods(term: String, sortBy: String?, sortOrder: String?, page: Int, pageSize: Int): FoodPage {
        val filters = listOfNotNull(
            term.takeIf { it.isNotEmpty() }?.let { "SearchTerm" to it },
            sortBy?.let { "SortBy" to it },
            sortOrder?.let { "SortOrder" to it },
            "Page" to page,
            "PageSize" to pageSize,
        )
        return read(url("Foods/search", *filters.toTypedArray()))
    }

    suspend fun food(id: String): Food = read(url("Foods/$id"))

    suspend fun createFood(food: SaveFood, key: String): String =
        decodeAnswer<CreatedId>(send(post("Foods", MizanJson.encodeToString(food)).header(IDEMPOTENCY_KEY, key))).id

    suspend fun changeFood(id: String, food: SaveFood) {
        send(put("Foods/$id", MizanJson.encodeToString(food)))
    }

    suspend fun deleteFood(id: String) {
        send(Request.Builder().url(url("Foods/$id")).delete())
    }

    suspend fun foodPrice(id: String): FoodPrice = read(url("Foods/$id/price"))

    suspend fun reportPrice(foodId: String, report: PriceReport, key: String) {
        send(post("Foods/$foodId/price-reports", MizanJson.encodeToString(report)).header(IDEMPOTENCY_KEY, key))
    }

    /** The person's own recipes and the public ones. */
    suspend fun searchRecipes(term: String): List<Recipe> =
        read<RecipePage>(url("Recipes", "SearchTerm" to term, "Page" to 1, "PageSize" to RESULTS)).items

    /** Without [sortBy], the pinned and the last used ones come first. */
    suspend fun recipes(term: String, pinned: Boolean, sortBy: String?, sortOrder: String?, page: Int, pageSize: Int): RecipePage {
        val filters = listOfNotNull(
            term.takeIf { it.isNotEmpty() }?.let { "SearchTerm" to it },
            if (pinned) "FavoritesOnly" to true else null,
            sortBy?.let { "SortBy" to it },
            sortOrder?.let { "SortOrder" to it },
            "Page" to page,
            "PageSize" to pageSize,
        )
        return read(url("Recipes", *filters.toTypedArray()))
    }

    suspend fun recipe(id: String): RecipeDetails = read(url("Recipes/$id"))

    suspend fun createRecipe(recipe: SaveRecipe, key: String): String =
        decodeAnswer<CreatedId>(send(post("Recipes", MizanJson.encodeToString(recipe)).header(IDEMPOTENCY_KEY, key))).id

    suspend fun changeRecipe(id: String, recipe: SaveRecipe) {
        send(put("Recipes/$id", MizanJson.encodeToString(recipe)))
    }

    suspend fun deleteRecipe(id: String) {
        send(Request.Builder().url(url("Recipes/$id")).delete())
    }

    /** Pins the recipe, or lets it go when it is pinned. */
    suspend fun togglePin(id: String) {
        send(post("Recipes/$id/favorite", "{}"))
    }

    /** Makes the finished batch a food of the person's own, weighed at [yieldGrams]. */
    suspend fun saveAsFood(id: String, yieldGrams: Double): String =
        decodeAnswer<SavedPreparation>(send(post("Recipes/$id/preparation", MizanJson.encodeToString(BatchWeight(yieldGrams))))).foodId

    suspend fun shoppingLists(): List<ShoppingListSummary> =
        read<ShoppingListPage>(url("ShoppingLists", "PageSize" to 100)).items.sortedByDescending { it.createdAt }

    suspend fun shoppingList(id: String): ShoppingList = read(url("ShoppingLists/$id"))

    suspend fun createShoppingList(name: String, key: String): String =
        decodeAnswer(send(post("ShoppingLists", MizanJson.encodeToString(NewShoppingList(name))).header(IDEMPOTENCY_KEY, key)))

    suspend fun changeShoppingList(id: String, change: ChangeShoppingList) {
        send(put("ShoppingLists/$id", MizanJson.encodeToString(change)))
    }

    suspend fun deleteShoppingList(id: String) {
        send(Request.Builder().url(url("ShoppingLists/$id")).delete())
    }

    /** Takes the ticked items off the list, except those with a price that was paid. */
    suspend fun clearBasket(id: String) {
        send(post("ShoppingLists/$id/clear-checked", "{}"))
    }

    suspend fun updateListFromPlan(mealPlanId: String, listId: String, key: String) {
        send(post("MealPlans/$mealPlanId/shopping-list", MizanJson.encodeToString(ReplaceShoppingList(listId))).header(IDEMPOTENCY_KEY, key))
    }

    suspend fun mealPlans(): List<MealPlanSummary> = read<MealPlanPage>(url("MealPlans", "PageSize" to 100)).items

    suspend fun mealPlan(id: String): MealPlan = read(url("MealPlans/$id"))

    /** What the active plan holds for [date], or null when none covers it. */
    suspend fun planDay(date: LocalDate): PlanDayView? = try {
        read<PlanDayView>(url("MealPlans/day", "date" to date))
    } catch (e: ApiException) {
        if (e.status == 404) null else throw e
    }

    suspend fun setPlanStatus(id: String, status: String) {
        send(post("MealPlans/$id/status", MizanJson.encodeToString(ChangePlanStatus(status))))
    }

    /** Takes a draft from a coach or the assistant, or turns it down. */
    suspend fun answerPlanDraft(id: String, accept: Boolean) {
        send(post("MealPlans/$id/${if (accept) "accept" else "decline"}", "{}"))
    }

    suspend fun createPlan(plan: NewMealPlan, key: String): String = create("MealPlans", MizanJson.encodeToString(plan), key)

    suspend fun changePlan(id: String, plan: ChangeMealPlan) {
        send(put("MealPlans/$id", MizanJson.encodeToString(plan)))
    }

    /** The assistant writes a plan and saves it as a draft, whose id is the answer. */
    suspend fun draftPlan(plan: DraftMealPlan, key: String): String {
        val request = post("MealPlans/generate", MizanJson.encodeToString(plan)).header(IDEMPOTENCY_KEY, key)
        val answer = decodeAnswer<MealPlanDrafts>(send(request, patient))
        return answer.drafts.firstOrNull()?.plan?.id
            ?: throw ApiException(422, "plan_not_drafted", answer.skipped.firstOrNull()?.reason)
    }

    /** Whether the budget reaches the targets of [rules], before anything is planned. */
    suspend fun checkBudget(rules: PlanRules, people: Int): BudgetCheck {
        val query = listOfNotNull(
            "People" to people,
            "MacroMode" to rules.macroMode,
            rules.weeklyBudget?.let { "WeeklyBudget" to it },
            rules.dailyBudget?.let { "DailyBudget" to it },
            rules.currency?.let { "Currency" to it },
            rules.targetCalories?.let { "TargetCalories" to it },
            rules.targetProtein?.let { "TargetProtein" to it },
            rules.maxCarbs?.let { "MaxCarbs" to it },
            rules.targetFat?.let { "TargetFat" to it },
        )
        return read(url("MealPlans/budget-check", *query.toTypedArray()))
    }

    suspend fun addPlanEntry(planId: String, entry: SavePlanEntry, key: String): String =
        create("MealPlans/$planId/entries", MizanJson.encodeToString(entry), key)

    suspend fun changePlanEntry(planId: String, entryId: String, entry: SavePlanEntry) {
        send(put("MealPlans/$planId/entries/$entryId", MizanJson.encodeToString(entry)))
    }

    suspend fun removePlanEntry(planId: String, entryId: String) {
        send(Request.Builder().url(url("MealPlans/$planId/entries/$entryId")).delete())
    }

    suspend fun addPrepSession(planId: String, session: SavePrepSession, key: String): String =
        create("MealPlans/$planId/prep-sessions", MizanJson.encodeToString(session), key)

    suspend fun changePrepSession(planId: String, sessionId: String, session: SavePrepSession) {
        send(put("MealPlans/$planId/prep-sessions/$sessionId", MizanJson.encodeToString(session)))
    }

    suspend fun removePrepSession(planId: String, sessionId: String) {
        send(Request.Builder().url(url("MealPlans/$planId/prep-sessions/$sessionId")).delete())
    }

    suspend fun planSwaps(planId: String): PlanSwaps = read(url("MealPlans/$planId/swaps"))

    suspend fun planTemplates(): List<PlanTemplate> = read(url("MealPlans/templates"))

    suspend fun createPlanTemplate(template: NewPlanTemplate, key: String): String =
        create("MealPlans/templates", MizanJson.encodeToString(template), key)

    suspend fun applyPlanTemplate(id: String, plan: ApplyPlanTemplate, key: String): String =
        create("MealPlans/templates/$id/apply", MizanJson.encodeToString(plan), key)

    suspend fun deletePlanTemplate(id: String) {
        send(Request.Builder().url(url("MealPlans/templates/$id")).delete())
    }

    suspend fun deletePlan(id: String) {
        send(Request.Builder().url(url("MealPlans/$id")).delete())
    }

    suspend fun logPlanEntry(planId: String, entryId: String, date: String, key: String) {
        send(post("MealPlans/$planId/entries/$entryId/log", MizanJson.encodeToString(LogPlanEntry(date))).header(IDEMPOTENCY_KEY, key))
    }

    suspend fun makeListFromPlan(planId: String, name: String, key: String): String =
        decodeAnswer<MadeShoppingList>(
            send(post("MealPlans/$planId/shopping-list", MizanJson.encodeToString(PlanShoppingList(name))).header(IDEMPOTENCY_KEY, key)),
        ).listId

    suspend fun addShoppingItem(listId: String, item: NewShoppingItem, key: String) {
        send(post("ShoppingLists/$listId/items", MizanJson.encodeToString(item)).header(IDEMPOTENCY_KEY, key))
    }

    suspend fun changeShoppingItem(id: String, change: ChangeShoppingItem) {
        send(put("ShoppingLists/items/$id", MizanJson.encodeToString(change)))
    }

    suspend fun deleteShoppingItem(id: String) {
        send(Request.Builder().url(url("ShoppingLists/items/$id")).delete())
    }

    suspend fun payShoppingItem(id: String, paid: PaidForItem) {
        send(put("ShoppingLists/items/$id/paid", MizanJson.encodeToString(paid)))
    }

    suspend fun clearShoppingItemPaid(id: String) {
        send(Request.Builder().url(url("ShoppingLists/items/$id/paid")).delete())
    }

    suspend fun suggestions(mealType: String, date: LocalDate): List<Suggestion> =
        read<Suggestions>(url("Meals/suggestions", "mealType" to mealType, "date" to date, "count" to 8)).quick

    suspend fun preview(request: PreviewRequest): Preview =
        decodeAnswer(send(post("Meals/preview", MizanJson.encodeToString(request))))

    /** [key] comes from an [IdempotencyKey]. */
    suspend fun logFood(food: LogFood, key: String) {
        send(post("Nutrition/log", MizanJson.encodeToString(food)).header(IDEMPOTENCY_KEY, key))
    }

    suspend fun logMeal(meal: LogMeal, key: String) {
        send(post("Meals", MizanJson.encodeToString(meal)).header(IDEMPOTENCY_KEY, key))
    }

    suspend fun estimate(description: String): Estimate =
        decodeAnswer(send(post("Nutrition/ai/analyze-text", MizanJson.encodeToString(DescribeMeal(description))), patient))

    suspend fun estimate(jpeg: ByteArray): Estimate {
        val form = MultipartBody.Builder().setType(MultipartBody.FORM)
            .addFormDataPart("image", "meal.jpg", jpeg.toRequestBody(JPEG_TYPE))
            .build()
        return decodeAnswer(send(Request.Builder().url(url("Nutrition/ai/analyze-image")).post(form), patient))
    }

    suspend fun deleteEstimatePhoto(imageUrl: String) {
        send(Request.Builder().url(url("Nutrition/ai/photo", "imageUrl" to imageUrl)).delete())
    }

    /**
     * Gives an account without a time zone the one of this phone: the server counts its days in UTC
     * otherwise, and would write a late meal to another day than the phone shows. A zone that is there stays.
     */
    suspend fun fillInTimeZone(zone: String) {
        if (read<Account>(url("Users/me")).timeZoneId == null) {
            send(put("Users/me", MizanJson.encodeToString(Account(zone))))
        }
    }

    /** Who is signed in, as the API names them. */
    suspend fun viewer(): String? = read<Account>(url("Users/me")).id

    suspend fun signedIn(): SignedIn = read(url("Auth/me"))

    suspend fun account(): MyAccount = read(url("Users/me"))

    suspend fun changeAccount(change: ChangeAccount) {
        send(put("Users/me", MizanJson.encodeToString(change)))
    }

    /** Stores the photo, whose address is the answer. */
    suspend fun uploadAvatar(jpeg: ByteArray): String {
        val form = MultipartBody.Builder().setType(MultipartBody.FORM)
            .addFormDataPart("file", "photo.jpg", jpeg.toRequestBody(JPEG_TYPE))
            .build()
        val request = Request.Builder().url(url("Uploads/image", "folder" to "avatars")).post(form)
        return decodeAnswer<UploadedPhoto>(send(request)).url
    }

    suspend fun priceRegions(): List<PriceRegion> = read(url("Prices/regions"))

    suspend fun assistantUsage(): AssistantUsage = read(url("Ai/usage"))

    suspend fun subscription(): MySubscription = read(url("Subscriptions/me"))

    /** Nothing more is charged; Pro stays until the end of what is paid. */
    suspend fun cancelSubscription() {
        send(post("Subscriptions/cancel", "{}"))
    }

    /** Takes a cancellation back that still waits. */
    suspend fun keepSubscription() {
        send(post("Subscriptions/resume", "{}"))
    }

    /** The newest first. */
    suspend fun payments(): List<Payment> = read(url("Subscriptions/transactions"))

    /** Where the invoice of this payment is, for a short time. */
    suspend fun invoice(paymentId: String): String = read<InvoiceLink>(url("Subscriptions/transactions/$paymentId/invoice")).url

    /** The browsers that are signed in to the website, the newest first. */
    suspend fun browsers(): List<BrowserSession> = read(url("Auth/sessions"))

    suspend fun signOutBrowser(id: String) {
        send(Request.Builder().url(url("Auth/sessions/$id")).delete())
    }

    /** Signs out every browser and app of the person, this one too. */
    suspend fun changePassword(change: ChangePassword) {
        send(post("Auth/change-password", MizanJson.encodeToString(change)))
    }

    suspend fun deleteAccount() {
        send(Request.Builder().url(url("Auth/account")).delete())
    }

    /** Everything the person logged, as JSON. */
    suspend fun everythingLogged(): ByteArray = sendForBytes(Request.Builder().url(url("Profile/export")), patient)

    suspend fun consent(): AiConsent = read(url("Ai/consent"))

    suspend fun saveConsent(consent: AiConsent): AiConsent =
        decodeAnswer(send(put("Ai/consent", MizanJson.encodeToString(consent))))

    suspend fun currentConversation(): CurrentConversation = read(url("Ai/conversation"))

    /** The conversation of the guided setup, or null before the first word. There is one for each person. */
    suspend fun setupConversation(): String? =
        send(Request.Builder().url(url("Ai/onboarding"))).takeIf { it.isNotEmpty() }?.let { decodeAnswer<CreatedId>(it).id }

    suspend fun setUp(threadId: String?, message: String, key: String): SetupTurn = decodeAnswer(
        send(post("Ai/onboarding", MizanJson.encodeToString(AskChat(threadId, message))).header(IDEMPOTENCY_KEY, key), conversing),
    )

    suspend fun mealIdeas(key: String): MealIdeas =
        decodeAnswer(send(post("Ai/suggestions", "{}").header(IDEMPOTENCY_KEY, key), patient))

    /** The one that was used last comes first. */
    suspend fun chatThreads(): List<ChatThread> = read(url("Ai/threads", "take" to 100))

    /** The newest messages, or those before the message [before], the oldest first. */
    suspend fun chatThread(id: String, before: String? = null): ChatThreadPage =
        read(if (before == null) url("Ai/threads/$id") else url("Ai/threads/$id", "before" to before))

    suspend fun renameChatThread(id: String, title: String) {
        send(put("Ai/threads/$id", MizanJson.encodeToString(RenameThread(title))))
    }

    suspend fun deleteChatThread(id: String) {
        send(Request.Builder().url(url("Ai/threads/$id")).delete())
    }

    /** Sends one answer to the administrators. A second report of the same answer changes nothing. */
    suspend fun reportAnswer(id: String, reason: String?) {
        send(put("Ai/messages/$id/report", MizanJson.encodeToString(AnswerReport(reason))))
    }

    suspend fun chat(threadId: String?, message: String, key: String): ChatTurn = decodeAnswer(
        send(post("Ai/chat", MizanJson.encodeToString(AskChat(threadId, message))).header(IDEMPOTENCY_KEY, key), conversing),
    )

    suspend fun chat(threadId: String?, message: String, jpeg: ByteArray, key: String): ChatTurn {
        // The key is also the boundary: sent again, the body must be the same to the byte.
        val form = MultipartBody.Builder(key).setType(MultipartBody.FORM)
            .addFormDataPart("image", "photo.jpg", jpeg.toRequestBody(JPEG_TYPE))
            .addFormDataPart("message", message)
            .apply { if (threadId != null) addFormDataPart("threadId", threadId) }
            .build()
        return decodeAnswer(
            send(Request.Builder().url(url("Ai/chat/image")).post(form).header(IDEMPOTENCY_KEY, key), conversing),
        )
    }

    /** The seven days that end with [end], drawn as a picture. */
    suspend fun weekReport(end: String): ByteArray =
        sendForBytes(Request.Builder().url(url("Nutrition/week-report/image", "to" to end)), http)

    /** A stored photo. Its address is enough to see it, so the token is not sent along. */
    suspend fun storedPhoto(address: String): ByteArray {
        val url = address.toHttpUrlOrNull() ?: throw FileNotFoundException("Not a photo's address")
        return http.newCall(Request.Builder().url(url).build()).await().use { response ->
            if (!response.isSuccessful) throw FileNotFoundException("HTTP ${response.code}")
            withContext(io) { response.body.bytes() }
        }
    }

    suspend fun logDrink(drink: LogDrink, key: String): Hydration =
        decodeAnswer<LoggedDrink>(
            send(post("Hydration/drinks", MizanJson.encodeToString(drink)).header(IDEMPOTENCY_KEY, key)),
        ).day

    suspend fun deleteEntry(id: String) {
        send(Request.Builder().url(url("Meals/$id")).delete())
    }

    /** A recipe is stored as one row per ingredient; the group removes them together. */
    suspend fun deleteGroup(id: String) {
        send(Request.Builder().url(url("Meals/groups/$id")).delete())
    }

    /** Newest first. */
    suspend fun measurements(page: Int, pageSize: Int): MeasurementPage =
        read(url("BodyMeasurements", "page" to page, "pageSize" to pageSize))

    /** Newest first, at most 100. */
    suspend fun measurements(from: LocalDate, to: LocalDate): List<Measurement> =
        read<MeasurementPage>(url("BodyMeasurements", "from" to from, "to" to to, "pageSize" to 100)).items

    suspend fun measurement(date: LocalDate): Measurement? =
        read<MeasurementPage>(url("BodyMeasurements", "from" to date, "to" to date)).items.firstOrNull()

    suspend fun logMeasurement(measurement: Measurement, key: String) {
        send(post("BodyMeasurements", MizanJson.encodeToString(measurement)).header(IDEMPOTENCY_KEY, key))
    }

    suspend fun deleteMeasurement(id: String) {
        send(Request.Builder().url(url("BodyMeasurements/$id")).delete())
    }

    /** Null while the person has none, which Mizan answers with nothing at all. */
    suspend fun goal(): Goal? =
        send(Request.Builder().url(url("Goals"))).takeIf { it.isNotBlank() }?.let { decodeAnswer<Goal?>(it) }

    suspend fun setGoal(goal: SetGoal, key: String): GoalSaved =
        decodeAnswer(send(post("Goals", MizanJson.encodeToString(goal)).header(IDEMPOTENCY_KEY, key)))

    suspend fun deleteGoal(id: String) {
        send(Request.Builder().url(url("Goals/$id")).delete())
    }

    suspend fun macroSplit(calories: Int, protein: Double?, carbs: Double?, fat: Double?): MacroSplit {
        val grams = listOf("protein" to protein, "carbs" to carbs, "fat" to fat)
        val typed = grams.mapNotNull { (name, value) -> value?.let { name to it } }
        return read(url("Goals/split", "calories" to calories, *typed.toTypedArray()))
    }

    suspend fun estimateCalories(input: EstimateInput): Int? =
        decodeAnswer<CalorieEstimate>(send(post("Goals/estimate", MizanJson.encodeToString(input)))).caloriesPerDay

    suspend fun checkIns(): List<CheckIn> = read<GoalHistory>(url("Goals/progress", "days" to 90)).progressEntries

    suspend fun deleteCheckIn(id: String) {
        send(Request.Builder().url(url("Goals/progress/$id")).delete())
    }

    /** Newest first. */
    suspend fun workouts(page: Int, pageSize: Int): WorkoutPage =
        read(url("Workouts", "page" to page, "pageSize" to pageSize))

    suspend fun workouts(date: LocalDate): List<Workout> = workouts(date, date).items

    /** Newest first, at most 100; the total counts them all. */
    suspend fun workouts(from: LocalDate, to: LocalDate): WorkoutPage =
        read(url("Workouts", "from" to from, "to" to to, "pageSize" to 100))

    suspend fun workout(id: String): Workout = read(url("Workouts/$id"))

    suspend fun logWorkout(workout: LogWorkout, key: String): LoggedWorkout =
        decodeAnswer(send(post("Workouts", MizanJson.encodeToString(workout)).header(IDEMPOTENCY_KEY, key)))

    suspend fun changeWorkout(id: String, workout: LogWorkout) {
        send(put("Workouts/$id", MizanJson.encodeToString(workout)))
    }

    suspend fun deleteWorkout(id: String) {
        send(Request.Builder().url(url("Workouts/$id")).delete())
    }

    suspend fun workoutStats(from: LocalDate, to: LocalDate): WorkoutStats =
        read(url("Workouts/stats", "from" to from, "to" to to))

    /** The session in progress as the server holds it, or null when there is none. */
    suspend fun workoutDraft(): SavedDraft? = try {
        read<SavedDraft>(url("Workouts/draft"))
    } catch (e: ApiException) {
        if (e.status == 404) null else throw e
    }

    suspend fun saveWorkoutDraft(payload: String) {
        send(put("Workouts/draft", MizanJson.encodeToString(SaveDraft(payload))))
    }

    suspend fun deleteWorkoutDraft() {
        send(Request.Builder().url(url("Workouts/draft")).delete())
    }

    suspend fun shareWorkout(id: String, caption: String?, key: String) {
        val post = MizanJson.encodeToString(ShareWorkout(id, caption, type = "WorkoutCompleted"))
        send(post("Social/feed", post).header(IDEMPOTENCY_KEY, key))
    }

    suspend fun exercises(term: String, muscleGroup: String?, page: Int, pageSize: Int): ExercisePage {
        val filters = listOfNotNull(
            term.takeIf { it.isNotEmpty() }?.let { "searchTerm" to it },
            muscleGroup?.let { "muscleGroup" to it },
            "page" to page,
            "pageSize" to pageSize,
        )
        return read(url("Exercises", *filters.toTypedArray()))
    }

    /** Those of [ids] that the person has done before. */
    suspend fun exercisePerformance(ids: Collection<String>): List<ExercisePerformance> =
        read(url("Exercises/performance", *ids.map { "ids" to it }.toTypedArray()))

    suspend fun exerciseHistory(id: String, page: Int): ExerciseHistory = read(url("Exercises/$id/history", "page" to page))

    suspend fun createExercise(exercise: NewExercise, key: String): String =
        decodeAnswer<CreatedId>(
            send(post("Exercises", MizanJson.encodeToString(exercise)).header(IDEMPOTENCY_KEY, key)),
        ).id

    suspend fun workoutTemplates(): List<WorkoutTemplate> = read(url("WorkoutTemplates"))

    suspend fun nextSession(templateId: String): NextSession = read(url("WorkoutTemplates/$templateId/next-session"))

    suspend fun createTemplate(template: SaveTemplate, key: String) {
        send(post("WorkoutTemplates", MizanJson.encodeToString(template)).header(IDEMPOTENCY_KEY, key))
    }

    suspend fun changeTemplate(id: String, template: SaveTemplate) {
        send(put("WorkoutTemplates/$id", MizanJson.encodeToString(template)))
    }

    suspend fun copyTemplate(id: String, key: String): String =
        decodeAnswer<CreatedId>(send(post("WorkoutTemplates/$id/duplicate", "").header(IDEMPOTENCY_KEY, key))).id

    suspend fun deleteTemplate(id: String) {
        send(Request.Builder().url(url("WorkoutTemplates/$id")).delete())
    }

    suspend fun connectedApps(): List<ConnectedApp> = read(url("McpConnections"))

    suspend fun scopeGroups(): List<ScopeGroup> = read(url("McpConnections/scopes"))

    suspend fun changeAccess(app: String, access: ChangeAccess) {
        send(Request.Builder().url(url("McpConnections/$app")).patch(MizanJson.encodeToString(access).toRequestBody(JSON_TYPE)))
    }

    suspend fun disconnect(app: String) {
        send(Request.Builder().url(url("McpConnections/$app")).delete())
    }

    suspend fun appUsage(): AppUsage = read(url("McpConnections/analytics"))

    suspend fun telegram(): TelegramLink = read(url("Telegram/link"))

    /** An earlier invite then stops working. */
    suspend fun inviteTelegram(): TelegramInvite = decodeAnswer(send(post("Telegram/link", "{}")))

    suspend fun disconnectTelegram() {
        send(Request.Builder().url(url("Telegram/link")).delete())
    }

    suspend fun households(): MyHouseholds = read(url("Households/mine"))

    suspend fun household(id: String): Household = read(url("Households/$id"))

    suspend fun createHousehold(name: String, key: String): String =
        decodeAnswer(send(post("Households", MizanJson.encodeToString(NewHousehold(name))).header(IDEMPOTENCY_KEY, key)))

    suspend fun setActiveHousehold(id: String) {
        send(put("Households/active", MizanJson.encodeToString(ActiveHousehold(id))))
    }

    suspend fun invitedTo(household: String): List<Invited> = read(url("Households/$household/invitations"))

    /** The answer is the id of the invitation. */
    suspend fun invite(household: String, member: InviteMember, key: String): String =
        decodeAnswer<SentInvitation>(
            send(post("Households/$household/invitations", MizanJson.encodeToString(member)).header(IDEMPOTENCY_KEY, key)),
        ).invitationId

    suspend fun answerInvitation(id: String, answer: InvitationAnswer) {
        send(post("Households/invitations/$id/respond", MizanJson.encodeToString(AnswerInvitation(answer))))
    }

    suspend fun removeMember(household: String, userId: String) {
        send(Request.Builder().url(url("Households/$household/members/$userId")).delete())
    }

    suspend fun leaveHousehold(id: String) {
        send(post("Households/$id/leave", "{}"))
    }

    /** Null for someone who does not own the household. */
    suspend fun householdDeletion(id: String): HouseholdDeletion? = try {
        read<HouseholdDeletion>(url("Households/$id/deletion"))
    } catch (e: ApiException) {
        if (e.status == 403) null else throw e
    }

    suspend fun deleteHousehold(id: String, seen: DeleteHousehold) {
        send(Request.Builder().url(url("Households/$id")).delete(MizanJson.encodeToString(seen).toRequestBody(JSON_TYPE)))
    }

    /** Null without a coach. */
    suspend fun coach(): Coach? = try {
        read<Coach>(url("Trainers/my-trainer"))
    } catch (e: ApiException) {
        if (e.status == 404) null else throw e
    }

    suspend fun coachRequests(): List<CoachRequest> = read<CoachRequests>(url("Trainers/my-requests", "PageSize" to COACHES)).items

    suspend fun coaches(): List<CoachOnMizan> = read<CoachesOnMizan>(url("Trainers/available", "PageSize" to COACHES)).items

    suspend fun askCoach(id: String) {
        send(post("Trainers/request", MizanJson.encodeToString(AskCoach(id))))
    }

    suspend fun changeSharing(relationship: String, change: ChangeSharing) {
        val body = MizanJson.encodeToString(change).toRequestBody(JSON_TYPE)
        send(Request.Builder().url(url("Trainers/relationships/$relationship/grants")).patch(body))
    }

    /** The people whom the person coaches now. The API also names those who stopped, and those who only asked. */
    suspend fun clients(): List<Client> =
        read<Clients>(url("Trainers/clients", "PageSize" to COACHES)).items.filter { it.status == "active" || it.status == "paused" }

    suspend fun clientRequests(): List<ClientRequest> = read<ClientRequests>(url("Trainers/requests", "PageSize" to COACHES)).items

    suspend fun answerClient(relationship: String, accept: Boolean) {
        send(post("Trainers/respond", MizanJson.encodeToString(AnswerClient(relationship, accept))))
    }

    suspend fun clientFood(client: String, date: LocalDate): ClientFood =
        read(url("Trainers/clients/$client/nutrition", "date" to date.toString()))

    suspend fun clientWorkouts(client: String, count: Int): WorkoutPage =
        read(url("Trainers/clients/$client/workouts", "page" to "1", "pageSize" to count.toString()))

    /** The plan is a draft that the client accepts or declines. */
    suspend fun createClientPlan(client: String, plan: NewMealPlan, key: String): String =
        create("Trainers/clients/$client/meal-plans", MizanJson.encodeToString(plan), key)

    suspend fun applyTemplateForClient(client: String, plan: ApplyTemplateForClient, key: String): String =
        create("Trainers/clients/$client/meal-plans/from-template", MizanJson.encodeToString(plan), key)

    suspend fun askAboutClient(client: String, threadId: String?, message: String, key: String): ClientAnswer = decodeAnswer(
        send(post("Ai/clients/$client/ask", MizanJson.encodeToString(AskChat(threadId, message))).header(IDEMPOTENCY_KEY, key), conversing),
    )

    /** The newest messages, or those from just before the message [before]. */
    suspend fun conversation(relationship: String, before: String? = null): Conversation =
        read(if (before == null) url("Chat/$relationship") else url("Chat/$relationship", "before" to before))

    /** The person has the conversation on screen: its notice is read, and new messages send none meanwhile. */
    suspend fun lookAt(relationship: String) {
        send(post("Chat/$relationship/look", ""))
    }

    suspend fun sendMessage(conversation: String, text: String, key: String) {
        send(post("Chat/send", MizanJson.encodeToString(SendMessage(conversation, text))).header(IDEMPOTENCY_KEY, key))
    }

    /** Null for someone who has not joined. */
    suspend fun socialProfile(): SocialProfile? = try {
        read<SocialProfile>(url("Social/profile"))
    } catch (e: ApiException) {
        if (e.status == 404) null else throw e
    }

    suspend fun saveSocialProfile(profile: SaveSocialProfile) {
        send(post("Social/profile", MizanJson.encodeToString(profile)))
    }

    suspend fun deleteSocialProfile() {
        send(Request.Builder().url(url("Social/profile")).delete())
    }

    /** The old private link stops working. */
    suspend fun newShareLink() {
        send(post("Social/profile/rotate-token", "{}"))
    }

    /** Those who follow the person, and those who ask to. */
    suspend fun followers(): List<Follow> = read(url("Social/follows", "direction" to "in"))

    suspend fun following(): List<Follow> = read(url("Social/follows", "direction" to "out"))

    suspend fun askToFollow(token: String) {
        send(post("Social/follows", MizanJson.encodeToString(AskToFollow(token))))
    }

    suspend fun answerFollow(id: String, accept: Boolean) {
        send(post("Social/follows/$id/respond", MizanJson.encodeToString(AnswerFollow(accept))))
    }

    /** Ends it from either side. */
    suspend fun endFollow(id: String) {
        send(Request.Builder().url(url("Social/follows/$id")).delete())
    }

    /** The newest posts of the person and those they follow. */
    suspend fun feed(page: Int): Feed = read(url("Social/feed", "page" to page, "pageSize" to POSTS))

    suspend fun deletePost(id: String) {
        send(Request.Builder().url(url("Social/feed/$id")).delete())
    }

    suspend fun react(post: String, emoji: String) {
        send(post("Social/feed/$post/reactions", MizanJson.encodeToString(React(emoji))))
    }

    suspend fun takeReactionBack(post: String, emoji: String) {
        send(Request.Builder().url(url("Social/feed/$post/reactions", "emoji" to emoji)).delete())
    }

    suspend fun comment(post: String, text: String, key: String) {
        send(post("Social/feed/$post/comments", MizanJson.encodeToString(WriteComment(text))).header(IDEMPOTENCY_KEY, key))
    }

    suspend fun deleteComment(id: String) {
        send(Request.Builder().url(url("Social/comments/$id")).delete())
    }

    suspend fun report(report: ReportContent, key: String) {
        send(post("Social/reports", MizanJson.encodeToString(report)).header(IDEMPOTENCY_KEY, key))
    }

    suspend fun notices(page: Int): NoticePage = read(url("Notifications", "page" to page, "pageSize" to NOTICES))

    suspend fun unreadNotices(): Int = read<UnreadNotices>(url("Notifications/unread-count")).unreadCount

    suspend fun readNotice(id: String) {
        send(post("Notifications/$id/read", "{}"))
    }

    suspend fun readAllNotices() {
        send(post("Notifications/read-all", "{}"))
    }

    suspend fun noticeChoices(): NoticeChoices = read(url("Notifications/preferences"))

    suspend fun changeNoticeChoices(change: ChangeNoticeChoices): NoticeChoices =
        decodeAnswer(send(put("Notifications/preferences", MizanJson.encodeToString(change))))

    suspend fun reminders(): ReminderPage = read(url("Reminders"))

    suspend fun createReminder(reminder: NewReminder, key: String): String =
        create("Reminders", MizanJson.encodeToString(reminder), key)

    suspend fun changeReminder(id: String, change: ChangeReminder) {
        send(put("Reminders/$id", MizanJson.encodeToString(change)))
    }

    suspend fun deleteReminder(id: String) {
        send(Request.Builder().url(url("Reminders/$id")).delete())
    }

    /** Registering the same token again only refreshes it. */
    suspend fun registerDevice(token: String, name: String): Device =
        decodeAnswer(send(post("Devices", MizanJson.encodeToString(RegisterDevice(token, "android", name.take(100))))))

    suspend fun unregisterDevice(id: String) {
        send(Request.Builder().url(url("Devices/$id")).delete())
    }

    private suspend inline fun <reified T> read(url: HttpUrl): T =
        decodeAnswer(send(Request.Builder().url(url)))

    private fun post(path: String, json: String) =
        Request.Builder().url(url(path)).post(json.toRequestBody(JSON_TYPE))

    /** Makes one thing, whose id is the answer. */
    private suspend fun create(path: String, json: String, key: String): String =
        decodeAnswer<CreatedId>(send(post(path, json).header(IDEMPOTENCY_KEY, key))).id

    private fun put(path: String, json: String) =
        Request.Builder().url(url(path)).put(json.toRequestBody(JSON_TYPE))

    private fun url(path: String, vararg query: Pair<String, Any>): HttpUrl =
        base.newBuilder().addPathSegments(path).apply {
            query.forEach { (name, value) -> addQueryParameter(name, value.toString()) }
        }.build()

    private suspend fun send(request: Request.Builder, client: OkHttpClient = http): String =
        sendForBytes(request, client).decodeToString()

    private suspend fun sendForBytes(request: Request.Builder, client: OkHttpClient): ByteArray {
        val token = auth.accessToken()
        val first = attempt(request, token, client)
        // The token can end early, for example when its key is rotated on the server.
        val answer = if (first.status == 401) attempt(request, auth.replace(token), client) else first
        if (answer.status !in 200..299) throw ApiException.from(answer.status, answer.body.decodeToString())
        return answer.body
    }

    private suspend fun attempt(request: Request.Builder, token: String, client: OkHttpClient): Answer =
        client.newCall(request.header("Authorization", "Bearer $token").build()).await().use { response ->
            Answer(response.code, withContext(io) { response.body.bytes() })
        }

    private class Answer(val status: Int, val body: ByteArray)

    private companion object {
        /** Of each kind, so that foods stay within reach below the recipes. */
        const val RESULTS = 12

        /** On each page. */
        const val NOTICES = 30
        const val COACHES = 100
        const val POSTS = 30

        /** More than there are. */
        const val ALL_BADGES = 100
        const val IDEMPOTENCY_KEY = "Idempotency-Key"
        val JSON_TYPE = "application/json".toMediaType()
        val JPEG_TYPE = "image/jpeg".toMediaType()
        val ASSISTANT_TIMEOUT: Duration = Duration.ofSeconds(60)
        val CHAT_TIMEOUT: Duration = Duration.ofMinutes(3)
    }
}
