using Microsoft.EntityFrameworkCore;
using Mizan.Domain.Entities;

namespace Mizan.Application.Interfaces;

public interface IMizanDbContext
{
    // Identity, owned by this backend since v2 (docs/ARCHITECTURE.md#identity)
    DbSet<User> Users { get; }
    DbSet<UserRoleGrant> UserRoleGrants { get; }
    DbSet<UserSession> UserSessions { get; }
    DbSet<UserToken> UserTokens { get; }
    DbSet<TelegramLink> TelegramLinks { get; }
    DbSet<ExternalLogin> ExternalLogins { get; }

    // Business tables (managed by backend)
    DbSet<Household> Households { get; }
    DbSet<HouseholdMember> HouseholdMembers { get; }
    DbSet<HouseholdInvitation> HouseholdInvitations { get; }
    DbSet<UserHouseholdPreference> UserHouseholdPreferences { get; }
    DbSet<Food> Foods { get; }
    DbSet<Recipe> Recipes { get; }
    DbSet<RecipeIngredient> RecipeIngredients { get; }
    DbSet<RecipeSource> RecipeSources { get; }
    DbSet<FavoriteRecipe> FavoriteRecipes { get; }
    DbSet<AuditLog> AuditLogs { get; }
    DbSet<FoodDiaryEntry> FoodDiaryEntries { get; }
    DbSet<DrinkEntry> DrinkEntries { get; }
    DbSet<MealPlan> MealPlans { get; }
    DbSet<PlanEntry> PlanEntries { get; }
    DbSet<PrepSession> PrepSessions { get; }
    DbSet<ShoppingList> ShoppingLists { get; }
    DbSet<ShoppingListItem> ShoppingListItems { get; }
    DbSet<PriceRegion> PriceRegions { get; }
    DbSet<PriceSource> PriceSources { get; }
    DbSet<PriceSourceAlias> PriceSourceAliases { get; }
    DbSet<FoodPrice> FoodPrices { get; }
    DbSet<FoodPurchase> FoodPurchases { get; }
    DbSet<PriceReport> PriceReports { get; }
    DbSet<AdminNeedDismissal> AdminNeedDismissals { get; }
    DbSet<UserGoal> UserGoals { get; }
    DbSet<GoalProgress> GoalProgress { get; }
    DbSet<Exercise> Exercises { get; }
    DbSet<Workout> Workouts { get; }
    DbSet<WorkoutExercise> WorkoutExercises { get; }
    DbSet<ExerciseSet> ExerciseSets { get; }
    DbSet<WorkoutTemplate> WorkoutTemplates { get; }
    DbSet<WorkoutTemplateExercise> WorkoutTemplateExercises { get; }
    DbSet<WorkoutDraft> WorkoutDrafts { get; }
    DbSet<BodyMeasurement> BodyMeasurements { get; }
    DbSet<TrainerClientRelationship> TrainerClientRelationships { get; }
    DbSet<ChatConversation> ChatConversations { get; }
    DbSet<ChatMessage> ChatMessages { get; }
    DbSet<Achievement> Achievements { get; }
    DbSet<UserAchievement> UserAchievements { get; }
    DbSet<Streak> Streaks { get; }
    DbSet<Notification> Notifications { get; }
    DbSet<NotificationPreference> NotificationPreferences { get; }
    DbSet<NotificationSchedule> NotificationSchedules { get; }
    DbSet<SocialProfile> SocialProfiles { get; }
    DbSet<Follow> Follows { get; }
    DbSet<FeedItem> FeedItems { get; }
    DbSet<FeedReaction> FeedReactions { get; }
    DbSet<FeedComment> FeedComments { get; }
    DbSet<ContentReport> ContentReports { get; }
    DbSet<UserActivityCounters> UserActivityCounters { get; }
    DbSet<OutboxJob> OutboxJobs { get; }
    DbSet<TelegramUpdate> TelegramUpdates { get; }
    DbSet<AiChatThread> AiChatThreads { get; }
    DbSet<AiChatMessage> AiChatMessages { get; }
    DbSet<UserAiConsent> UserAiConsents { get; }
    DbSet<AiUsageLog> AiUsageLogs { get; }
    DbSet<AiPrompt> AiPrompts { get; }
    DbSet<AiPromptVersion> AiPromptVersions { get; }
    DbSet<AiEvalCase> AiEvalCases { get; }
    DbSet<AiEvalRun> AiEvalRuns { get; }
    DbSet<McpUsageLog> McpUsageLogs { get; }
    DbSet<OAuthClient> OAuthClients { get; }
    DbSet<OAuthGrant> OAuthGrants { get; }
    DbSet<OAuthAuthorizationRequest> OAuthAuthorizationRequests { get; }
    DbSet<OAuthToken> OAuthTokens { get; }
    DbSet<McpTask> McpTasks { get; }
    DbSet<PendingToolAction> PendingToolActions { get; }
    DbSet<PhotoUpload> PhotoUploads { get; }
    DbSet<IdempotencyKey> IdempotencyKeys { get; }
    DbSet<DeletedRecord> DeletedRecords { get; }
    DbSet<DeviceToken> DeviceTokens { get; }

    // Administration: the email log, the contact inbox and support notes
    DbSet<EmailMessage> EmailMessages { get; }
    DbSet<Announcement> Announcements { get; }
    DbSet<ContactSubmission> ContactSubmissions { get; }
    DbSet<SupportNote> SupportNotes { get; }

    // Billing
    DbSet<Subscription> Subscriptions { get; }
    DbSet<PaddleWebhookEvent> PaddleWebhookEvents { get; }
    DbSet<RecipeNutritionSnapshot> RecipeNutritionSnapshots { get; }
    DbSet<BillingPlan> BillingPlans { get; }
    DbSet<BillingDiscount> BillingDiscounts { get; }

    // Platform administration
    DbSet<FeatureFlag> FeatureFlags { get; }
    DbSet<FeatureFlagOverride> FeatureFlagOverrides { get; }
    DbSet<UsageLimitOverride> UsageLimitOverrides { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Gives the records added since the last save their slugs now (#279), for a link built before the save.
    /// Saving does the same for any record still without one.
    /// </summary>
    Task AssignSlugsAsync(CancellationToken cancellationToken = default);
    Task<T> ExecuteInTransactionAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken cancellationToken = default);

    /// <summary>
    /// <paramref name="foods"/> whose name or brand contains <paramref name="term"/>, ignoring case. On
    /// PostgreSQL this is <c>ILIKE '%term%'</c>, which the trigram indexes on both columns serve; the term's
    /// own <c>%</c>, <c>_</c> and <c>\</c> match themselves.
    /// </summary>
    IQueryable<Food> FoodsMatching(IQueryable<Food> foods, string term);

    /// <summary>
    /// Loads a household and, inside a transaction on PostgreSQL, holds its row
    /// with FOR UPDATE. Inserting a member, invitation, list or plan that
    /// references it waits for that lock, so a caller's checks stay true until
    /// it commits.
    /// </summary>
    Task<Household?> LockHouseholdAsync(Guid householdId, CancellationToken cancellationToken = default);

    /// <summary>
    /// Inside a transaction on PostgreSQL, waits until no other request holds this lock for the same person. Two meals
    /// logged at once both see that a badge or a streak is missing; the one that waits must look again before it adds it.
    /// </summary>
    Task LockRewardsAsync(Guid userId, CancellationToken cancellationToken = default);
}
