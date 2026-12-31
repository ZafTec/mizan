using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Mizan.Application.Commands;
using Mizan.Application.Interfaces;
using Mizan.Domain;
using Mizan.Domain.Entities;
using Mizan.Domain.Nutrition;
using Mizan.Domain.Pricing;
using Mizan.Domain.Recipes;

namespace Mizan.Infrastructure.Data;

public class MizanDbContext : DbContext, IMizanDbContext, IDataProtectionKeyContext
{
    public MizanDbContext(DbContextOptions<MizanDbContext> options) : base(options)
    {
    }

    // BetterAuth core tables (managed by frontend Drizzle)
    // User is read-only for backend (excluded from migrations via SetIsTableExcludedFromMigrations)
    public DbSet<User> Users => Set<User>();
    public DbSet<UserRoleGrant> UserRoleGrants => Set<UserRoleGrant>();
    public DbSet<UserSession> UserSessions => Set<UserSession>();
    public DbSet<UserToken> UserTokens => Set<UserToken>();
    public DbSet<TelegramLink> TelegramLinks => Set<TelegramLink>();
    public DbSet<ExternalLogin> ExternalLogins => Set<ExternalLogin>();
    // Account, Session, Jwk, Verification - REMOVED (managed entirely by frontend)

    // Household/Organization
    public DbSet<Household> Households => Set<Household>();
    public DbSet<HouseholdMember> HouseholdMembers => Set<HouseholdMember>();
    public DbSet<HouseholdInvitation> HouseholdInvitations => Set<HouseholdInvitation>();
    public DbSet<UserHouseholdPreference> UserHouseholdPreferences => Set<UserHouseholdPreference>();

    // Food & Nutrition
    public DbSet<Food> Foods => Set<Food>();
    public DbSet<Recipe> Recipes => Set<Recipe>();
    public DbSet<RecipeSource> RecipeSources => Set<RecipeSource>();
    public DbSet<RecipeIngredient> RecipeIngredients => Set<RecipeIngredient>();
    public DbSet<FavoriteRecipe> FavoriteRecipes => Set<FavoriteRecipe>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<FoodDiaryEntry> FoodDiaryEntries => Set<FoodDiaryEntry>();

    // Meal Planning
    public DbSet<MealPlan> MealPlans => Set<MealPlan>();
    public DbSet<PlanEntry> PlanEntries => Set<PlanEntry>();
    public DbSet<PrepSession> PrepSessions => Set<PrepSession>();
    public DbSet<ShoppingList> ShoppingLists => Set<ShoppingList>();
    public DbSet<ShoppingListItem> ShoppingListItems => Set<ShoppingListItem>();

    // Goals
    public DbSet<UserGoal> UserGoals => Set<UserGoal>();
    public DbSet<GoalProgress> GoalProgress => Set<GoalProgress>();

    // Fitness
    public DbSet<Exercise> Exercises => Set<Exercise>();
    public DbSet<Workout> Workouts => Set<Workout>();
    public DbSet<WorkoutExercise> WorkoutExercises => Set<WorkoutExercise>();
    public DbSet<ExerciseSet> ExerciseSets => Set<ExerciseSet>();
    public DbSet<WorkoutTemplate> WorkoutTemplates => Set<WorkoutTemplate>();
    public DbSet<WorkoutTemplateExercise> WorkoutTemplateExercises => Set<WorkoutTemplateExercise>();
    public DbSet<WorkoutDraft> WorkoutDrafts => Set<WorkoutDraft>();
    public DbSet<DrinkEntry> DrinkEntries => Set<DrinkEntry>();
    public DbSet<BodyMeasurement> BodyMeasurements => Set<BodyMeasurement>();

    // Trainer/Client
    public DbSet<TrainerClientRelationship> TrainerClientRelationships => Set<TrainerClientRelationship>();
    public DbSet<ChatConversation> ChatConversations => Set<ChatConversation>();
    public DbSet<ChatMessage> ChatMessages => Set<ChatMessage>();

    // Gamification
    public DbSet<Achievement> Achievements => Set<Achievement>();
    public DbSet<UserAchievement> UserAchievements => Set<UserAchievement>();
    public DbSet<Streak> Streaks => Set<Streak>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<NotificationPreference> NotificationPreferences => Set<NotificationPreference>();
    public DbSet<NotificationSchedule> NotificationSchedules => Set<NotificationSchedule>();

    // Social
    public DbSet<SocialProfile> SocialProfiles => Set<SocialProfile>();
    public DbSet<Follow> Follows => Set<Follow>();
    public DbSet<FeedItem> FeedItems => Set<FeedItem>();
    public DbSet<FeedReaction> FeedReactions => Set<FeedReaction>();
    public DbSet<FeedComment> FeedComments => Set<FeedComment>();
    public DbSet<ContentReport> ContentReports => Set<ContentReport>();

    // AI
    public DbSet<UserActivityCounters> UserActivityCounters => Set<UserActivityCounters>();
    public DbSet<OutboxJob> OutboxJobs => Set<OutboxJob>();
    public DbSet<TelegramUpdate> TelegramUpdates => Set<TelegramUpdate>();
    public DbSet<AiChatThread> AiChatThreads => Set<AiChatThread>();
    public DbSet<AiChatMessage> AiChatMessages => Set<AiChatMessage>();
    public DbSet<UserAiConsent> UserAiConsents => Set<UserAiConsent>();
    public DbSet<AiUsageLog> AiUsageLogs => Set<AiUsageLog>();
    public DbSet<AiPrompt> AiPrompts => Set<AiPrompt>();
    public DbSet<AiPromptVersion> AiPromptVersions => Set<AiPromptVersion>();
    public DbSet<AiEvalCase> AiEvalCases => Set<AiEvalCase>();
    public DbSet<AiEvalRun> AiEvalRuns => Set<AiEvalRun>();

    // MCP Integration
    public DbSet<McpUsageLog> McpUsageLogs => Set<McpUsageLog>();
    public DbSet<OAuthClient> OAuthClients => Set<OAuthClient>();
    public DbSet<OAuthGrant> OAuthGrants => Set<OAuthGrant>();
    public DbSet<OAuthAuthorizationRequest> OAuthAuthorizationRequests => Set<OAuthAuthorizationRequest>();
    public DbSet<OAuthToken> OAuthTokens => Set<OAuthToken>();
    public DbSet<McpTask> McpTasks => Set<McpTask>();
    public DbSet<PendingToolAction> PendingToolActions => Set<PendingToolAction>();
    public DbSet<PhotoUpload> PhotoUploads => Set<PhotoUpload>();
    public DbSet<IdempotencyKey> IdempotencyKeys => Set<IdempotencyKey>();
    public DbSet<DeletedRecord> DeletedRecords => Set<DeletedRecord>();
    public DbSet<DeviceToken> DeviceTokens => Set<DeviceToken>();
    public DbSet<EmailMessage> EmailMessages => Set<EmailMessage>();
    public DbSet<Announcement> Announcements => Set<Announcement>();
    public DbSet<ContactSubmission> ContactSubmissions => Set<ContactSubmission>();
    public DbSet<SupportNote> SupportNotes => Set<SupportNote>();
    public DbSet<PriceRegion> PriceRegions => Set<PriceRegion>();
    public DbSet<PriceSource> PriceSources => Set<PriceSource>();
    public DbSet<PriceSourceAlias> PriceSourceAliases => Set<PriceSourceAlias>();
    public DbSet<FoodPrice> FoodPrices => Set<FoodPrice>();
    public DbSet<FoodPurchase> FoodPurchases => Set<FoodPurchase>();
    public DbSet<PriceReport> PriceReports => Set<PriceReport>();
    public DbSet<AdminNeedDismissal> AdminNeedDismissals => Set<AdminNeedDismissal>();

    // Billing
    public DbSet<Subscription> Subscriptions => Set<Subscription>();
    public DbSet<PaddleWebhookEvent> PaddleWebhookEvents => Set<PaddleWebhookEvent>();
    public DbSet<RecipeNutritionSnapshot> RecipeNutritionSnapshots => Set<RecipeNutritionSnapshot>();
    public DbSet<BillingPlan> BillingPlans => Set<BillingPlan>();
    public DbSet<BillingDiscount> BillingDiscounts => Set<BillingDiscount>();

    // Runtime settings and the Data Protection key ring that encrypts their secrets
    // (docs/ADMIN.md#runtime-settings). Not on IMizanDbContext: Application reads settings through
    // IRuntimeSettings, which never hands it a decrypted secret.
    public DbSet<SystemSetting> SystemSettings => Set<SystemSetting>();
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    // Platform administration: feature flags and allowance overrides (docs/ADMIN.md)
    public DbSet<FeatureFlag> FeatureFlags => Set<FeatureFlag>();
    public DbSet<FeatureFlagOverride> FeatureFlagOverrides => Set<FeatureFlagOverride>();
    public DbSet<UsageLimitOverride> UsageLimitOverrides => Set<UsageLimitOverride>();

    public async Task<T> ExecuteInTransactionAsync<T>(Func<CancellationToken, Task<T>> operation, CancellationToken cancellationToken = default)
    {
        if (!Database.IsRelational() || Database.CurrentTransaction is not null)
        {
            return await operation(cancellationToken);
        }

        await using var transaction = await Database.BeginTransactionAsync(cancellationToken);
        try
        {
            var result = await operation(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            return result;
        }
        catch
        {
            await transaction.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public IQueryable<Food> FoodsMatching(IQueryable<Food> foods, string term)
    {
        if (!Database.IsNpgsql())
        {
            var lower = term.ToLowerInvariant();
            return foods.Where(f => f.Name.ToLower().Contains(lower) || (f.Brand != null && f.Brand.ToLower().Contains(lower)));
        }

        var pattern = "%" + term.Replace(@"\", @"\\").Replace("%", @"\%").Replace("_", @"\_") + "%";
        return foods.Where(f => EF.Functions.ILike(f.Name, pattern, @"\")
            || (f.Brand != null && EF.Functions.ILike(f.Brand, pattern, @"\")));
    }

    public async Task<Household?> LockHouseholdAsync(Guid householdId, CancellationToken cancellationToken = default)
    {
        if (!Database.IsRelational())
        {
            return await Households.FirstOrDefaultAsync(h => h.Id == householdId, cancellationToken);
        }

        return await Households
            .FromSql($"SELECT * FROM households WHERE id = {householdId} FOR UPDATE")
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task LockRewardsAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        if (!Database.IsNpgsql()) return;
        var key = $"rewards:{userId}";
        await Database.ExecuteSqlAsync($"SELECT pg_advisory_xact_lock(hashtextextended({key}, 0))", cancellationToken);
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        AssignSlugsAsync(sync: true, CancellationToken.None).GetAwaiter().GetResult();
        StampChanges();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        await AssignSlugsAsync(sync: false, cancellationToken);
        StampChanges();
        return await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    /// <summary>
    /// Gives each new record a page names by slug its slug (#279), whichever surface added it. A slug two new rows
    /// would share in one save goes to the first; the second gets a suffix.
    /// </summary>
    public Task AssignSlugsAsync(CancellationToken cancellationToken = default) => AssignSlugsAsync(sync: false, cancellationToken);

    private async Task AssignSlugsAsync(bool sync, CancellationToken cancellationToken)
    {
        var added = ChangeTracker.Entries()
            .Where(e => e.State == EntityState.Added && e.Entity is ISlugged { Slug.Length: 0 })
            .Select(e => (ISlugged)e.Entity)
            .ToList();
        if (added.Count == 0) return;

        var claimed = new HashSet<(Type, string)>();
        foreach (var record in added)
        {
            var type = Model.FindEntityType(record.GetType())!.ClrType;
            record.Slug = await Slugs.PickAsync(record.SlugSource, record.SlugKind, async candidate =>
                claimed.Contains((type, candidate)) || await SlugTakenAsync(type, candidate, sync, cancellationToken));
            claimed.Add((type, record.Slug));
        }
    }

    private Task<bool> SlugTakenAsync(Type type, string slug, bool sync, CancellationToken cancellationToken) =>
        (Task<bool>)SlugTakenMethod.MakeGenericMethod(type).Invoke(this, [slug, sync, cancellationToken])!;

    private static readonly System.Reflection.MethodInfo SlugTakenMethod =
        typeof(MizanDbContext).GetMethod(nameof(SlugTaken), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!;

    private Task<bool> SlugTaken<T>(string slug, bool sync, CancellationToken cancellationToken) where T : class, ISlugged
    {
        var query = Set<T>().IgnoreQueryFilters().Where(e => e.Slug == slug);
        return sync ? Task.FromResult(query.Any()) : query.AnyAsync(cancellationToken);
    }

    private static readonly IReadOnlyDictionary<Type, string> TombstoneTypes = new Dictionary<Type, string>
    {
        [typeof(FoodDiaryEntry)] = DeletedRecord.DiaryEntry,
        [typeof(Workout)] = DeletedRecord.Workout,
        [typeof(BodyMeasurement)] = DeletedRecord.BodyMeasurement,
        [typeof(DrinkEntry)] = DeletedRecord.Drink,
    };

    /// <summary>
    /// What lets an app ask "what changed since I last looked". Every saved change to a tracked record stamps
    /// its UpdatedAt, a delete leaves a tombstone, and a change to the exercises of a workout counts as a
    /// change to the workout, since that is the thing the app holds a copy of.
    /// </summary>
    private void StampChanges()
    {
        var now = DateTime.UtcNow;
        var bumpWorkouts = new HashSet<Guid>();

        foreach (var entry in ChangeTracker.Entries().ToList())
        {
            if (entry.Entity is IChangeTracked tracked)
            {
                if (entry.State is EntityState.Added or EntityState.Modified)
                {
                    tracked.UpdatedAt = now;
                }
                else if (entry.State == EntityState.Deleted && TombstoneTypes.TryGetValue(entry.Entity.GetType(), out var type))
                {
                    DeletedRecords.Add(new DeletedRecord
                    {
                        Id = Guid.NewGuid(),
                        UserId = tracked.UserId,
                        EntityType = type,
                        EntityId = tracked.Id,
                        DeletedAt = now,
                    });
                }
            }
            else if (entry.Entity is WorkoutExercise exercise && entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            {
                bumpWorkouts.Add(exercise.WorkoutId);
            }
        }

        foreach (var id in bumpWorkouts)
        {
            var workout = Workouts.Local.FirstOrDefault(w => w.Id == id);
            if (workout is not null && Entry(workout).State is EntityState.Deleted) continue;

            if (workout is null)
            {
                // Only the stamp is written; nothing else about the workout is loaded or touched.
                workout = new Workout { Id = id };
                Attach(workout);
            }

            workout.UpdatedAt = now;
            var state = Entry(workout).State;
            if (state is EntityState.Unchanged or EntityState.Modified) Entry(workout).Property(w => w.UpdatedAt).IsModified = true;
        }
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // Trigram indexes serve the food search's ILIKE '%term%' (FoodsMatching).
        modelBuilder.HasPostgresExtension("pg_trgm");

        // User configuration (READ-ONLY - managed by frontend Drizzle, excluded from backend migrations)
        // Roles an account holds beyond "user" (#211).
        modelBuilder.Entity<UserRoleGrant>(entity =>
        {
            entity.ToTable("user_roles");
            entity.HasKey(e => new { e.UserId, e.Role });
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.Role).HasColumnName("role").HasMaxLength(20);
        });

        modelBuilder.Entity<User>(entity =>
        {
            entity.ToTable("users");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Email).HasColumnName("email");
            entity.Property(e => e.EmailVerified).HasColumnName("email_verified");
            entity.Property(e => e.Name).HasColumnName("name");
            entity.Property(e => e.Image).HasColumnName("image");
            entity.Property(e => e.TimeZoneId).HasColumnName("time_zone_id").HasMaxLength(64);
            entity.Property(e => e.WaterTargetMl).HasColumnName("water_target_ml");
            entity.Property(e => e.PriceRegionCode).HasColumnName("price_region_code").HasMaxLength(16);
            entity.Property(e => e.ThemePreference).HasColumnName("theme_preference");
            entity.Property(e => e.CompactMode).HasColumnName("compact_mode");
            entity.Property(e => e.ReduceAnimations).HasColumnName("reduce_animations");
            entity.Property(e => e.NotifyByTelegram).HasColumnName("notify_by_telegram");
            entity.Property(e => e.QuietHoursStart).HasColumnName("quiet_hours_start");
            entity.Property(e => e.QuietHoursEnd).HasColumnName("quiet_hours_end");
            entity.Property(e => e.Role).HasColumnName("role");
            entity.Ignore(e => e.Roles);
            entity.HasMany(e => e.RoleGrants).WithOne(g => g.User).HasForeignKey(g => g.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.Property(e => e.Banned).HasColumnName("banned");
            entity.Property(e => e.BanReason).HasColumnName("ban_reason");
            entity.Property(e => e.BanExpires).HasColumnName("ban_expires");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.PasswordHash).HasColumnName("password_hash");
            entity.Property(e => e.AccessFailedCount).HasColumnName("access_failed_count").HasDefaultValue(0);
            entity.Property(e => e.LockoutEnd).HasColumnName("lockout_end");
            entity.HasIndex(e => e.Email).IsUnique();
        });

        modelBuilder.Entity<UserAiConsent>(entity =>
        {
            entity.ToTable("user_ai_consents");
            entity.HasKey(e => e.UserId);
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.Enabled).HasColumnName("enabled").HasDefaultValue(false);
            entity.Property(e => e.ShareNutrition).HasColumnName("share_nutrition").HasDefaultValue(false);
            entity.Property(e => e.ShareTraining).HasColumnName("share_training").HasDefaultValue(false);
            entity.Property(e => e.ShareBody).HasColumnName("share_body").HasDefaultValue(false);
            entity.Property(e => e.AllowWrites).HasColumnName("allow_writes").HasDefaultValue(false);
            entity.Property(e => e.WriteNutrition).HasColumnName("write_nutrition").HasDefaultValue(false);
            entity.Property(e => e.WriteTraining).HasColumnName("write_training").HasDefaultValue(false);
            entity.Property(e => e.WriteBody).HasColumnName("write_body").HasDefaultValue(false);
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("NOW()");
            entity.HasOne(e => e.User).WithOne()
                .HasForeignKey<UserAiConsent>(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AiUsageLog>(entity =>
        {
            entity.ToTable("ai_usage_logs");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.HouseholdId).HasColumnName("household_id");
            entity.Property(e => e.Feature).HasColumnName("feature").HasMaxLength(64).IsRequired();
            entity.Property(e => e.Model).HasColumnName("model").HasMaxLength(128).IsRequired();
            entity.Property(e => e.PromptTokens).HasColumnName("prompt_tokens");
            entity.Property(e => e.CompletionTokens).HasColumnName("completion_tokens");
            entity.Property(e => e.EstimatedCostMicros).HasColumnName("estimated_cost_micros");
            entity.Property(e => e.PromptVersionId).HasColumnName("prompt_version_id");
            entity.Property(e => e.LatencyMs).HasColumnName("latency_ms");
            entity.Property(e => e.Outcome).HasColumnName("outcome").HasConversion<int>();
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.Ignore(e => e.TotalTokens);
            // The two questions this table is asked: what has one user spent
            // this period, and what has everyone spent today.
            entity.HasIndex(e => new { e.UserId, e.CreatedAt });
            entity.HasIndex(e => e.CreatedAt);
            entity.HasOne(e => e.User).WithMany()
                .HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AiPrompt>(entity =>
        {
            entity.ToTable("ai_prompts");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.Key).HasColumnName("key").HasMaxLength(64).IsRequired();
            entity.Property(e => e.Description).HasColumnName("description").HasMaxLength(512);
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.HasIndex(e => e.Key).IsUnique();
        });

        modelBuilder.Entity<AiPromptVersion>(entity =>
        {
            entity.ToTable("ai_prompt_versions");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.PromptId).HasColumnName("prompt_id");
            entity.Property(e => e.Version).HasColumnName("version");
            entity.Property(e => e.Body).HasColumnName("body").IsRequired();
            entity.Property(e => e.SoftPolicy).HasColumnName("soft_policy").HasColumnType("jsonb").HasDefaultValue("{}");
            entity.Property(e => e.Status).HasColumnName("status").HasConversion<int>();
            entity.Property(e => e.AuthorId).HasColumnName("author_id");
            entity.Property(e => e.Notes).HasColumnName("notes").HasMaxLength(1024);
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.PublishedAt).HasColumnName("published_at");
            entity.HasIndex(e => new { e.PromptId, e.Version }).IsUnique();
            // One published version per key at a time. The database enforces it
            // rather than the command hoping to be the only writer.
            entity.HasIndex(e => e.PromptId)
                .IsUnique()
                .HasFilter("status = 1")
                .HasDatabaseName("ix_ai_prompt_versions_one_published");
            entity.HasOne(e => e.Prompt).WithMany(p => p.Versions)
                .HasForeignKey(e => e.PromptId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AiEvalCase>(entity =>
        {
            entity.ToTable("ai_eval_cases");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.PromptKey).HasColumnName("prompt_key").HasMaxLength(64).IsRequired();
            entity.Property(e => e.Name).HasColumnName("name").HasMaxLength(255).IsRequired();
            entity.Property(e => e.Input).HasColumnName("input").IsRequired();
            entity.Property(e => e.Context).HasColumnName("context");
            entity.Property(e => e.Assertions).HasColumnName("assertions").HasColumnType("jsonb").HasDefaultValue("{}");
            entity.Property(e => e.IsAdversarial).HasColumnName("is_adversarial").HasDefaultValue(false);
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.HasIndex(e => e.PromptKey);
        });

        modelBuilder.Entity<AiEvalRun>(entity =>
        {
            entity.ToTable("ai_eval_runs");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.VersionId).HasColumnName("version_id");
            entity.Property(e => e.CaseId).HasColumnName("case_id");
            entity.Property(e => e.Outcome).HasColumnName("outcome").HasConversion<int>();
            entity.Property(e => e.SchemaValid).HasColumnName("schema_valid");
            entity.Property(e => e.Output).HasColumnName("output");
            entity.Property(e => e.FailureReason).HasColumnName("failure_reason").HasMaxLength(1024);
            entity.Property(e => e.PromptTokens).HasColumnName("prompt_tokens");
            entity.Property(e => e.CompletionTokens).HasColumnName("completion_tokens");
            entity.Property(e => e.CostMicros).HasColumnName("cost_micros");
            entity.Property(e => e.LatencyMs).HasColumnName("latency_ms");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.HasIndex(e => e.VersionId);
            entity.HasOne(e => e.Version).WithMany()
                .HasForeignKey(e => e.VersionId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Case).WithMany()
                .HasForeignKey(e => e.CaseId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<UserSession>(entity =>
        {
            entity.ToTable("user_sessions");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.TokenHash).HasColumnName("token_hash").HasMaxLength(64).IsRequired();
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.ExpiresAt).HasColumnName("expires_at");
            entity.Property(e => e.LastSeenAt).HasColumnName("last_seen_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.IpAddress).HasColumnName("ip_address").HasMaxLength(64);
            entity.Property(e => e.UserAgent).HasColumnName("user_agent").HasMaxLength(512);
            entity.Property(e => e.ImpersonatorId).HasColumnName("impersonator_id");
            entity.HasIndex(e => e.TokenHash).IsUnique();
            entity.HasIndex(e => e.ImpersonatorId);
            entity.HasIndex(e => e.UserId);
            entity.HasOne(e => e.User).WithMany(u => u.Sessions)
                .HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<UserToken>(entity =>
        {
            entity.ToTable("user_tokens");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.Purpose).HasColumnName("purpose").HasConversion<int>();
            entity.Property(e => e.TokenHash).HasColumnName("token_hash").HasMaxLength(64).IsRequired();
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.ExpiresAt).HasColumnName("expires_at");
            entity.Property(e => e.ConsumedAt).HasColumnName("consumed_at");
            entity.HasIndex(e => e.TokenHash).IsUnique();
            entity.HasIndex(e => new { e.UserId, e.Purpose });
            entity.HasOne(e => e.User).WithMany(u => u.Tokens)
                .HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TelegramLink>(entity =>
        {
            entity.ToTable("telegram_links");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.TelegramUserId).HasColumnName("telegram_user_id");
            entity.Property(e => e.TelegramUsername).HasColumnName("telegram_username").HasMaxLength(64);
            entity.Property(e => e.LinkedAt).HasColumnName("linked_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.LastSeenAt).HasColumnName("last_seen_at");

            // Unique on both sides. One Mizan account cannot have two chats
            // logging into it, and one chat cannot be attached to two accounts.
            entity.HasIndex(e => e.UserId).IsUnique();
            entity.HasIndex(e => e.TelegramUserId).IsUnique();

            entity.HasOne(e => e.User).WithMany()
                .HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ExternalLogin>(entity =>
        {
            entity.ToTable("external_logins");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.Provider).HasColumnName("provider").HasMaxLength(32).IsRequired();
            entity.Property(e => e.ProviderKey).HasColumnName("provider_key").HasMaxLength(255).IsRequired();
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.HasIndex(e => new { e.Provider, e.ProviderKey }).IsUnique();
            entity.HasOne(e => e.User).WithMany(u => u.ExternalLogins)
                .HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        // Household configuration
        modelBuilder.Entity<Household>(entity =>
        {
            entity.ToTable("households");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.Name).HasColumnName("name").HasMaxLength(255).IsRequired();
            entity.Property(e => e.CreatedBy).HasColumnName("created_by");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
        });

        // HouseholdMember configuration
        modelBuilder.Entity<HouseholdMember>(entity =>
        {
            entity.ToTable("household_members");
            entity.HasKey(e => new { e.HouseholdId, e.UserId });
            entity.Property(e => e.HouseholdId).HasColumnName("household_id");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.Role).HasColumnName("role").HasMaxLength(20).HasDefaultValue("member");
            entity.Property(e => e.CanEditRecipes).HasColumnName("can_edit_recipes").HasDefaultValue(true);
            entity.Property(e => e.CanEditShoppingList).HasColumnName("can_edit_shopping_list").HasDefaultValue(true);
            entity.Property(e => e.JoinedAt).HasColumnName("joined_at").HasDefaultValueSql("NOW()");
            entity.HasOne(e => e.Household).WithMany(h => h.Members).HasForeignKey(e => e.HouseholdId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.User).WithMany(u => u.HouseholdMemberships).HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        // HouseholdInvitation configuration
        modelBuilder.Entity<HouseholdInvitation>(entity =>
        {
            entity.ToTable("household_invitations");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.HouseholdId).HasColumnName("household_id");
            entity.Property(e => e.InvitedUserId).HasColumnName("invited_user_id");
            entity.Property(e => e.InvitedByUserId).HasColumnName("invited_by_user_id");
            entity.Property(e => e.Role).HasColumnName("role").HasMaxLength(20).HasDefaultValue("member");
            entity.Property(e => e.Status).HasColumnName("status").HasMaxLength(20).HasDefaultValue("pending");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.ExpiresAt).HasColumnName("expires_at");
            entity.Property(e => e.RespondedAt).HasColumnName("responded_at");
            entity.HasOne(e => e.Household).WithMany().HasForeignKey(e => e.HouseholdId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.InvitedUser).WithMany().HasForeignKey(e => e.InvitedUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.InvitedBy).WithMany().HasForeignKey(e => e.InvitedByUserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(e => new { e.HouseholdId, e.InvitedUserId, e.Status });
            entity.HasIndex(e => new { e.InvitedUserId, e.Status });
        });

        // UserHouseholdPreference configuration (per-user active household, backend-owned)
        modelBuilder.Entity<UserHouseholdPreference>(entity =>
        {
            entity.ToTable("user_household_preferences");
            entity.HasKey(e => e.UserId);
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.ActiveHouseholdId).HasColumnName("active_household_id");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("NOW()");
            entity.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.ActiveHousehold).WithMany().HasForeignKey(e => e.ActiveHouseholdId).OnDelete(DeleteBehavior.SetNull);
        });

        // Food configuration
        modelBuilder.Entity<Food>(entity =>
        {
            entity.ToTable("foods");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.SourceRecipeId).HasColumnName("source_recipe_id");
            entity.Property(e => e.Name).HasColumnName("name").HasMaxLength(255).IsRequired();
            entity.Property(e => e.Brand).HasColumnName("brand").HasMaxLength(255);
            entity.Property(e => e.Barcode).HasColumnName("barcode").HasMaxLength(100);
            entity.Property(e => e.ServingSize).HasColumnName("serving_size").HasPrecision(10, 2).HasDefaultValue(100m);
            entity.Property(e => e.ServingUnit).HasColumnName("serving_unit").HasMaxLength(50).HasDefaultValue("g");
            entity.Property(e => e.CaloriesPer100g).HasColumnName("calories_per_100g").HasPrecision(8, 2);
            entity.Property(e => e.ProteinPer100g).HasColumnName("protein_per_100g").HasPrecision(8, 2);
            entity.Property(e => e.CarbsPer100g).HasColumnName("carbs_per_100g").HasPrecision(8, 2);
            entity.Property(e => e.FatPer100g).HasColumnName("fat_per_100g").HasPrecision(8, 2);
            entity.Property(e => e.FiberPer100g).HasColumnName("fiber_per_100g").HasPrecision(8, 2);
            entity.Property(e => e.SugarPer100g).HasColumnName("sugar_per_100g").HasPrecision(8, 2);
            entity.Property(e => e.SodiumPer100g).HasColumnName("sodium_per_100g").HasPrecision(8, 2);
            entity.Property(e => e.ProteinCalorieRatio).HasColumnName("protein_calorie_ratio").HasPrecision(8, 2);
            entity.Property(e => e.IsVerified).HasColumnName("is_verified").HasDefaultValue(false);
            entity.HasIndex(e => e.UserId).HasDatabaseName("ix_foods_user_id");
            entity.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.SourceRecipe).WithMany().HasForeignKey(e => e.SourceRecipeId).OnDelete(DeleteBehavior.SetNull);
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("NOW()");
            entity.HasIndex(e => e.Barcode);
            entity.HasIndex(e => e.Name).HasDatabaseName("ix_foods_name_trgm").HasMethod("gin").HasOperators("gin_trgm_ops");
            entity.HasIndex(e => e.Brand).HasDatabaseName("ix_foods_brand_trgm").HasMethod("gin").HasOperators("gin_trgm_ops");
        });

        // Recipe configuration
        modelBuilder.Entity<Recipe>(entity =>
        {
            entity.ToTable("recipes");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.HouseholdId).HasColumnName("household_id");
            entity.Property(e => e.Title).HasColumnName("title").HasMaxLength(255).IsRequired();
            entity.Property(e => e.Description).HasColumnName("description");
            entity.Property(e => e.Instructions).HasColumnName("instructions");
            entity.Property(e => e.Servings).HasColumnName("servings").HasDefaultValue(1);
            entity.Property(e => e.IsPreparation).HasColumnName("is_preparation").HasDefaultValue(false);
            entity.Property(e => e.YieldGrams).HasColumnName("yield_grams").HasPrecision(10, 2);
            entity.Property(e => e.PrepTimeMinutes).HasColumnName("prep_time_minutes");
            entity.Property(e => e.CookTimeMinutes).HasColumnName("cook_time_minutes");
            entity.Property(e => e.ImageUrl).HasColumnName("image_url");
            entity.Property(e => e.IsPublic).HasColumnName("is_public").HasDefaultValue(false);
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("NOW()");
            entity.HasOne(e => e.User).WithMany(u => u.Recipes).HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(e => e.Household).WithMany(h => h.Recipes).HasForeignKey(e => e.HouseholdId).OnDelete(DeleteBehavior.SetNull);
        });

        // RecipeIngredient configuration
        modelBuilder.Entity<RecipeIngredient>(entity =>
        {
            entity.ToTable("recipe_ingredients");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.RecipeId).HasColumnName("recipe_id");
            entity.Property(e => e.FoodId).HasColumnName("food_id");
            entity.Property(e => e.IngredientText).HasColumnName("ingredient_text").HasMaxLength(255).IsRequired();
            entity.Property(e => e.Amount).HasColumnName("amount").HasPrecision(10, 2);
            entity.Property(e => e.Unit).HasColumnName("unit").HasMaxLength(50);
            entity.Property(e => e.SortOrder).HasColumnName("sort_order").HasDefaultValue(0);
            entity.HasOne(e => e.Recipe).WithMany(r => r.Ingredients).HasForeignKey(e => e.RecipeId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Food).WithMany(f => f.RecipeIngredients).HasForeignKey(e => e.FoodId).OnDelete(DeleteBehavior.SetNull);
        });

        // RecipeSource configuration
        modelBuilder.Entity<RecipeSource>(entity =>
        {
            entity.ToTable("recipe_sources");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.RecipeId).HasColumnName("recipe_id");
            entity.Property(e => e.Url).HasColumnName("url").HasMaxLength(RecipeSourceRules.MaxUrlLength).IsRequired();
            entity.Property(e => e.Label).HasColumnName("label").HasMaxLength(RecipeSourceRules.MaxLabelLength);
            entity.Property(e => e.SortOrder).HasColumnName("sort_order").HasDefaultValue(0);
            entity.HasOne(e => e.Recipe).WithMany(r => r.Sources).HasForeignKey(e => e.RecipeId).OnDelete(DeleteBehavior.Cascade);
        });

        // FavoriteRecipe configuration
        modelBuilder.Entity<FavoriteRecipe>(entity =>
        {
            entity.ToTable("favorite_recipes");
            entity.HasKey(e => new { e.UserId, e.RecipeId });
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.RecipeId).HasColumnName("recipe_id");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Recipe).WithMany().HasForeignKey(e => e.RecipeId).OnDelete(DeleteBehavior.Cascade);
        });

        // FoodDiaryEntry configuration
        modelBuilder.Entity<FoodDiaryEntry>(entity =>
        {
            entity.ToTable("food_diary_entries");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.FoodId).HasColumnName("food_id");
            entity.Property(e => e.RecipeId).HasColumnName("recipe_id");
            entity.Property(e => e.GroupId).HasColumnName("group_id");
            entity.Property(e => e.GroupName).HasColumnName("group_name").HasMaxLength(255);
            entity.Property(e => e.AmountGrams).HasColumnName("amount_grams").HasPrecision(10, 4);
            entity.Property(e => e.EntryDate).HasColumnName("entry_date").IsRequired();
            entity.Property(e => e.MealType).HasColumnName("meal_type").HasMaxLength(20);
            entity.Property(e => e.Servings).HasColumnName("servings").HasPrecision(6, 2).HasDefaultValue(1m);
            entity.Property(e => e.Calories).HasColumnName("calories").HasPrecision(8, 2);
            entity.Property(e => e.ProteinGrams).HasColumnName("protein_grams").HasPrecision(8, 2);
            entity.Property(e => e.CarbsGrams).HasColumnName("carbs_grams").HasPrecision(8, 2);
            entity.Property(e => e.FatGrams).HasColumnName("fat_grams").HasPrecision(8, 2);
            entity.Property(e => e.FiberGrams).HasColumnName("fiber_grams").HasPrecision(8, 2);
            entity.Property(e => e.ProteinCalorieRatio).HasColumnName("protein_calorie_ratio").HasPrecision(8, 2);
            entity.Property(e => e.Name).HasColumnName("name").HasMaxLength(255).HasDefaultValue("");
            entity.Property(e => e.LoggedAt).HasColumnName("logged_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("NOW()");
            entity.HasIndex(e => new { e.UserId, e.EntryDate });
            entity.HasIndex(e => new { e.UserId, e.UpdatedAt });
            // Food search and the recipe list sort by when the viewer last logged each one, a
            // MAX(logged_at) per food or recipe for one user. These answer it from the index and
            // stand in for the foreign-key indexes on food_id and recipe_id.
            entity.HasIndex(e => new { e.FoodId, e.UserId, e.LoggedAt }).HasDatabaseName("ix_food_diary_entries_food_user_logged");
            entity.HasIndex(e => new { e.RecipeId, e.UserId, e.LoggedAt }).HasDatabaseName("ix_food_diary_entries_recipe_user_logged");
            entity.HasOne(e => e.User).WithMany(u => u.FoodDiaryEntries).HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Food).WithMany(f => f.DiaryEntries).HasForeignKey(e => e.FoodId).OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(e => e.Recipe).WithMany(r => r.DiaryEntries).HasForeignKey(e => e.RecipeId).OnDelete(DeleteBehavior.SetNull);
            entity.Property(e => e.PlanEntryId).HasColumnName("plan_entry_id");
            entity.HasOne(e => e.PlanEntry).WithMany().HasForeignKey(e => e.PlanEntryId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<DrinkEntry>(entity =>
        {
            entity.ToTable("drink_entries");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.DiaryEntryId).HasColumnName("diary_entry_id");
            entity.Property(e => e.EntryDate).HasColumnName("entry_date").IsRequired();
            entity.Property(e => e.Name).HasColumnName("name").HasMaxLength(Hydration.MaxNameLength).IsRequired();
            entity.Property(e => e.VolumeMl).HasColumnName("volume_ml").IsRequired();
            entity.Property(e => e.LoggedAt).HasColumnName("logged_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("NOW()");
            entity.HasIndex(e => new { e.UserId, e.EntryDate });
            entity.HasIndex(e => new { e.UserId, e.UpdatedAt });
            // One meal row is one drink, so a retry cannot give a row two volumes.
            entity.HasIndex(e => e.DiaryEntryId).IsUnique();
            entity.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.DiaryEntry).WithMany().HasForeignKey(e => e.DiaryEntryId).OnDelete(DeleteBehavior.Cascade);
        });

        // MealPlan configuration
        modelBuilder.Entity<MealPlan>(entity =>
        {
            entity.ToTable("meal_plans");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.HouseholdId).HasColumnName("household_id");
            entity.Property(e => e.AuthoredByUserId).HasColumnName("authored_by_user_id");
            entity.Property(e => e.Kind).HasColumnName("kind").HasConversion<string>().HasMaxLength(20).HasDefaultValue(Mizan.Domain.Planning.PlanKind.Personal);
            entity.Property(e => e.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20).HasDefaultValue(Mizan.Domain.Planning.PlanStatus.Active);
            entity.Property(e => e.Name).HasColumnName("name").HasMaxLength(255);
            entity.Property(e => e.Description).HasColumnName("description").HasMaxLength(2000);
            entity.Property(e => e.StartDate).HasColumnName("start_date");
            entity.Property(e => e.DurationDays).HasColumnName("duration_days").HasDefaultValue(7);
            entity.Property(e => e.People).HasColumnName("people").HasDefaultValue(1);
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.EntriesChangedAt).HasColumnName("entries_changed_at");
            entity.Ignore(e => e.EndDate);
            entity.OwnsOne(e => e.Rules, rules =>
            {
                rules.ToJson("rules");
                rules.Ignore(r => r.EffectiveMaxCarbs);
                rules.Ignore(r => r.HasAnyRule);
                rules.Ignore(r => r.HasBudget);
            });
            entity.OwnsOne(e => e.GeneratedFrom, generated => generated.ToJson("generated_from"));
            entity.HasIndex(e => new { e.UserId, e.Status, e.StartDate }).HasDatabaseName("ix_meal_plans_user_status_start");
            entity.HasIndex(e => new { e.Kind, e.UserId }).HasDatabaseName("ix_meal_plans_kind_user");
            entity.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Household).WithMany().HasForeignKey(e => e.HouseholdId).OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(e => e.AuthoredBy).WithMany().HasForeignKey(e => e.AuthoredByUserId).OnDelete(DeleteBehavior.SetNull);
        });

        // PrepSession configuration
        modelBuilder.Entity<PrepSession>(entity =>
        {
            entity.ToTable("prep_sessions");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.MealPlanId).HasColumnName("meal_plan_id");
            entity.Property(e => e.DayIndex).HasColumnName("day_index");
            entity.Property(e => e.Title).HasColumnName("title").HasMaxLength(255).IsRequired();
            entity.Property(e => e.Notes).HasColumnName("notes").HasMaxLength(2000);
            entity.HasIndex(e => e.MealPlanId).HasDatabaseName("ix_prep_sessions_meal_plan");
            entity.HasOne(e => e.MealPlan).WithMany(m => m.PrepSessions).HasForeignKey(e => e.MealPlanId).OnDelete(DeleteBehavior.Cascade);
        });

        // PlanEntry configuration
        modelBuilder.Entity<PlanEntry>(entity =>
        {
            entity.ToTable("plan_entries");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.MealPlanId).HasColumnName("meal_plan_id");
            entity.Property(e => e.DayIndex).HasColumnName("day_index");
            entity.Property(e => e.Slot).HasColumnName("slot").HasMaxLength(20).IsRequired();
            entity.Property(e => e.Kind).HasColumnName("kind").HasConversion<string>().HasMaxLength(20);
            entity.Property(e => e.RecipeId).HasColumnName("recipe_id");
            entity.Property(e => e.Servings).HasColumnName("servings").HasPrecision(6, 2);
            entity.Property(e => e.FoodId).HasColumnName("food_id");
            entity.Property(e => e.Grams).HasColumnName("grams").HasPrecision(10, 2);
            entity.Property(e => e.Text).HasColumnName("text").HasMaxLength(255);
            entity.Property(e => e.Notes).HasColumnName("notes").HasMaxLength(1000);
            entity.Property(e => e.SortOrder).HasColumnName("sort_order").HasDefaultValue(0);
            entity.Property(e => e.PrepSessionId).HasColumnName("prep_session_id");
            entity.HasIndex(e => new { e.MealPlanId, e.DayIndex }).HasDatabaseName("ix_plan_entries_plan_day");
            entity.HasOne(e => e.MealPlan).WithMany(m => m.Entries).HasForeignKey(e => e.MealPlanId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Recipe).WithMany(r => r.PlanEntries).HasForeignKey(e => e.RecipeId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.Food).WithMany().HasForeignKey(e => e.FoodId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.PrepSession).WithMany(p => p.Entries).HasForeignKey(e => e.PrepSessionId).OnDelete(DeleteBehavior.SetNull);
        });

        // Prices: regions, sources, aliases, observations and reports (docs/PLANNING.md#prices)
        modelBuilder.Entity<PriceRegion>(entity =>
        {
            entity.ToTable("price_regions");
            entity.HasKey(e => e.Code);
            entity.Property(e => e.Code).HasColumnName("code").HasMaxLength(16);
            entity.Property(e => e.Name).HasColumnName("name").HasMaxLength(100).IsRequired();
            entity.Property(e => e.Currency).HasColumnName("currency").HasMaxLength(3).IsRequired();
            entity.Property(e => e.Enabled).HasColumnName("enabled").HasDefaultValue(true);
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.HasData(
                new PriceRegion { Code = "ET-AA", Name = "Addis Ababa", Currency = "ETB", Enabled = true, CreatedAt = new DateTime(2026, 10, 22, 0, 0, 0, DateTimeKind.Utc) },
                new PriceRegion { Code = PriceRegionDefaults.Springfield, Name = "Springfield, Missouri", Currency = "USD", Enabled = true, CreatedAt = new DateTime(2026, 12, 16, 0, 0, 0, DateTimeKind.Utc) });
        });

        modelBuilder.Entity<AdminNeedDismissal>(entity =>
        {
            entity.ToTable("admin_need_dismissals");
            entity.HasKey(e => e.NeedKey);
            entity.Property(e => e.NeedKey).HasColumnName("need_key").HasMaxLength(200);
            entity.Property(e => e.FailedAt).HasColumnName("failed_at");
            entity.Property(e => e.DismissedByUserId).HasColumnName("dismissed_by_user_id");
            entity.Property(e => e.DismissedAt).HasColumnName("dismissed_at").HasDefaultValueSql("NOW()");
        });

        modelBuilder.Entity<PriceSource>(entity =>
        {
            entity.ToTable("price_sources");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.Name).HasColumnName("name").HasMaxLength(100).IsRequired();
            entity.Property(e => e.Kind).HasColumnName("kind").HasConversion<string>().HasMaxLength(20);
            entity.Property(e => e.Url).HasColumnName("url").HasMaxLength(512);
            entity.Property(e => e.ScraperKey).HasColumnName("scraper_key").HasMaxLength(50);
            entity.Property(e => e.RegionCode).HasColumnName("region_code").HasMaxLength(16).IsRequired();
            entity.Property(e => e.Enabled).HasColumnName("enabled").HasDefaultValue(true);
            entity.Property(e => e.Schedule).HasColumnName("schedule").HasMaxLength(100);
            entity.Property(e => e.IgnoreRobots).HasColumnName("ignore_robots").HasDefaultValue(false);
            entity.Property(e => e.LastRunAt).HasColumnName("last_run_at");
            entity.Property(e => e.LastStatus).HasColumnName("last_status").HasMaxLength(50);
            entity.Property(e => e.LastError).HasColumnName("last_error").HasMaxLength(2000);
            entity.Property(e => e.LastObservations).HasColumnName("last_observations").HasDefaultValue(0);
            entity.Property(e => e.LastStored).HasColumnName("last_stored");
            entity.Property(e => e.LastQueued).HasColumnName("last_queued");
            entity.Property(e => e.LastIgnored).HasColumnName("last_ignored");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("NOW()");
            entity.HasIndex(e => new { e.RegionCode, e.Name }).IsUnique().HasDatabaseName("ux_price_sources_region_name");
            entity.HasOne(e => e.Region).WithMany(r => r.Sources).HasForeignKey(e => e.RegionCode).OnDelete(DeleteBehavior.Restrict);
            // Springfield's prices: the BLS monthly averages for Midwest cities, read by the prices worker's bls scraper.
            entity.HasData(new PriceSource
            {
                Id = PriceRegionDefaults.SpringfieldBlsSourceId,
                Name = "BLS average prices, Midwest cities",
                Kind = PriceSourceKind.Scraper,
                Url = "https://api.bls.gov/publicAPI/v1/timeseries/data/?area=0200",
                ScraperKey = "bls",
                RegionCode = PriceRegionDefaults.Springfield,
                Enabled = true,
                Schedule = "0 15 20 * *",
                IgnoreRobots = true,
                CreatedAt = new DateTime(2026, 12, 16, 0, 0, 0, DateTimeKind.Utc),
                UpdatedAt = new DateTime(2026, 12, 16, 0, 0, 0, DateTimeKind.Utc),
            });
        });

        modelBuilder.Entity<PriceSourceAlias>(entity =>
        {
            entity.ToTable("price_source_aliases");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.SourceId).HasColumnName("source_id");
            entity.Property(e => e.ProductName).HasColumnName("product_name").HasMaxLength(255).IsRequired();
            entity.Property(e => e.ProductKey).HasColumnName("product_key").HasMaxLength(512);
            entity.Property(e => e.FoodId).HasColumnName("food_id");
            entity.Property(e => e.Quantity).HasColumnName("quantity").HasPrecision(10, 3);
            entity.Property(e => e.Unit).HasColumnName("unit").HasMaxLength(10);
            entity.Property(e => e.Ignored).HasColumnName("ignored").HasDefaultValue(false);
            entity.Property(e => e.LastSeenPrice).HasColumnName("last_seen_price").HasPrecision(12, 2);
            entity.Property(e => e.LastSeenAt).HasColumnName("last_seen_at");
            entity.Property(e => e.LastSeenUrl).HasColumnName("last_seen_url").HasMaxLength(1024);
            entity.Property(e => e.LastSeenQuantity).HasColumnName("last_seen_quantity").HasPrecision(10, 3);
            entity.Property(e => e.LastSeenUnit).HasColumnName("last_seen_unit").HasMaxLength(10);
            entity.Property(e => e.LastSeenPack).HasColumnName("last_seen_pack").HasDefaultValue(false);
            entity.Property(e => e.LastSeenCurrency).HasColumnName("last_seen_currency").HasMaxLength(3);
            entity.Property(e => e.AutoMatchedAt).HasColumnName("auto_matched_at");
            entity.Property(e => e.NeedsHand).HasColumnName("needs_hand").HasDefaultValue(false);
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("NOW()");
            entity.HasIndex(e => new { e.SourceId, e.ProductName }).IsUnique().HasDatabaseName("ux_price_source_aliases_source_product");
            entity.HasIndex(e => e.FoodId).HasDatabaseName("ix_price_source_aliases_food");
            entity.HasOne(e => e.Source).WithMany(s => s.Aliases).HasForeignKey(e => e.SourceId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Food).WithMany().HasForeignKey(e => e.FoodId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<FoodPrice>(entity =>
        {
            entity.ToTable("food_prices");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.FoodId).HasColumnName("food_id");
            entity.Property(e => e.RegionCode).HasColumnName("region_code").HasMaxLength(16).IsRequired();
            entity.Property(e => e.SourceId).HasColumnName("source_id");
            entity.Property(e => e.AliasId).HasColumnName("alias_id");
            entity.Property(e => e.Price).HasColumnName("price").HasPrecision(12, 2);
            entity.Property(e => e.Quantity).HasColumnName("quantity").HasPrecision(10, 3).HasDefaultValue(1m);
            entity.Property(e => e.Unit).HasColumnName("unit").HasMaxLength(10).IsRequired();
            entity.Property(e => e.IsPack).HasColumnName("is_pack");
            entity.Property(e => e.Confidence).HasColumnName("confidence").HasConversion<string>().HasMaxLength(20);
            entity.Property(e => e.ObservedAt).HasColumnName("observed_at");
            entity.Property(e => e.SourceUrl).HasColumnName("source_url").HasMaxLength(1024);
            entity.Property(e => e.ReportedByUserId).HasColumnName("reported_by_user_id");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.HasIndex(e => new { e.FoodId, e.RegionCode, e.ObservedAt }).HasDatabaseName("ix_food_prices_food_region_observed");
            entity.HasOne(e => e.Food).WithMany().HasForeignKey(e => e.FoodId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Region).WithMany().HasForeignKey(e => e.RegionCode).OnDelete(DeleteBehavior.Restrict);
            entity.HasIndex(e => e.AliasId).HasDatabaseName("ix_food_prices_alias");
            entity.HasOne(e => e.Source).WithMany(s => s.Prices).HasForeignKey(e => e.SourceId).OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(e => e.Alias).WithMany().HasForeignKey(e => e.AliasId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<FoodPurchase>(entity =>
        {
            entity.ToTable("food_purchases");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.FoodId).HasColumnName("food_id");
            entity.Property(e => e.RegionCode).HasColumnName("region_code").HasMaxLength(16).IsRequired();
            entity.Property(e => e.Price).HasColumnName("price").HasPrecision(12, 2);
            entity.Property(e => e.Quantity).HasColumnName("quantity").HasPrecision(10, 3);
            entity.Property(e => e.Unit).HasColumnName("unit").HasMaxLength(10).IsRequired();
            entity.Property(e => e.PricePerKg).HasColumnName("price_per_kg").HasPrecision(14, 2);
            entity.Property(e => e.ShoppingListItemId).HasColumnName("shopping_list_item_id");
            entity.Property(e => e.PaidAt).HasColumnName("paid_at");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.HasIndex(e => new { e.UserId, e.RegionCode, e.FoodId, e.PaidAt }).HasDatabaseName("ix_food_purchases_user_region_food_paid");
            entity.HasIndex(e => new { e.RegionCode, e.FoodId }).HasDatabaseName("ix_food_purchases_region_food");
            entity.HasIndex(e => e.ShoppingListItemId).IsUnique().HasDatabaseName("ux_food_purchases_list_item");
            entity.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Food).WithMany().HasForeignKey(e => e.FoodId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Region).WithMany().HasForeignKey(e => e.RegionCode).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.ShoppingListItem).WithMany().HasForeignKey(e => e.ShoppingListItemId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<PriceReport>(entity =>
        {
            entity.ToTable("price_reports");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.FoodId).HasColumnName("food_id");
            entity.Property(e => e.RegionCode).HasColumnName("region_code").HasMaxLength(16).IsRequired();
            entity.Property(e => e.SuggestedPrice).HasColumnName("suggested_price").HasPrecision(12, 2);
            entity.Property(e => e.Quantity).HasColumnName("quantity").HasPrecision(10, 3).HasDefaultValue(1m);
            entity.Property(e => e.Unit).HasColumnName("unit").HasMaxLength(10).IsRequired();
            entity.Property(e => e.Note).HasColumnName("note").HasMaxLength(1000);
            entity.Property(e => e.ShownPricePerGram).HasColumnName("shown_price_per_gram").HasPrecision(14, 6);
            entity.Property(e => e.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(20);
            entity.Property(e => e.ResolvedByUserId).HasColumnName("resolved_by_user_id");
            entity.Property(e => e.ResolvedAt).HasColumnName("resolved_at");
            entity.Property(e => e.ResolutionNote).HasColumnName("resolution_note").HasMaxLength(1000);
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.HasIndex(e => new { e.Status, e.CreatedAt }).HasDatabaseName("ix_price_reports_status_created");
            entity.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Food).WithMany().HasForeignKey(e => e.FoodId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Region).WithMany().HasForeignKey(e => e.RegionCode).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(e => e.ResolvedBy).WithMany().HasForeignKey(e => e.ResolvedByUserId).OnDelete(DeleteBehavior.SetNull);
        });

        // ShoppingList configuration
        modelBuilder.Entity<ShoppingList>(entity =>
        {
            entity.ToTable("shopping_lists");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.HouseholdId).HasColumnName("household_id");
            entity.Property(e => e.Name).HasColumnName("name").HasMaxLength(255);
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("NOW()");
            entity.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Household).WithMany(h => h.ShoppingLists).HasForeignKey(e => e.HouseholdId).OnDelete(DeleteBehavior.SetNull);
            entity.Property(e => e.MealPlanId).HasColumnName("meal_plan_id");
            entity.Property(e => e.GeneratedAt).HasColumnName("generated_at");
            entity.Property(e => e.Budget).HasColumnName("budget").HasPrecision(12, 2);
            entity.Property(e => e.BudgetCurrency).HasColumnName("budget_currency").HasMaxLength(3);
            entity.Property(e => e.BudgetFromPlan).HasColumnName("budget_from_plan").HasDefaultValue(false);
            entity.HasIndex(e => new { e.UserId, e.UpdatedAt }).HasDatabaseName("ix_shopping_lists_user_updated");
            entity.HasOne(e => e.MealPlan).WithMany().HasForeignKey(e => e.MealPlanId).OnDelete(DeleteBehavior.SetNull);
        });

        // ShoppingListItem configuration
        modelBuilder.Entity<ShoppingListItem>(entity =>
        {
            entity.ToTable("shopping_list_items");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.ShoppingListId).HasColumnName("shopping_list_id");
            entity.Property(e => e.FoodId).HasColumnName("food_id");
            entity.Property(e => e.ItemName).HasColumnName("item_name").HasMaxLength(255).IsRequired();
            entity.Property(e => e.Amount).HasColumnName("amount").HasPrecision(10, 2);
            entity.Property(e => e.Unit).HasColumnName("unit").HasMaxLength(50);
            entity.Property(e => e.Category).HasColumnName("category").HasMaxLength(100);
            entity.Property(e => e.IsChecked).HasColumnName("is_checked").HasDefaultValue(false);
            entity.Property(e => e.AddedByHand).HasColumnName("added_by_hand").HasDefaultValue(false);
            entity.Property(e => e.HaveAtHome).HasColumnName("have_at_home").HasDefaultValue(false);
            entity.Property(e => e.PaidPrice).HasColumnName("paid_price").HasPrecision(12, 2);
            entity.Property(e => e.PaidCurrency).HasColumnName("paid_currency").HasMaxLength(3);
            entity.Property(e => e.PaidAt).HasColumnName("paid_at");
            entity.Property(e => e.Grams).HasColumnName("grams").HasPrecision(10, 2);
            entity.Property(e => e.NeedsReview).HasColumnName("needs_review").HasDefaultValue(false);
            entity.Property(e => e.PrepSessionId).HasColumnName("prep_session_id");
            entity.Property(e => e.SortOrder).HasColumnName("sort_order").HasDefaultValue(0);
            entity.HasIndex(e => e.ShoppingListId).HasDatabaseName("ix_shopping_list_items_list");
            entity.HasOne(e => e.ShoppingList).WithMany(s => s.Items).HasForeignKey(e => e.ShoppingListId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Food).WithMany().HasForeignKey(e => e.FoodId).OnDelete(DeleteBehavior.SetNull);
        });

        // UserGoal configuration
        modelBuilder.Entity<UserGoal>(entity =>
        {
            entity.ToTable("user_goals");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.GoalType).HasColumnName("goal_type").HasMaxLength(50);
            entity.Property(e => e.TargetCalories).HasColumnName("target_calories").HasPrecision(8, 2);
            entity.Property(e => e.TargetProteinGrams).HasColumnName("target_protein_grams").HasPrecision(8, 2);
            entity.Property(e => e.TargetCarbsGrams).HasColumnName("target_carbs_grams").HasPrecision(8, 2);
            entity.Property(e => e.TargetFatGrams).HasColumnName("target_fat_grams").HasPrecision(8, 2);
            entity.Property(e => e.TargetWeight).HasColumnName("target_weight").HasPrecision(6, 2);
            entity.Property(e => e.WeightUnit).HasColumnName("weight_unit").HasMaxLength(10).HasDefaultValue("kg");
            entity.Property(e => e.TargetBodyFatPercentage).HasColumnName("target_body_fat_percentage").HasPrecision(5, 2);
            entity.Property(e => e.TargetMuscleMassKg).HasColumnName("target_muscle_mass_kg").HasPrecision(8, 2);
            entity.Property(e => e.TargetFiberGrams).HasColumnName("target_fiber_grams").HasPrecision(8, 2);
            entity.Property(e => e.TargetProteinCalorieRatio).HasColumnName("target_protein_calorie_ratio").HasPrecision(5, 2);
            entity.Property(e => e.TargetDate).HasColumnName("target_date");
            entity.Property(e => e.IsActive).HasColumnName("is_active").HasDefaultValue(true);
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("NOW()");
            entity.HasOne(e => e.User).WithMany(u => u.Goals).HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        // GoalProgress configuration
        modelBuilder.Entity<GoalProgress>(entity =>
        {
            entity.ToTable("goal_progress");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.UserGoalId).HasColumnName("user_goal_id");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.ActualCalories).HasColumnName("actual_calories").HasPrecision(8, 2);
            entity.Property(e => e.ActualProteinGrams).HasColumnName("actual_protein_grams").HasPrecision(6, 2);
            entity.Property(e => e.ActualCarbsGrams).HasColumnName("actual_carbs_grams").HasPrecision(6, 2);
            entity.Property(e => e.ActualFatGrams).HasColumnName("actual_fat_grams").HasPrecision(6, 2);
            entity.Property(e => e.ActualWeight).HasColumnName("actual_weight").HasPrecision(6, 2);
            entity.Property(e => e.Date).HasColumnName("date");
            entity.Property(e => e.Notes).HasColumnName("notes");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.HasIndex(e => new { e.UserId, e.Date }).IsUnique();
            entity.HasIndex(e => e.UserGoalId);
            entity.HasIndex(e => e.Date);
            entity.HasOne(e => e.UserGoal).WithMany().HasForeignKey(e => e.UserGoalId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        // Exercise configuration
        modelBuilder.Entity<Exercise>(entity =>
        {
            entity.ToTable("exercises");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.Name).HasColumnName("name").HasMaxLength(255).IsRequired();
            entity.Property(e => e.Description).HasColumnName("description");
            entity.Property(e => e.Category).HasColumnName("category").HasMaxLength(50).IsRequired();
            entity.Property(e => e.MuscleGroup).HasColumnName("muscle_group").HasMaxLength(100);
            entity.Property(e => e.Equipment).HasColumnName("equipment").HasMaxLength(100);
            entity.Property(e => e.VideoUrl).HasColumnName("video_url");
            entity.Property(e => e.ImageUrl).HasColumnName("image_url");
            entity.Property(e => e.ModelUrl).HasColumnName("model_url").HasMaxLength(500);
            entity.Property(e => e.IsCustom).HasColumnName("is_custom").HasDefaultValue(false);
            entity.Property(e => e.IsApproved).HasColumnName("is_approved").HasDefaultValue(true);
            entity.Property(e => e.CreatedByUserId).HasColumnName("created_by_user_id");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.HasOne(e => e.CreatedByUser).WithMany().HasForeignKey(e => e.CreatedByUserId).OnDelete(DeleteBehavior.SetNull);
        });

        // Workout configuration
        modelBuilder.Entity<Workout>(entity =>
        {
            entity.ToTable("workouts");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.Name).HasColumnName("name").HasMaxLength(255);
            entity.Property(e => e.WorkoutDate).HasColumnName("workout_date").IsRequired();
            entity.Property(e => e.TemplateId).HasColumnName("template_id");
            entity.Property(e => e.BodyweightKg).HasColumnName("bodyweight_kg").HasPrecision(6, 2);
            entity.Property(e => e.StartedAt).HasColumnName("started_at");
            entity.Property(e => e.CompletedAt).HasColumnName("completed_at");
            entity.Property(e => e.DurationMinutes).HasColumnName("duration_minutes");
            entity.Property(e => e.CaloriesBurned).HasColumnName("calories_burned");
            entity.Property(e => e.Notes).HasColumnName("notes");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("NOW()");
            entity.HasIndex(e => new { e.UserId, e.UpdatedAt });
            entity.HasOne(e => e.User).WithMany(u => u.Workouts).HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Template).WithMany(t => t.Workouts).HasForeignKey(e => e.TemplateId).OnDelete(DeleteBehavior.SetNull);
        });

        // WorkoutExercise configuration
        modelBuilder.Entity<WorkoutExercise>(entity =>
        {
            entity.ToTable("workout_exercises");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.WorkoutId).HasColumnName("workout_id");
            entity.Property(e => e.ExerciseId).HasColumnName("exercise_id");
            entity.Property(e => e.SortOrder).HasColumnName("sort_order").HasDefaultValue(0);
            entity.Property(e => e.Notes).HasColumnName("notes").HasMaxLength(500);
            entity.Property(e => e.SupersetWithNext).HasColumnName("superset_with_next").HasDefaultValue(false);
            entity.HasOne(e => e.Workout).WithMany(w => w.Exercises).HasForeignKey(e => e.WorkoutId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Exercise).WithMany(e => e.WorkoutExercises).HasForeignKey(e => e.ExerciseId).OnDelete(DeleteBehavior.Cascade);
        });

        // ExerciseSet configuration
        modelBuilder.Entity<ExerciseSet>(entity =>
        {
            entity.ToTable("exercise_sets");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.WorkoutExerciseId).HasColumnName("workout_exercise_id");
            entity.Property(e => e.SetNumber).HasColumnName("set_number").IsRequired();
            entity.Property(e => e.Reps).HasColumnName("reps");
            entity.Property(e => e.WeightKg).HasColumnName("weight_kg").HasPrecision(6, 2);
            entity.Property(e => e.DurationSeconds).HasColumnName("duration_seconds");
            entity.Property(e => e.DistanceMeters).HasColumnName("distance_meters").HasPrecision(10, 2);
            entity.Property(e => e.ResistanceLevel).HasColumnName("resistance_level").HasPrecision(8, 2);
            entity.Property(e => e.InclinePercent).HasColumnName("incline_percent").HasPrecision(5, 2);
            entity.Property(e => e.Steps).HasColumnName("steps");
            entity.Property(e => e.CompletedAt).HasColumnName("completed_at");
            entity.Property(e => e.Completed).HasColumnName("completed").HasDefaultValue(false);
            entity.Property(e => e.Kind).HasColumnName("kind").HasMaxLength(20).IsRequired().HasDefaultValue(SetKind.Working);
            entity.Property(e => e.Rpe).HasColumnName("rpe").HasPrecision(3, 1);
            entity.HasOne(e => e.WorkoutExercise).WithMany(w => w.Sets).HasForeignKey(e => e.WorkoutExerciseId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<WorkoutTemplate>(entity =>
        {
            entity.ToTable("workout_templates");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.Name).HasColumnName("name").HasMaxLength(100).IsRequired();
            entity.Property(e => e.ProgramName).HasColumnName("program_name").HasMaxLength(100);
            entity.Property(e => e.SessionOrder).HasColumnName("session_order").HasDefaultValue(0);
            entity.Property(e => e.Notes).HasColumnName("notes").HasMaxLength(500);
            entity.Property(e => e.IsBuiltIn).HasColumnName("is_built_in").HasDefaultValue(false);
            entity.Property(e => e.SortOrder).HasColumnName("sort_order").HasDefaultValue(0);
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("NOW()");
            entity.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasIndex(e => new { e.UserId, e.Name });
        });

        modelBuilder.Entity<WorkoutTemplateExercise>(entity =>
        {
            entity.ToTable("workout_template_exercises");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.TemplateId).HasColumnName("template_id");
            entity.Property(e => e.ExerciseId).HasColumnName("exercise_id");
            entity.Property(e => e.SortOrder).HasColumnName("sort_order");
            entity.Property(e => e.Sets).HasColumnName("sets");
            entity.Property(e => e.RepsPerSet).HasColumnName("reps_per_set");
            entity.Property(e => e.TargetWeightKg).HasColumnName("target_weight_kg").HasPrecision(6, 2);
            entity.Property(e => e.RestSecondsMin).HasColumnName("rest_seconds_min");
            entity.Property(e => e.RestSecondsMax).HasColumnName("rest_seconds_max");
            entity.Property(e => e.RestSecondsFailure).HasColumnName("rest_seconds_failure");
            entity.Property(e => e.SupersetWithNext).HasColumnName("superset_with_next");
            entity.Property(e => e.Notes).HasColumnName("notes").HasMaxLength(500);
            entity.Property(e => e.ProgressionType).HasColumnName("progression_type").HasMaxLength(40);
            entity.Property(e => e.ProgressionStrategy).HasColumnName("progression_strategy").HasMaxLength(20);
            entity.Property(e => e.ProgressionAmountKg).HasColumnName("progression_amount_kg").HasPrecision(6, 2);
            entity.Property(e => e.TargetType).HasColumnName("target_type").HasMaxLength(20);
            entity.Property(e => e.TargetSeconds).HasColumnName("target_seconds");
            entity.Property(e => e.TargetDistanceMeters).HasColumnName("target_distance_meters").HasPrecision(10, 2);
            entity.HasOne(e => e.Template).WithMany(t => t.Exercises).HasForeignKey(e => e.TemplateId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Exercise).WithMany().HasForeignKey(e => e.ExerciseId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<WorkoutDraft>(entity =>
        {
            entity.ToTable("workout_drafts");
            entity.HasKey(e => e.UserId);
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.Payload).HasColumnName("payload").HasColumnType("jsonb");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("NOW()");
            entity.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        // BodyMeasurement configuration
        modelBuilder.Entity<BodyMeasurement>(entity =>
        {
            entity.ToTable("body_measurements");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.MeasurementDate).HasColumnName("measurement_date").IsRequired();
            entity.Property(e => e.WeightKg).HasColumnName("weight_kg").HasPrecision(6, 2);
            entity.Property(e => e.BodyFatPercentage).HasColumnName("body_fat_percentage").HasPrecision(5, 2);
            entity.Property(e => e.MuscleMassKg).HasColumnName("muscle_mass_kg").HasPrecision(6, 2);
            entity.Property(e => e.WaistCm).HasColumnName("waist_cm").HasPrecision(6, 2);
            entity.Property(e => e.HipsCm).HasColumnName("hips_cm").HasPrecision(6, 2);
            entity.Property(e => e.ChestCm).HasColumnName("chest_cm").HasPrecision(6, 2);
            entity.Property(e => e.LeftArmCm).HasColumnName("left_arm_cm").HasPrecision(6, 2);
            entity.Property(e => e.RightArmCm).HasColumnName("right_arm_cm").HasPrecision(6, 2);
            entity.Property(e => e.LeftThighCm).HasColumnName("left_thigh_cm").HasPrecision(6, 2);
            entity.Property(e => e.RightThighCm).HasColumnName("right_thigh_cm").HasPrecision(6, 2);
            entity.Property(e => e.Notes).HasColumnName("notes");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("NOW()");
            entity.HasIndex(e => new { e.UserId, e.MeasurementDate }).IsUnique().HasDatabaseName(BodyMeasurementRecorder.DayIndex);
            entity.HasIndex(e => new { e.UserId, e.UpdatedAt });
            entity.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        // TrainerClientRelationship configuration
        modelBuilder.Entity<TrainerClientRelationship>(entity =>
        {
            entity.ToTable("trainer_client_relationships");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.TrainerId).HasColumnName("trainer_id");
            entity.Property(e => e.ClientId).HasColumnName("client_id");
            entity.Property(e => e.Status).HasColumnName("status").HasMaxLength(20).HasDefaultValue("pending");
            entity.Property(e => e.CanViewNutrition).HasColumnName("can_view_nutrition").HasDefaultValue(true);
            entity.Property(e => e.CanViewWorkouts).HasColumnName("can_view_workouts").HasDefaultValue(true);
            entity.Property(e => e.CanViewMeasurements).HasColumnName("can_view_measurements").HasDefaultValue(false);
            entity.Property(e => e.CanMessage).HasColumnName("can_message").HasDefaultValue(true);
            entity.Property(e => e.CanAwardAchievements).HasColumnName("can_award_achievements").HasDefaultValue(false);
            entity.Property(e => e.CanPlanMeals).HasColumnName("can_plan_meals").HasDefaultValue(false);
            entity.Property(e => e.StartedAt).HasColumnName("started_at");
            entity.Property(e => e.EndedAt).HasColumnName("ended_at");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.HasIndex(e => new { e.TrainerId, e.ClientId }).IsUnique();
            entity.HasOne(e => e.Trainer).WithMany(u => u.TrainerRelationships).HasForeignKey(e => e.TrainerId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Client).WithMany(u => u.ClientRelationships).HasForeignKey(e => e.ClientId).OnDelete(DeleteBehavior.Cascade);
        });

        // ChatConversation configuration
        modelBuilder.Entity<ChatConversation>(entity =>
        {
            entity.ToTable("chat_conversations");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.TrainerClientRelationshipId).HasColumnName("trainer_client_relationship_id");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.TrainerLookedAt).HasColumnName("trainer_looked_at");
            entity.Property(e => e.ClientLookedAt).HasColumnName("client_looked_at");
            entity.HasOne(e => e.Relationship).WithMany().HasForeignKey(e => e.TrainerClientRelationshipId).OnDelete(DeleteBehavior.Cascade);
        });

        // ChatMessage configuration
        modelBuilder.Entity<ChatMessage>(entity =>
        {
            entity.ToTable("chat_messages");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.ConversationId).HasColumnName("conversation_id");
            entity.Property(e => e.SenderId).HasColumnName("sender_id");
            entity.Property(e => e.Content).HasColumnName("content").IsRequired();
            entity.Property(e => e.MessageType).HasColumnName("message_type").HasMaxLength(20).HasDefaultValue("text");
            entity.Property(e => e.SentAt).HasColumnName("sent_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.ReadAt).HasColumnName("read_at");
            entity.HasOne(e => e.Conversation).WithMany(c => c.Messages).HasForeignKey(e => e.ConversationId).OnDelete(DeleteBehavior.Cascade);
            // A conversation is read a page at a time, newest first, keyed on (sent_at, id).
            entity.HasIndex(e => new { e.ConversationId, e.SentAt, e.Id }).HasDatabaseName("ix_chat_messages_conversation_sent");
            entity.HasOne(e => e.Sender).WithMany().HasForeignKey(e => e.SenderId).OnDelete(DeleteBehavior.Cascade);
        });

        // Achievement configuration
        modelBuilder.Entity<Achievement>(entity =>
        {
            entity.ToTable("achievements");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.Name).HasColumnName("name").HasMaxLength(100).IsRequired();
            entity.Property(e => e.Description).HasColumnName("description");
            entity.Property(e => e.IconUrl).HasColumnName("icon_url");
            entity.Property(e => e.CardImageUrl).HasColumnName("card_image_url").HasMaxLength(1000);
            entity.Property(e => e.Points).HasColumnName("points").HasDefaultValue(0);
            entity.Property(e => e.Category).HasColumnName("category").HasMaxLength(50);
            entity.Property(e => e.CriteriaType).HasColumnName("criteria_type").HasMaxLength(50);
            entity.Property(e => e.Threshold).HasColumnName("threshold").HasDefaultValue(0);
            entity.HasIndex(e => new { e.CriteriaType, e.Threshold });
        });

        // UserAchievement configuration
        modelBuilder.Entity<UserAchievement>(entity =>
        {
            entity.ToTable("user_achievements");
            entity.HasKey(e => new { e.UserId, e.AchievementId });
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.AchievementId).HasColumnName("achievement_id");
            entity.Property(e => e.EarnedAt).HasColumnName("earned_at").HasDefaultValueSql("NOW()");
            entity.HasOne(e => e.User).WithMany(u => u.Achievements).HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Achievement).WithMany(a => a.UserAchievements).HasForeignKey(e => e.AchievementId).OnDelete(DeleteBehavior.Cascade);
        });

        // Streak configuration
        modelBuilder.Entity<Streak>(entity =>
        {
            entity.ToTable("streaks");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.StreakType).HasColumnName("streak_type").HasMaxLength(50).IsRequired();
            entity.Property(e => e.CurrentCount).HasColumnName("current_count").HasDefaultValue(0);
            entity.Property(e => e.LongestCount).HasColumnName("longest_count").HasDefaultValue(0);
            entity.Property(e => e.LastActivityDate).HasColumnName("last_activity_date");
            entity.Property(e => e.FreezesAvailable).HasColumnName("freezes_available").HasDefaultValue(0);
            entity.HasIndex(e => new { e.UserId, e.StreakType }).IsUnique();
            entity.HasOne(e => e.User).WithMany(u => u.Streaks).HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Notification>(entity =>
        {
            entity.ToTable("notifications");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.Type).HasColumnName("type").HasMaxLength(50);
            entity.Property(e => e.Title).HasColumnName("title").HasMaxLength(150);
            entity.Property(e => e.Body).HasColumnName("body").HasMaxLength(500);
            entity.Property(e => e.LinkUrl).HasColumnName("link_url").HasMaxLength(500);
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.ReadAt).HasColumnName("read_at");
            entity.Property(e => e.Kind).HasColumnName("kind").HasMaxLength(30);
            entity.Property(e => e.ImageUrl).HasColumnName("image_url").HasMaxLength(1000);
            entity.Property(e => e.ScheduleId).HasColumnName("schedule_id");
            entity.HasIndex(e => new { e.ScheduleId, e.ReadAt }).HasFilter("schedule_id IS NOT NULL");
            entity.OwnsMany(e => e.Actions, actions => actions.ToJson("actions"));
            entity.OwnsMany(e => e.Facts, facts => facts.ToJson("facts"));
            entity.HasIndex(e => new { e.UserId, e.ReadAt, e.CreatedAt });
            entity.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<NotificationPreference>(entity =>
        {
            entity.ToTable("notification_preferences");
            entity.HasKey(e => new { e.UserId, e.Kind });
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.Kind).HasColumnName("kind").HasMaxLength(30);
            entity.Property(e => e.InApp).HasColumnName("in_app");
            entity.Property(e => e.Telegram).HasColumnName("telegram");
            entity.Property(e => e.Push).HasColumnName("push");
            entity.Property(e => e.Email).HasColumnName("email");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("NOW()");
            entity.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<NotificationSchedule>(entity =>
        {
            entity.ToTable("notification_schedules");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.Key).HasColumnName("key").HasMaxLength(100);
            entity.Property(e => e.Owner).HasColumnName("owner").HasConversion<string>().HasMaxLength(20);
            entity.Property(e => e.OwnerUserId).HasColumnName("owner_user_id");
            entity.Property(e => e.Channels).HasColumnName("channels");
            entity.Property(e => e.Enabled).HasColumnName("enabled");
            entity.Property(e => e.NextRunAt).HasColumnName("next_run_at");
            entity.Property(e => e.LastRunAt).HasColumnName("last_run_at");
            entity.Property(e => e.SkipUntil).HasColumnName("skip_until");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("NOW()");
            entity.OwnsOne(e => e.Reminder, reminder => reminder.ToJson("reminder"));
            entity.OwnsOne(e => e.Audience, audience => audience.ToJson("audience"));
            entity.OwnsOne(e => e.Message, message =>
            {
                message.ToJson("message");
                message.OwnsMany(m => m.Actions);
                message.OwnsMany(m => m.Facts);
            });
            entity.OwnsOne(e => e.Trigger, trigger => trigger.ToJson("trigger"));
            entity.OwnsOne(e => e.Campaign, campaign => campaign.ToJson("campaign"));
            entity.HasIndex(e => e.Key).IsUnique().HasFilter("key IS NOT NULL");
            entity.HasIndex(e => new { e.Enabled, e.NextRunAt });
            entity.HasIndex(e => e.OwnerUserId);
            entity.HasOne(e => e.OwnerUser).WithMany().HasForeignKey(e => e.OwnerUserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<SocialProfile>(entity =>
        {
            entity.ToTable("social_profiles");
            entity.HasKey(e => e.UserId);
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.DisplayName).HasColumnName("display_name").HasMaxLength(100);
            entity.Property(e => e.Bio).HasColumnName("bio").HasMaxLength(200);
            entity.Property(e => e.AvatarUrl).HasColumnName("avatar_url").HasMaxLength(500);
            entity.Property(e => e.DefaultPublishWorkouts).HasColumnName("default_publish_workouts");
            entity.Property(e => e.ShareToken).HasColumnName("share_token").HasMaxLength(64);
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("NOW()");
            entity.HasIndex(e => e.ShareToken).IsUnique();
            entity.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<Follow>(entity =>
        {
            entity.ToTable("follows");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.FollowerUserId).HasColumnName("follower_user_id");
            entity.Property(e => e.FolloweeUserId).HasColumnName("followee_user_id");
            entity.Property(e => e.Status).HasColumnName("status").HasMaxLength(20);
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.RespondedAt).HasColumnName("responded_at");
            entity.HasIndex(e => new { e.FollowerUserId, e.FolloweeUserId }).IsUnique();
            entity.HasOne(e => e.Follower).WithMany().HasForeignKey(e => e.FollowerUserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Followee).WithMany().HasForeignKey(e => e.FolloweeUserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<FeedItem>(entity =>
        {
            entity.ToTable("feed_items");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.Type).HasColumnName("type").HasMaxLength(40);
            entity.Property(e => e.WorkoutId).HasColumnName("workout_id");
            entity.Property(e => e.AchievementId).HasColumnName("achievement_id");
            entity.Property(e => e.TemplateId).HasColumnName("template_id");
            entity.Property(e => e.Caption).HasColumnName("caption").HasMaxLength(280);
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.HasIndex(e => new { e.UserId, e.CreatedAt });
            entity.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Workout).WithMany().HasForeignKey(e => e.WorkoutId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Achievement).WithMany().HasForeignKey(e => e.AchievementId).OnDelete(DeleteBehavior.SetNull);
            entity.HasOne(e => e.Template).WithMany().HasForeignKey(e => e.TemplateId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<FeedReaction>(entity =>
        {
            entity.ToTable("feed_reactions");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.FeedItemId).HasColumnName("feed_item_id");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.Emoji).HasColumnName("emoji").HasMaxLength(8);
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.HasIndex(e => new { e.FeedItemId, e.UserId, e.Emoji }).IsUnique();
            entity.HasOne(e => e.FeedItem).WithMany(i => i.Reactions).HasForeignKey(e => e.FeedItemId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<FeedComment>(entity =>
        {
            entity.ToTable("feed_comments");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.FeedItemId).HasColumnName("feed_item_id");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.Body).HasColumnName("body").HasMaxLength(500);
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.DeletedAt).HasColumnName("deleted_at");
            entity.Property(e => e.DeletedByUserId).HasColumnName("deleted_by_user_id");
            entity.HasOne(e => e.FeedItem).WithMany(i => i.Comments).HasForeignKey(e => e.FeedItemId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ContentReport>(entity =>
        {
            entity.ToTable("content_reports");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.ReporterUserId).HasColumnName("reporter_user_id");
            entity.Property(e => e.TargetType).HasColumnName("target_type").HasMaxLength(30);
            entity.Property(e => e.TargetId).HasColumnName("target_id");
            entity.Property(e => e.Reason).HasColumnName("reason").HasMaxLength(500);
            entity.Property(e => e.Status).HasColumnName("status").HasMaxLength(20);
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.ResolvedAt).HasColumnName("resolved_at");
            entity.Property(e => e.ResolvedByUserId).HasColumnName("resolved_by_user_id");
            entity.Property(e => e.ResolutionNote).HasColumnName("resolution_note").HasMaxLength(500);
            entity.HasIndex(e => new { e.Status, e.CreatedAt });
        });

        modelBuilder.Entity<OutboxJob>(entity =>
        {
            entity.ToTable("outbox_jobs");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.Type).HasColumnName("type").HasMaxLength(64).IsRequired();
            entity.Property(e => e.Payload).HasColumnName("payload").HasColumnType("jsonb").IsRequired();
            entity.Property(e => e.Status).HasColumnName("status").HasConversion<int>();
            entity.Property(e => e.Attempts).HasColumnName("attempts").HasDefaultValue(0);
            entity.Property(e => e.RunAfter).HasColumnName("run_after").HasDefaultValueSql("NOW()");
            entity.Property(e => e.DedupeKey).HasColumnName("dedupe_key").HasMaxLength(200);
            entity.Property(e => e.LastError).HasColumnName("last_error").HasMaxLength(2000);
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.StartedAt).HasColumnName("started_at");
            entity.Property(e => e.CompletedAt).HasColumnName("completed_at");

            // The claim query's index: one type's runnable work, oldest first.
            entity.HasIndex(e => new { e.Type, e.Status, e.RunAfter })
                .HasDatabaseName("ix_outbox_jobs_claim");

            // Enqueueing the same key twice keeps the first job. This is what
            // makes at-least-once delivery safe to retry. text_pattern_ops lets
            // a key-prefix LIKE (a campaign report's "schedule:{id}:%") seek the
            // index whatever the database collation; equality still uses it.
            entity.HasIndex(e => e.DedupeKey)
                .IsUnique()
                .HasFilter("dedupe_key IS NOT NULL")
                .HasOperators("text_pattern_ops")
                .HasDatabaseName("ix_outbox_jobs_dedupe");

            // The retention pass: finished jobs by status, oldest first (OutboxRetention).
            entity.HasIndex(e => new { e.Status, e.CompletedAt })
                .HasDatabaseName("ix_outbox_jobs_retention");
        });

        modelBuilder.Entity<TelegramUpdate>(entity =>
        {
            entity.ToTable("telegram_updates");
            entity.HasKey(e => e.UpdateId);
            entity.Property(e => e.UpdateId).HasColumnName("update_id").ValueGeneratedNever();
            entity.Property(e => e.ChatId).HasColumnName("chat_id");
            entity.Property(e => e.Payload).HasColumnName("payload").HasColumnType("jsonb");
            entity.Property(e => e.Attempts).HasColumnName("attempts").HasDefaultValue(0);
            entity.Property(e => e.ReceivedAt).HasColumnName("received_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.HeldUntil).HasColumnName("held_until");
            entity.Property(e => e.CompletedAt).HasColumnName("completed_at");

            // What waits, by chat and age: the claim reads only this.
            entity.HasIndex(e => new { e.ChatId, e.UpdateId })
                .HasFilter("completed_at IS NULL")
                .HasDatabaseName("ix_telegram_updates_waiting");
            entity.HasIndex(e => e.ReceivedAt).HasDatabaseName("ix_telegram_updates_received_at");
        });

        modelBuilder.Entity<SystemSetting>(entity =>
        {
            entity.ToTable("system_settings");
            entity.HasKey(e => e.Key);
            entity.Property(e => e.Key).HasColumnName("key").HasMaxLength(128);
            entity.Property(e => e.Value).HasColumnName("value").IsRequired();
            entity.Property(e => e.IsSecret).HasColumnName("is_secret");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at");
            entity.Property(e => e.UpdatedByUserId).HasColumnName("updated_by_user_id");
            entity.HasOne<User>().WithMany().HasForeignKey(e => e.UpdatedByUserId).OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<DataProtectionKey>(entity =>
        {
            entity.ToTable("data_protection_keys");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.FriendlyName).HasColumnName("friendly_name");
            entity.Property(e => e.Xml).HasColumnName("xml");
        });

        modelBuilder.Entity<EmailMessage>(entity =>
        {
            entity.ToTable("email_messages");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.ToUserId).HasColumnName("to_user_id");
            entity.Property(e => e.ToAddress).HasColumnName("to_address").HasMaxLength(320).IsRequired();
            entity.Property(e => e.Subject).HasColumnName("subject").HasMaxLength(300).IsRequired();
            entity.Property(e => e.Kind).HasColumnName("kind").HasMaxLength(64).IsRequired();
            entity.Property(e => e.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(16);
            entity.Property(e => e.Attempts).HasColumnName("attempts").HasDefaultValue(0);
            entity.Property(e => e.LastError).HasColumnName("last_error").HasMaxLength(2000);
            entity.Property(e => e.OutboxJobId).HasColumnName("outbox_job_id");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.SentAt).HasColumnName("sent_at");
            entity.Property(e => e.CreatedByUserId).HasColumnName("created_by_user_id");
            entity.HasIndex(e => e.CreatedAt);
            entity.HasIndex(e => new { e.Status, e.CreatedAt });
            entity.HasIndex(e => new { e.Kind, e.CreatedAt });
            entity.HasIndex(e => e.OutboxJobId);
            entity.HasIndex(e => e.ToUserId);
        });

        modelBuilder.Entity<Announcement>(entity =>
        {
            entity.ToTable("announcements");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Subject).HasColumnName("subject").HasMaxLength(300).IsRequired();
            entity.Property(e => e.Audience).HasColumnName("audience").HasMaxLength(64).IsRequired();
            entity.Property(e => e.RecipientCount).HasColumnName("recipient_count");
            entity.Property(e => e.CreatedByUserId).HasColumnName("created_by_user_id");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.HasIndex(e => new { e.Audience, e.CreatedAt });
        });

        modelBuilder.Entity<ContactSubmission>(entity =>
        {
            entity.ToTable("contact_submissions");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.Name).HasColumnName("name").HasMaxLength(ContactSubmission.NameMax).IsRequired();
            entity.Property(e => e.Email).HasColumnName("email").HasMaxLength(ContactSubmission.EmailMax).IsRequired();
            entity.Property(e => e.Subject).HasColumnName("subject").HasMaxLength(ContactSubmission.SubjectMax).IsRequired();
            entity.Property(e => e.Message).HasColumnName("message").HasMaxLength(ContactSubmission.MessageMax).IsRequired();
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.Status).HasColumnName("status").HasConversion<string>().HasMaxLength(16);
            entity.Property(e => e.HandledAt).HasColumnName("handled_at");
            entity.Property(e => e.HandledByUserId).HasColumnName("handled_by_user_id");
            entity.Property(e => e.ReplyEmailMessageId).HasColumnName("reply_email_message_id");
            entity.Property(e => e.IpHash).HasColumnName("ip_hash").HasMaxLength(64).IsRequired();
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.HasIndex(e => new { e.Status, e.CreatedAt });
            entity.HasIndex(e => new { e.IpHash, e.CreatedAt });
        });

        modelBuilder.Entity<SupportNote>(entity =>
        {
            entity.ToTable("support_notes");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.SubjectType).HasColumnName("subject_type").HasConversion<string>().HasMaxLength(16);
            entity.Property(e => e.SubjectId).HasColumnName("subject_id");
            entity.Property(e => e.Body).HasColumnName("body").HasMaxLength(SupportNote.BodyMax).IsRequired();
            entity.Property(e => e.AuthorUserId).HasColumnName("author_user_id");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("NOW()");
            entity.HasIndex(e => new { e.SubjectType, e.SubjectId, e.CreatedAt });
        });

        modelBuilder.Entity<UserActivityCounters>(entity =>
        {
            entity.ToTable("user_activity_counters");
            entity.HasKey(e => e.UserId);
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.MealsLogged).HasColumnName("meals_logged").HasDefaultValue(0);
            entity.Property(e => e.RecipesCreated).HasColumnName("recipes_created").HasDefaultValue(0);
            entity.Property(e => e.WorkoutsLogged).HasColumnName("workouts_logged").HasDefaultValue(0);
            entity.Property(e => e.BodyMeasurementsLogged).HasColumnName("body_measurements_logged").HasDefaultValue(0);
            entity.Property(e => e.GoalProgressLogged).HasColumnName("goal_progress_logged").HasDefaultValue(0);
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("NOW()");
            entity.HasOne(e => e.User).WithOne()
                .HasForeignKey<UserActivityCounters>(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AiChatThread>(entity =>
        {
            entity.ToTable("ai_chat_threads");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.Title).HasColumnName("title").HasMaxLength(120);
            entity.Property(e => e.Kind).HasColumnName("kind").HasConversion<int>().HasDefaultValue(AiChatThreadKind.Chat);
            entity.Property(e => e.Summary).HasColumnName("summary");
            entity.Property(e => e.SummarisedThrough).HasColumnName("summarised_through").HasDefaultValue(0);
            entity.Property(e => e.PendingContext).HasColumnName("pending_context").HasMaxLength(1000);
            entity.Property(e => e.PendingContextUntil).HasColumnName("pending_context_until");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("NOW()");
            entity.HasIndex(e => new { e.UserId, e.UpdatedAt });
            // The onboarding resume looks up one thread per user by kind.
            entity.HasIndex(e => new { e.UserId, e.Kind });
            entity.HasOne(e => e.User).WithMany()
                .HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AiChatMessage>(entity =>
        {
            entity.ToTable("ai_chat_messages");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.ThreadId).HasColumnName("thread_id");
            entity.Property(e => e.Role).HasColumnName("role").HasConversion<int>();
            entity.Property(e => e.Content).HasColumnName("content").IsRequired();
            entity.Property(e => e.PromptVersionId).HasColumnName("prompt_version_id");
            entity.Property(e => e.ImageUrl).HasColumnName("image_url");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.HasIndex(e => new { e.ThreadId, e.CreatedAt });
            entity.HasOne(e => e.Thread).WithMany(t => t.Messages)
                .HasForeignKey(e => e.ThreadId).OnDelete(DeleteBehavior.Cascade);
        });

        // AuditLog configuration
        modelBuilder.Entity<AuditLog>(entity =>
        {
            entity.ToTable("audit_logs");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.Action).HasColumnName("action").HasMaxLength(50).IsRequired();
            entity.Property(e => e.EntityType).HasColumnName("entity_type").HasMaxLength(100).IsRequired();
            entity.Property(e => e.EntityId).HasColumnName("entity_id").HasMaxLength(100).IsRequired();
            entity.Property(e => e.Details).HasColumnName("details");
            entity.Property(e => e.IpAddress).HasColumnName("ip_address").HasMaxLength(45);
            entity.Property(e => e.ImpersonatorId).HasColumnName("impersonator_id");
            entity.Property(e => e.Timestamp).HasColumnName("timestamp").HasDefaultValueSql("NOW()");
            entity.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.SetNull);
        });

        // McpUsageLog configuration
        modelBuilder.Entity<McpUsageLog>(entity =>
        {
            entity.ToTable("mcp_usage_logs");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.GrantId).HasColumnName("grant_id");
            entity.Property(e => e.Kind).HasColumnName("kind").HasMaxLength(10).HasDefaultValue("tool").IsRequired();
            entity.Property(e => e.UserId).HasColumnName("user_id").IsRequired();
            entity.Property(e => e.ToolName).HasColumnName("tool_name").HasMaxLength(100).IsRequired();
            entity.Property(e => e.Parameters).HasColumnName("parameters").HasColumnType("jsonb");
            entity.Property(e => e.Success).HasColumnName("success").IsRequired();
            entity.Property(e => e.ErrorMessage).HasColumnName("error_message").HasMaxLength(1000);
            entity.Property(e => e.ExecutionTimeMs).HasColumnName("execution_time_ms").IsRequired();
            entity.Property(e => e.Timestamp).HasColumnName("timestamp").HasDefaultValueSql("NOW()");
            entity.HasIndex(e => new { e.UserId, e.Timestamp });
            entity.HasIndex(e => e.GrantId);
            entity.HasIndex(e => e.ToolName);
            entity.HasOne(e => e.Grant).WithMany().HasForeignKey(e => e.GrantId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        // OAuth authorization server (docs/MCP.md#connect-with-oauth)
        modelBuilder.Entity<OAuthClient>(entity =>
        {
            entity.ToTable("oauth_clients");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.ClientId).HasColumnName("client_id").HasMaxLength(512).IsRequired();
            entity.Property(e => e.Name).HasColumnName("name").HasMaxLength(100).IsRequired();
            entity.Property(e => e.LogoUri).HasColumnName("logo_uri").HasMaxLength(512);
            entity.Property(e => e.ClientUri).HasColumnName("client_uri").HasMaxLength(512);
            entity.Property(e => e.RedirectUris).HasColumnName("redirect_uris").HasColumnType("text[]").IsRequired();
            entity.Property(e => e.Source).HasColumnName("source").HasMaxLength(20).IsRequired();
            entity.Property(e => e.VerifiedHost).HasColumnName("verified_host").HasMaxLength(255);
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.MetadataFetchedAt).HasColumnName("metadata_fetched_at");
            entity.Ignore(e => e.IsFirstParty);
            entity.HasIndex(e => e.ClientId).IsUnique();
        });

        modelBuilder.Entity<OAuthGrant>(entity =>
        {
            entity.ToTable("oauth_grants");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.UserId).HasColumnName("user_id").IsRequired();
            entity.Property(e => e.ClientId).HasColumnName("client_id").IsRequired();
            entity.Property(e => e.Scopes).HasColumnName("scopes").HasColumnType("text[]").IsRequired();
            entity.Property(e => e.HouseholdMode).HasColumnName("household_mode").HasMaxLength(10).IsRequired();
            entity.Property(e => e.HouseholdIds).HasColumnName("household_ids").HasColumnType("uuid[]").IsRequired();
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.LastUsedAt).HasColumnName("last_used_at");
            entity.Property(e => e.RevokedAt).HasColumnName("revoked_at");
            entity.Ignore(e => e.IsActive);
            // One live grant per user and client. A new consent replaces it.
            entity.HasIndex(e => new { e.UserId, e.ClientId }).IsUnique().HasFilter("revoked_at IS NULL");
            entity.HasIndex(e => e.ClientId);
            entity.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(e => e.Client).WithMany().HasForeignKey(e => e.ClientId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<OAuthAuthorizationRequest>(entity =>
        {
            entity.ToTable("oauth_authorization_requests");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.RequestHash).HasColumnName("request_hash").HasMaxLength(64).IsRequired();
            entity.Property(e => e.ClientId).HasColumnName("client_id").IsRequired();
            entity.Property(e => e.RedirectUri).HasColumnName("redirect_uri").HasMaxLength(512).IsRequired();
            entity.Property(e => e.RequestedScopes).HasColumnName("requested_scopes").HasColumnType("text[]").IsRequired();
            entity.Property(e => e.State).HasColumnName("state").HasMaxLength(512);
            entity.Property(e => e.CodeChallenge).HasColumnName("code_challenge").HasMaxLength(128).IsRequired();
            entity.Property(e => e.Audience).HasColumnName("audience").HasMaxLength(10).IsRequired();
            entity.Property(e => e.Status).HasColumnName("status").HasMaxLength(10).IsRequired();
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.GrantId).HasColumnName("grant_id");
            entity.Property(e => e.CodeHash).HasColumnName("code_hash").HasMaxLength(64);
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.ExpiresAt).HasColumnName("expires_at").IsRequired();
            entity.HasIndex(e => e.RequestHash).IsUnique();
            entity.HasIndex(e => e.CodeHash).IsUnique().HasFilter("code_hash IS NOT NULL");
            entity.HasIndex(e => e.ExpiresAt);
            entity.HasOne(e => e.Client).WithMany().HasForeignKey(e => e.ClientId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<OAuthToken>(entity =>
        {
            entity.ToTable("oauth_tokens");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.GrantId).HasColumnName("grant_id").IsRequired();
            entity.Property(e => e.FamilyId).HasColumnName("family_id").IsRequired();
            entity.Property(e => e.Kind).HasColumnName("kind").HasMaxLength(10).IsRequired();
            entity.Property(e => e.Audience).HasColumnName("audience").HasMaxLength(10).IsRequired();
            entity.Property(e => e.TokenHash).HasColumnName("token_hash").HasMaxLength(64).IsRequired();
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.ExpiresAt).HasColumnName("expires_at").IsRequired();
            entity.Property(e => e.UsedAt).HasColumnName("used_at");
            entity.Property(e => e.RevokedAt).HasColumnName("revoked_at");
            entity.HasIndex(e => e.TokenHash).IsUnique();
            entity.HasIndex(e => e.FamilyId);
            entity.HasIndex(e => e.GrantId);
            entity.HasOne(e => e.Grant).WithMany().HasForeignKey(e => e.GrantId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PendingToolAction>(entity =>
        {
            entity.ToTable("pending_tool_actions");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.UserId).HasColumnName("user_id").IsRequired();
            entity.Property(e => e.GrantId).HasColumnName("grant_id");
            entity.Property(e => e.Tool).HasColumnName("tool").HasMaxLength(64).IsRequired();
            entity.Property(e => e.Mode).HasColumnName("mode").HasMaxLength(64).IsRequired();
            entity.Property(e => e.ArgumentsJson).HasColumnName("arguments_json").HasColumnType("text").IsRequired();
            entity.Property(e => e.ArgumentsHash).HasColumnName("arguments_hash").HasMaxLength(64).IsRequired();
            entity.Property(e => e.FactsHash).HasColumnName("facts_hash").HasMaxLength(64).IsRequired();
            entity.Property(e => e.TokenHash).HasColumnName("token_hash").HasMaxLength(64).IsRequired();
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.ExpiresAt).HasColumnName("expires_at").IsRequired();
            entity.Property(e => e.UsedAt).HasColumnName("used_at");
            entity.HasIndex(e => e.TokenHash).IsUnique();
            entity.HasIndex(e => new { e.UserId, e.CreatedAt });
            entity.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PhotoUpload>(entity =>
        {
            entity.ToTable("photo_uploads");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.UserId).HasColumnName("user_id").IsRequired();
            entity.Property(e => e.TokenHash).HasColumnName("token_hash").HasMaxLength(64).IsRequired();
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.ExpiresAt).HasColumnName("expires_at").IsRequired();
            entity.Property(e => e.UploadedAt).HasColumnName("uploaded_at");
            entity.Property(e => e.StorageKey).HasColumnName("storage_key").HasMaxLength(256);
            entity.HasIndex(e => e.TokenHash).IsUnique();
            entity.HasIndex(e => new { e.UserId, e.CreatedAt });
            entity.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<McpTask>(entity =>
        {
            entity.ToTable("mcp_tasks");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasMaxLength(64);
            entity.Property(e => e.UserId).HasColumnName("user_id").IsRequired();
            entity.Property(e => e.GrantId).HasColumnName("grant_id");
            entity.Property(e => e.Status).HasColumnName("status").HasMaxLength(16).IsRequired();
            entity.Property(e => e.StatusMessage).HasColumnName("status_message").HasMaxLength(500);
            entity.Property(e => e.ResultJson).HasColumnName("result_json").HasColumnType("jsonb");
            entity.Property(e => e.ErrorJson).HasColumnName("error_json").HasColumnType("jsonb");
            entity.Property(e => e.TtlSeconds).HasColumnName("ttl_seconds").IsRequired();
            entity.Property(e => e.PollIntervalMs).HasColumnName("poll_interval_ms").IsRequired();
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("NOW()");
            entity.HasIndex(e => new { e.UserId, e.CreatedAt });
            entity.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<DeletedRecord>(entity =>
        {
            entity.ToTable("deleted_records");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.UserId).HasColumnName("user_id").IsRequired();
            entity.Property(e => e.EntityType).HasColumnName("entity_type").HasMaxLength(32).IsRequired();
            entity.Property(e => e.EntityId).HasColumnName("entity_id").IsRequired();
            entity.Property(e => e.DeletedAt).HasColumnName("deleted_at").HasDefaultValueSql("NOW()");
            entity.HasIndex(e => new { e.UserId, e.DeletedAt });
            entity.HasOne<User>().WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<IdempotencyKey>(entity =>
        {
            entity.ToTable("idempotency_keys");
            entity.HasKey(e => new { e.UserId, e.Key });
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.Key).HasColumnName("key").HasMaxLength(128);
            entity.Property(e => e.RequestHash).HasColumnName("request_hash").HasMaxLength(64).IsRequired();
            entity.Property(e => e.StatusCode).HasColumnName("status_code");
            entity.Property(e => e.ContentType).HasColumnName("content_type").HasMaxLength(200);
            entity.Property(e => e.ResponseBody).HasColumnName("response_body");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.CompletedAt).HasColumnName("completed_at");
            entity.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<DeviceToken>(entity =>
        {
            entity.ToTable("device_tokens");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id");
            entity.Property(e => e.UserId).HasColumnName("user_id").IsRequired();
            entity.Property(e => e.Platform).HasColumnName("platform").HasMaxLength(16).IsRequired();
            entity.Property(e => e.Token).HasColumnName("token").HasMaxLength(1024).IsRequired();
            entity.Property(e => e.DeviceName).HasColumnName("device_name").HasMaxLength(100);
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.LastSeenAt).HasColumnName("last_seen_at").HasDefaultValueSql("NOW()");
            entity.HasIndex(e => e.Token).IsUnique();
            entity.HasIndex(e => e.UserId);
            entity.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        // Subscription configuration (backend-owned billing state)
        modelBuilder.Entity<Subscription>(entity =>
        {
            entity.ToTable("subscriptions");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.UserId).HasColumnName("user_id");
            entity.Property(e => e.Plan).HasColumnName("plan").HasMaxLength(20).HasDefaultValue("free");
            entity.Property(e => e.Status).HasColumnName("status").HasMaxLength(20).HasDefaultValue("none");
            entity.Property(e => e.IsLifetime).HasColumnName("is_lifetime").HasDefaultValue(false);
            entity.Property(e => e.PaddleCustomerId).HasColumnName("paddle_customer_id").HasMaxLength(100);
            entity.Property(e => e.PaddleSubscriptionId).HasColumnName("paddle_subscription_id").HasMaxLength(100);
            entity.Property(e => e.PaddlePriceId).HasColumnName("paddle_price_id").HasMaxLength(100);
            entity.Property(e => e.CurrentPeriodEnd).HasColumnName("current_period_end");
            entity.Property(e => e.TrialEndsAt).HasColumnName("trial_ends_at");
            entity.Property(e => e.CanceledAt).HasColumnName("canceled_at");
            entity.Property(e => e.NextBilledAt).HasColumnName("next_billed_at");
            entity.Property(e => e.ScheduledChangeAction).HasColumnName("scheduled_change_action").HasMaxLength(20);
            entity.Property(e => e.ScheduledChangeAt).HasColumnName("scheduled_change_at");
            entity.Property(e => e.PaddleUpdatedAt).HasColumnName("paddle_updated_at");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("NOW()");
            entity.HasIndex(e => e.UserId).IsUnique();
            entity.HasIndex(e => e.PaddleSubscriptionId);
            entity.HasIndex(e => e.PaddleCustomerId);
            entity.HasOne(e => e.User).WithMany().HasForeignKey(e => e.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        // RecipeNutritionSnapshot configuration (retained nutrition, valid only while it describes the recipe)
        modelBuilder.Entity<RecipeNutritionSnapshot>(entity =>
        {
            entity.ToTable("recipe_nutrition_snapshots");
            entity.HasKey(e => e.RecipeId);
            entity.Property(e => e.RecipeId).HasColumnName("recipe_id");
            entity.Property(e => e.Calories).HasColumnName("calories").HasPrecision(8, 2);
            entity.Property(e => e.ProteinGrams).HasColumnName("protein_grams").HasPrecision(8, 2);
            entity.Property(e => e.CarbsGrams).HasColumnName("carbs_grams").HasPrecision(8, 2);
            entity.Property(e => e.FatGrams).HasColumnName("fat_grams").HasPrecision(8, 2);
            entity.Property(e => e.FiberGrams).HasColumnName("fiber_grams").HasPrecision(8, 2);
            entity.Property(e => e.Servings).HasColumnName("servings");
            entity.Property(e => e.IngredientsFingerprint).HasColumnName("ingredients_fingerprint").HasMaxLength(64).IsRequired();
            entity.Property(e => e.Source).HasColumnName("source").HasMaxLength(20).IsRequired();
            entity.Property(e => e.CapturedAt).HasColumnName("captured_at").HasDefaultValueSql("NOW()");
            entity.Ignore(e => e.PerServing);
            entity.HasOne<Recipe>().WithOne().HasForeignKey<RecipeNutritionSnapshot>(e => e.RecipeId).OnDelete(DeleteBehavior.Cascade);
        });

        // BillingPlan configuration (the Pro catalogue, mirrored from Paddle prices)
        modelBuilder.Entity<BillingPlan>(entity =>
        {
            entity.ToTable("billing_plans");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.Name).HasColumnName("name").HasMaxLength(100).IsRequired();
            entity.Property(e => e.Description).HasColumnName("description").HasMaxLength(500);
            entity.Property(e => e.Interval).HasColumnName("interval").HasMaxLength(10).IsRequired();
            entity.Property(e => e.AmountCents).HasColumnName("amount_cents");
            entity.Property(e => e.Currency).HasColumnName("currency").HasMaxLength(3).IsRequired();
            entity.Property(e => e.TrialDays).HasColumnName("trial_days");
            entity.Property(e => e.PaddleProductId).HasColumnName("paddle_product_id").HasMaxLength(100).IsRequired();
            entity.Property(e => e.PaddlePriceId).HasColumnName("paddle_price_id").HasMaxLength(100).IsRequired();
            entity.Property(e => e.IsActive).HasColumnName("is_active");
            entity.Property(e => e.SortOrder).HasColumnName("sort_order");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.ArchivedAt).HasColumnName("archived_at");
            entity.HasIndex(e => e.PaddlePriceId).IsUnique();
            entity.HasIndex(e => new { e.IsActive, e.SortOrder });
        });

        // BillingDiscount configuration (Paddle discounts created from the admin page)
        modelBuilder.Entity<BillingDiscount>(entity =>
        {
            entity.ToTable("billing_discounts");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.Label).HasColumnName("label").HasMaxLength(100).IsRequired();
            entity.Property(e => e.Code).HasColumnName("code").HasMaxLength(32);
            entity.Property(e => e.Type).HasColumnName("type").HasMaxLength(20).IsRequired();
            entity.Property(e => e.Amount).HasColumnName("amount").HasPrecision(10, 2);
            entity.Property(e => e.Currency).HasColumnName("currency").HasMaxLength(3).IsRequired();
            entity.Property(e => e.Recurring).HasColumnName("recurring");
            entity.Property(e => e.MaximumRecurringIntervals).HasColumnName("maximum_recurring_intervals");
            entity.Property(e => e.ExpiresAt).HasColumnName("expires_at");
            entity.Property(e => e.PlanIds).HasColumnName("plan_ids");
            entity.Property(e => e.PaddleDiscountId).HasColumnName("paddle_discount_id").HasMaxLength(100).IsRequired();
            entity.Property(e => e.IsActive).HasColumnName("is_active");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("NOW()");
            entity.Ignore(e => e.IsAutomatic);
            entity.HasIndex(e => e.PaddleDiscountId).IsUnique();
            entity.HasIndex(e => e.Code).IsUnique().HasFilter("code IS NOT NULL");
        });

        // PaddleWebhookEvent configuration (webhook idempotency)
        modelBuilder.Entity<PaddleWebhookEvent>(entity =>
        {
            entity.ToTable("paddle_webhook_events");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.EventId).HasColumnName("event_id").HasMaxLength(100).IsRequired();
            entity.Property(e => e.EventType).HasColumnName("event_type").HasMaxLength(100).IsRequired();
            entity.Property(e => e.ReceivedAt).HasColumnName("received_at").HasDefaultValueSql("NOW()");
            entity.HasIndex(e => e.EventId).IsUnique();
        });

        // Feature flags: only an administrator's changes are stored; the catalog carries the defaults.
        modelBuilder.Entity<FeatureFlag>(entity =>
        {
            entity.ToTable("feature_flags");
            entity.HasKey(e => e.Key);
            entity.Property(e => e.Key).HasColumnName("key").HasMaxLength(64);
            entity.Property(e => e.Description).HasColumnName("description").HasMaxLength(256).IsRequired();
            entity.Property(e => e.DefaultEnabled).HasColumnName("default_enabled");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.UpdatedByUserId).HasColumnName("updated_by_user_id");
        });

        modelBuilder.Entity<FeatureFlagOverride>(entity =>
        {
            entity.ToTable("feature_flag_overrides");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.FlagKey).HasColumnName("flag_key").HasMaxLength(64).IsRequired();
            entity.Property(e => e.HouseholdId).HasColumnName("household_id");
            entity.Property(e => e.Enabled).HasColumnName("enabled");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.UpdatedByUserId).HasColumnName("updated_by_user_id");
            entity.HasIndex(e => new { e.FlagKey, e.HouseholdId }).IsUnique();
            entity.HasIndex(e => e.HouseholdId);
            entity.HasOne(e => e.Household).WithMany()
                .HasForeignKey(e => e.HouseholdId).OnDelete(DeleteBehavior.Cascade);
        });

        // Allowance overrides by user, household or billing plan. One row per subject and line;
        // a null line covers every line, so nulls must not be distinct in the unique index.
        modelBuilder.Entity<UsageLimitOverride>(entity =>
        {
            entity.ToTable("usage_limit_overrides");
            entity.HasKey(e => e.Id);
            entity.Property(e => e.Id).HasColumnName("id").HasDefaultValueSql("gen_random_uuid()");
            entity.Property(e => e.Scope).HasColumnName("scope").HasConversion<int>();
            entity.Property(e => e.SubjectId).HasColumnName("subject_id");
            entity.Property(e => e.Line).HasColumnName("line").HasMaxLength(32);
            entity.Property(e => e.DailyRequests).HasColumnName("daily_requests");
            entity.Property(e => e.DailyTokens).HasColumnName("daily_tokens");
            entity.Property(e => e.DailyCostMicros).HasColumnName("daily_cost_micros");
            entity.Property(e => e.MonthlyCostMicros).HasColumnName("monthly_cost_micros");
            entity.Property(e => e.Note).HasColumnName("note").HasMaxLength(500);
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasDefaultValueSql("NOW()");
            entity.Property(e => e.UpdatedByUserId).HasColumnName("updated_by_user_id");
            entity.Ignore(e => e.Values);
            entity.HasIndex(e => new { e.Scope, e.SubjectId, e.Line }).IsUnique().AreNullsDistinct(false);
        });

        SeedAchievements(modelBuilder);
        ConfigureSlugs(modelBuilder);
    }

    /// <summary>
    /// Every record a page names by slug (#279): a required column, unique in its table. A row the migration added
    /// the column to holds an empty slug until <see cref="SlugBackfill"/> fills it, so the index leaves those out.
    /// </summary>
    private static void ConfigureSlugs(ModelBuilder modelBuilder)
    {
        foreach (var type in modelBuilder.Model.GetEntityTypes().Where(t => typeof(ISlugged).IsAssignableFrom(t.ClrType) && !t.IsOwned()).ToList())
        {
            var entity = modelBuilder.Entity(type.ClrType);
            entity.Property(nameof(ISlugged.Slug)).HasColumnName("slug").HasMaxLength(Slugs.MaxLength).IsRequired();
            entity.HasIndex(nameof(ISlugged.Slug)).IsUnique().HasFilter("slug <> ''");
        }
    }

    private static void SeedAchievements(ModelBuilder modelBuilder)
    {
        static Guid AchId(int n) => Guid.Parse($"ac000000-0000-0000-0000-{n:D12}");

        modelBuilder.Entity<Achievement>().HasData(
            // Nutrition - meals logged
            new Achievement { Id = AchId(1), Name = "First Meal", Slug = "first-meal", Description = "Log your first meal", Category = "nutrition", CriteriaType = "meals_logged", Threshold = 1, Points = 10 },
            new Achievement { Id = AchId(2), Name = "Getting Started", Slug = "getting-started", Description = "Log 10 meals", Category = "nutrition", CriteriaType = "meals_logged", Threshold = 10, Points = 25 },
            new Achievement { Id = AchId(3), Name = "Century Club", Slug = "century-club", Description = "Log 100 meals", Category = "nutrition", CriteriaType = "meals_logged", Threshold = 100, Points = 100 },
            new Achievement { Id = AchId(4), Name = "Half Grand", Slug = "half-grand", Description = "Log 500 meals", Category = "nutrition", CriteriaType = "meals_logged", Threshold = 500, Points = 250 },

            // Consistency - nutrition streak
            new Achievement { Id = AchId(5), Name = "Three-Day Runner", Slug = "three-day-runner", Description = "Log meals 3 days in a row", Category = "consistency", CriteriaType = "streak_nutrition", Threshold = 3, Points = 15 },
            new Achievement { Id = AchId(6), Name = "One-Week Warrior", Slug = "one-week-warrior", Description = "Log meals 7 days in a row", Category = "consistency", CriteriaType = "streak_nutrition", Threshold = 7, Points = 50 },
            new Achievement { Id = AchId(7), Name = "Two-Week Titan", Slug = "two-week-titan", Description = "Log meals 14 days in a row", Category = "consistency", CriteriaType = "streak_nutrition", Threshold = 14, Points = 100 },
            new Achievement { Id = AchId(8), Name = "Monthly Master", Slug = "monthly-master", Description = "Log meals 30 days in a row", Category = "consistency", CriteriaType = "streak_nutrition", Threshold = 30, Points = 250 },
            new Achievement { Id = AchId(9), Name = "Quarter-Year Habit", Slug = "quarter-year-habit", Description = "Log meals 90 days in a row", Category = "consistency", CriteriaType = "streak_nutrition", Threshold = 90, Points = 500 },

            // Workout
            new Achievement { Id = AchId(10), Name = "First Rep", Slug = "first-rep", Description = "Log your first workout", Category = "workout", CriteriaType = "workouts_logged", Threshold = 1, Points = 10 },
            new Achievement { Id = AchId(11), Name = "Gym Regular", Slug = "gym-regular", Description = "Log 10 workouts", Category = "workout", CriteriaType = "workouts_logged", Threshold = 10, Points = 50 },
            new Achievement { Id = AchId(12), Name = "Iron Habit", Slug = "iron-habit", Description = "Log 50 workouts", Category = "workout", CriteriaType = "workouts_logged", Threshold = 50, Points = 200 },
            new Achievement { Id = AchId(13), Name = "Workout Week", Slug = "workout-week", Description = "Complete workouts 7 days in a row", Category = "workout", CriteriaType = "streak_workout", Threshold = 7, Points = 75 },

            // Body measurements
            new Achievement { Id = AchId(14), Name = "Baseline Set", Slug = "baseline-set", Description = "Record your first body measurement", Category = "milestone", CriteriaType = "body_measurements_logged", Threshold = 1, Points = 10 },
            new Achievement { Id = AchId(15), Name = "Body Tracker", Slug = "body-tracker", Description = "Record 10 body measurements", Category = "milestone", CriteriaType = "body_measurements_logged", Threshold = 10, Points = 50 },

            // Recipes
            new Achievement { Id = AchId(16), Name = "Kitchen Opener", Slug = "kitchen-opener", Description = "Create your first recipe", Category = "nutrition", CriteriaType = "recipes_created", Threshold = 1, Points = 15 },
            new Achievement { Id = AchId(17), Name = "Chef's Shelf", Slug = "chef-s-shelf", Description = "Create 10 recipes", Category = "nutrition", CriteriaType = "recipes_created", Threshold = 10, Points = 75 },

            // Points milestones (meta)
            new Achievement { Id = AchId(18), Name = "Bronze Badge", Slug = "bronze-badge", Description = "Earn 100 achievement points", Category = "milestone", CriteriaType = "points_total", Threshold = 100, Points = 0 },
            new Achievement { Id = AchId(19), Name = "Silver Badge", Slug = "silver-badge", Description = "Earn 500 achievement points", Category = "milestone", CriteriaType = "points_total", Threshold = 500, Points = 0 },
            new Achievement { Id = AchId(20), Name = "Gold Badge", Slug = "gold-badge", Description = "Earn 1500 achievement points", Category = "milestone", CriteriaType = "points_total", Threshold = 1500, Points = 0 }
        );
    }
}
