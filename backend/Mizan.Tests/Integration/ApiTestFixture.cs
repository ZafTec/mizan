using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Mizan.Api.Authentication;
using Mizan.Application.Exceptions;
using Mizan.Application.Interfaces;
using Mizan.Domain.Entities;
using Mizan.Domain.Identity;
using Mizan.Infrastructure.Data;
using Mizan.Infrastructure.Billing;
using Mizan.Infrastructure.Data.Seed;
using Mizan.Infrastructure.Outbox;
using Mizan.Infrastructure.Telegram;
using Mizan.Contracts.Telegram;
using Testcontainers.PostgreSql;
using Xunit;

namespace Mizan.Tests.Integration;

public sealed class ApiTestFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    private static readonly string[] TablesToTruncate = new[]
    {
        // ai_eval_cases is deliberately absent: the synthetic suite is seeded
        // by the migration and the publish gate has nothing to check without it.
        "ai_eval_runs",
        "email_messages",
        "announcements",
        "contact_submissions",
        "support_notes",
        "feature_flag_overrides",
        "feature_flags",
        "usage_limit_overrides",
        "billing_discounts",
        "billing_plans",
        "recipe_nutrition_snapshots",
        "ai_prompt_versions",
        "ai_prompts",
        "ai_usage_logs",
        "user_ai_consents",
        "chat_messages",
        "chat_conversations",
        "trainer_client_relationships",
        "oauth_tokens",
        "oauth_authorization_requests",
        "oauth_grants",
        "oauth_clients",
        "mcp_usage_logs",
        "goal_progress",
        "user_goals",
        "price_reports",
        "food_prices",
        "price_source_aliases",
        "food_purchases",
        "price_sources",
        // Put back below: the migration seeds the default region.
        "price_regions",
        "shopping_list_items",
        "shopping_lists",
        "plan_entries",
        "prep_sessions",
        "meal_plans",
        "notifications",
        "food_diary_entries",
        "favorite_recipes",
        "recipe_ingredients",
        "recipes",
        "foods",
        "household_members",
        "households",
        "subscriptions",
        "audit_logs",
        "outbox_jobs",
        "telegram_updates",
        // Runtime settings an admin test set; data_protection_keys stays, like a real key ring.
        "system_settings",
        "user_activity_counters",

        // The seeded catalogs. They are truncated deliberately and then put
        // back from CatalogSeed below: leaving them alone did not work,
        // because TRUNCATE users CASCADE reaches exercises through their
        // owner column anyway. A test that ran second saw an empty catalog.
        "workout_template_exercises",
        "workout_templates",
        "exercises",
        "user_achievements",
        "achievements",
        "users"
    };

    private readonly PostgreSqlContainer? _dbContainer;
    private readonly string _connectionString;
    private readonly string? _redisConnectionString;

    public ApiTestFixture()
    {
        // Check if we should use InMemory database (for local unit testing)
        var useInMemory = Environment.GetEnvironmentVariable("USE_INMEMORY_DATABASE")?.ToLower() == "true";

        if (useInMemory)
        {
            // Use InMemory database for fast local testing
            _connectionString = "inmemory";
            _dbContainer = null;
        }
        else
        {
            // Try multiple environment variable formats for real database
            var existingConnString = Environment.GetEnvironmentVariable("TEST_DB_CONNECTION")
                ?? Environment.GetEnvironmentVariable("ConnectionStrings__PostgreSQL")
                ?? Environment.GetEnvironmentVariable("ConnectionStrings:PostgreSQL");

            if (!string.IsNullOrWhiteSpace(existingConnString))
            {
                // This suite TRUNCATEs users, foods, households, subscriptions
                // and most of the schema on every test via ResetDatabaseAsync.
                // An ambient ConnectionStrings__PostgreSQL - the one the real
                // backend container runs on - pointed here once and wiped the
                // dev database. Refuse anything whose database name does not
                // say "test": run `docker-compose --profile test up test`,
                // which does not inherit that variable, instead.
                var dbName = new Npgsql.NpgsqlConnectionStringBuilder(existingConnString).Database;
                if (dbName is null || !dbName.Contains("test", StringComparison.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException(
                        $"Refusing to run the integration suite against database '{dbName}' - " +
                        "it does not look like a test database and this suite truncates its schema. " +
                        "Use `docker-compose --profile test up test`, or set TEST_DB_CONNECTION to a " +
                        "database whose name contains \"test\".");
                }

                // Using existing DB connection (CI/CD pipeline)
                _connectionString = existingConnString;
                _dbContainer = null;
            }
            else
            {
                // Create Testcontainers PostgreSQL for local integration testing
                _dbContainer = new PostgreSqlBuilder("postgres:18-alpine")
                    .WithDatabase("mizan_test")
                    .WithUsername("mizan")
                    .WithPassword("mizan_test_password")
                    .Build();
                _connectionString = string.Empty; // Will be set in InitializeAsync
            }
        }


        _redisConnectionString = Environment.GetEnvironmentVariable("ConnectionStrings__Redis");
    }


    /// <summary>The API's service registrations as Program made them, before the test replacements.</summary>
    public IReadOnlyList<ServiceDescriptor> Registrations { get; private set; } = [];

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("Mcp:ServiceApiKey", "test-api-key");
        builder.UseSetting("Mcp:AdminServiceApiKey", "test-admin-api-key");

        builder.ConfigureAppConfiguration((context, config) =>
        {
            var connString = !string.IsNullOrEmpty(_connectionString)
                ? _connectionString
                : _dbContainer?.GetConnectionString() ?? throw new InvalidOperationException("No DB connection string available");

            var settings = new Dictionary<string, string?>
            {
                ["ConnectionStrings:PostgreSQL"] = connString,
                ["ConnectionStrings:Redis"] = _redisConnectionString,
                ["Mcp:ServiceApiKey"] = "test-api-key",
                ["Mcp:AdminServiceApiKey"] = "test-admin-api-key",
                ["RateLimits:AuthCredentials:PermitLimit"] = "10000",
                ["RateLimits:AuthEmail:PermitLimit"] = "10000",
                // The dispatcher's own loop is off in tests. A background timer
                // would make every assertion about queued work a race; the
                // tests drive it themselves through DrainOutboxAsync.
                ["Outbox:Enabled"] = "false",
                ["RateLimits:OAuth:PermitLimit"] = "100000",
                ["RateLimits:OAuthRegister:PermitLimit"] = "100000",
            };

            config.AddInMemoryCollection(settings);
        });

        builder.ConfigureTestServices(services =>
        {
            // As the API registered them, before this fixture replaces any (ConfigurationAllowlistTests).
            Registrations = services.ToList();

            // Remove existing DbContext registration
            var dbDescriptor = services.SingleOrDefault(
                d => d.ServiceType == typeof(DbContextOptions<MizanDbContext>));
            if (dbDescriptor != null) services.Remove(dbDescriptor);

            if (_connectionString == "inmemory")
            {
                // Use InMemory database for fast local unit testing
                services.AddDbContext<MizanDbContext>(options =>
                    options
                        .UseInMemoryDatabase(Guid.NewGuid().ToString())
                        .AddInterceptors(new ActivityCounterInterceptor()));
            }
            else
            {
                var connString = !string.IsNullOrEmpty(_connectionString)
                    ? _connectionString
                    : _dbContainer?.GetConnectionString() ?? throw new InvalidOperationException("No DB connection string available");

                // Rebuilding the options here drops the interceptors the real
                // DI wires up, so they are re-added rather than silently lost -
                // without the counter interceptor no test would exercise it.
                services.AddDbContext<MizanDbContext>(options =>
                    options
                        .UseNpgsql(connString)
                        .AddInterceptors(new ActivityCounterInterceptor(), Commands));
            }

            // Identity mails verification and reset links; tests need to read
            // them, and nothing here should ever open an SMTP connection.
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(Email);

            // Nothing in a test run may reach a real provider. The fake also
            // lets a test decide what came back, which is the only way to
            // exercise the schema-validation path.
            services.RemoveAll<IAiProvider>();
            services.AddSingleton<IAiProvider>(Ai);

            // Metadata clients are described by a document on the open internet.
            // Tests describe them here instead.
            services.RemoveAll<IOAuthClientMetadataFetcher>();
            services.AddSingleton<IOAuthClientMetadataFetcher>(OAuthMetadata);

            // Images named by address are served from here. The real fetcher still validates the address and
            // reads the answer; only the connection is replaced.
            services.AddHttpClient(Mizan.Infrastructure.Media.RemoteImageFetcher.HttpClientName)
                .ConfigurePrimaryHttpMessageHandler(() => RemoteImages);

            // Google's published keys come from here, so the real verifier checks tokens a test signed.
            services.AddHttpClient(Mizan.Infrastructure.Identity.GoogleSignIn.HttpClientName)
                .ConfigurePrimaryHttpMessageHandler(() => Google);

            // Nor may a test push reach Firebase. The fake records what would have been sent.
            services.RemoveAll<IPushSender>();
            services.AddSingleton<IPushSender>(Push);

            // Nothing in a test run may reach Paddle either.
            services.RemoveAll<IPaddleApiClient>();
            services.AddSingleton<IPaddleApiClient>(Paddle);

            // Run now reaches the prices worker over HTTP; a test decides whether one is configured.
            services.RemoveAll<IPricesWorkerClient>();
            services.AddSingleton<IPricesWorkerClient>(PricesWorker);

            // Scheduled work reads the time from here, so a test can stand at 19:30 in someone's zone.
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);

            // The API reaches Telegram only through the bot service; the fake records what it was asked to send.
            services.RemoveAll<ITelegramBotNotifier>();
            services.AddSingleton<ITelegramBotNotifier>(TelegramBot);

            // A controller the impersonation policy does not know about, so a test can show that a
            // new route is closed to an administrator viewing the site as a user until it is classified.
            services.AddControllers().AddApplicationPart(typeof(UnclassifiedTestController).Assembly);

            // Configure minimal logging for tests
            services.AddLogging(logging =>
            {
                logging.SetMinimumLevel(LogLevel.Warning);
                logging.AddFilter("Microsoft", LogLevel.Error);
                logging.AddFilter("System", LogLevel.Error);
                logging.AddFilter("Mizan", LogLevel.Warning);
            });
        });
    }

    public async Task InitializeAsync()
    {
        if (_dbContainer != null)
        {
            await _dbContainer.StartAsync();
            // Update connection string for non-webhost usage
            var field = typeof(ApiTestFixture).GetField("_connectionString", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
            field?.SetValue(this, _dbContainer.GetConnectionString());
        }

        await EnsureDatabaseAsync();
        await ClearCacheAsync();
    }

    /// <summary>
    /// The cache outlives a test run when Redis does. Read models such as the
    /// achievements list are cached under tags, so a table this suite truncates
    /// would otherwise come back from the previous run and break foreign keys.
    /// </summary>
    private async Task ClearCacheAsync()
    {
        if (string.IsNullOrWhiteSpace(_redisConnectionString)) return;

        var options = StackExchange.Redis.ConfigurationOptions.Parse(_redisConnectionString);
        options.AllowAdmin = true;
        options.AbortOnConnectFail = false;
        options.ConnectTimeout = 2000;
        try
        {
            using var redis = await StackExchange.Redis.ConnectionMultiplexer.ConnectAsync(options);
            foreach (var endpoint in redis.GetEndPoints())
                await redis.GetServer(endpoint).FlushDatabaseAsync();
        }
        catch (StackExchange.Redis.RedisException ex)
        {
            // Without Redis the application falls back to its in-process cache, so the
            // suite still runs; say so once instead of failing every test from here.
            Console.WriteLine($"[ApiTestFixture] Redis cache not flushed: {ex.Message}");
        }
    }

    public new async Task DisposeAsync()
    {
        if (_dbContainer != null)
        {
            await _dbContainer.StopAsync();
        }
        await base.DisposeAsync();
    }

    /// <summary>
    /// v2 browsers authenticate with a session cookie, so the fixture issues a
    /// real session row rather than forging a token. Same code path the app
    /// uses, minus the login form.
    /// </summary>
    public HttpClient CreateAuthenticatedClient(Guid userId, string email, string role = "user")
    {
        var token = CreateSessionAsync(userId).GetAwaiter().GetResult();
        var client = CreateClient();
        client.DefaultRequestHeaders.Add("Cookie", $"{SessionCookieName}={token}");
        return client;
    }

    public const string SessionCookieName = "mizan_session";

    public RecordingEmailSender Email { get; } = new();

    public RecordingPushSender Push { get; } = new();

    public ScriptedAiProvider Ai { get; } = new();

    public FakePaddleApiClient Paddle { get; } = new();

    public FakePricesWorker PricesWorker { get; } = new();

    public SettableClock Clock { get; } = new();

    public RecordingTelegramBot TelegramBot { get; } = new();

    public FakeOAuthMetadataFetcher OAuthMetadata { get; } = new();

    public FakeImageHost RemoteImages { get; } = new();

    public FakeGoogle Google { get; } = new();

    public const string PaddleWebhookSecret = "test-paddle-webhook-secret";

    /// <summary>
    /// Counts database round trips. Idle until a test arms it, so it costs
    /// nothing for the runs that do not care.
    /// </summary>
    public CommandCounter Commands { get; } = new() { Enabled = false };

    /// <summary>Arms the counter from zero; disposing the result disarms it.</summary>
    public CommandCounterScope CountCommands() => new(Commands);

    public async Task<string> CreateSessionAsync(Guid userId, DateTime? expiresAt = null)
    {
        var token = SecureToken.Generate();
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MizanDbContext>();
        var now = DateTime.UtcNow;
        db.UserSessions.Add(new UserSession
        {
            Id = Guid.CreateVersion7(),
            UserId = userId,
            TokenHash = SecureToken.Hash(token),
            CreatedAt = now,
            LastSeenAt = now,
            ExpiresAt = expiresAt ?? now.AddDays(7),
        });
        await db.SaveChangesAsync();
        return token;
    }

    public async Task ResetDatabaseAsync()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MizanDbContext>();

        if (db.Database.IsInMemory())
        {
            // For InMemory database, delete all entities manually
            // Since InMemory doesn't support ExecuteSqlRaw
            db.ChatMessages.RemoveRange(db.ChatMessages);
            db.ChatConversations.RemoveRange(db.ChatConversations);
            db.TrainerClientRelationships.RemoveRange(db.TrainerClientRelationships);
            db.McpUsageLogs.RemoveRange(db.McpUsageLogs);
            db.GoalProgress.RemoveRange(db.GoalProgress);
            db.UserGoals.RemoveRange(db.UserGoals);
            db.FoodDiaryEntries.RemoveRange(db.FoodDiaryEntries);
            db.FavoriteRecipes.RemoveRange(db.FavoriteRecipes);
            db.RecipeIngredients.RemoveRange(db.RecipeIngredients);
            db.Recipes.RemoveRange(db.Recipes);
            db.Foods.RemoveRange(db.Foods);
            db.HouseholdMembers.RemoveRange(db.HouseholdMembers);
            db.Households.RemoveRange(db.Households);
            db.Subscriptions.RemoveRange(db.Subscriptions);
            db.AuditLogs.RemoveRange(db.AuditLogs);
            db.Users.RemoveRange(db.Users);
            await db.SaveChangesAsync();
        }
        else
        {
            // TRUNCATE is faster than deleting and recreating for real databases
            var tableList = string.Join(", ", TablesToTruncate.Select(t => $"\"{t}\""));
#pragma warning disable EF1002
            await db.Database.ExecuteSqlRawAsync($"TRUNCATE TABLE {tableList} RESTART IDENTITY CASCADE;");

            // Back to the state the migration leaves behind, so every test
            // starts from the same catalog rather than from whatever the
            // previous one truncated or added. The seed is ON CONFLICT DO
            // NOTHING, so this is safe to run repeatedly.
            await db.Database.ExecuteSqlRawAsync(CatalogSeed.Sql);
            await db.Database.ExecuteSqlRawAsync(
                "INSERT INTO price_regions (code, name, currency, enabled, created_at) VALUES ('ET-AA', 'Addis Ababa', 'ETB', true, NOW()) ON CONFLICT DO NOTHING;");
#pragma warning restore EF1002
        }

        // The settings cache would otherwise keep a value from the table just truncated.
        Services.GetRequiredService<Mizan.Infrastructure.Settings.RuntimeSettingsCache>().Invalidate();
        // A bot a previous test wired to the settings signal is gone by now.
        TelegramBot.OnSettingsChanged = null;
        await SeedRuntimeSettingsAsync(scope.ServiceProvider);
        PricesWorker.Reset();
        Clock.Reset();
        TelegramBot.Reset();
        await ClearCacheAsync();
        // Redis is flushed above, but each node also keeps an in-process copy. Flags and allowance
        // overrides are global reads, so a value cached by the test before must not reach this one.
        await scope.ServiceProvider.GetRequiredService<Microsoft.Extensions.Caching.Hybrid.HybridCache>().RemoveByTagAsync("*");
    }

    /// <summary>
    /// The runtime settings every test starts from, as an administrator would set them in the admin area.
    /// None of them come from configuration any more (docs/ADMIN.md#runtime-settings).
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string> BaselineSettings = new Dictionary<string, string>
    {
        // Small AI ceilings so quota tests exercise the limits in a handful of calls instead of hundreds.
        ["Ai.Free.DailyRequests"] = "3",
        ["Ai.Free.DailyTokens"] = "1000",
        ["Ai.Pro.DailyRequests"] = "10",
        ["Ai.Pro.DailyTokens"] = "5000",
        // Its own line, so a setup conversation's several calls do not land against the tiny free allowance above.
        ["Ai.Onboarding.DailyRequests"] = "20",
        ["Ai.Onboarding.DailyTokens"] = "20000",
        ["Ai.GlobalDailyTokens"] = "4000",
        ["Ai.GlobalDailyCostMicros"] = "1000000000",
        // A bot name, so the link endpoints are live. The API never calls Telegram, so nothing here reaches the network.
        ["Telegram.BotUsername"] = "mizan_test_bot",
        // Webhook tests sign their own payloads with this.
        ["Paddle.WebhookSecret"] = PaddleWebhookSecret,
    };

    private static async Task SeedRuntimeSettingsAsync(IServiceProvider services)
    {
        var settings = services.GetRequiredService<IRuntimeSettings>();
        foreach (var (key, value) in BaselineSettings)
        {
            await settings.SetAsync(key, value, null);
        }
    }

    /// <summary>
    /// Runs the queue to exhaustion, the way the background loop eventually
    /// would. Bounded, because a handler that re-enqueues itself should fail a
    /// test rather than hang one.
    /// </summary>
    public async Task DrainOutboxAsync(int maxPasses = 20)
    {
        var dispatcher = Services.GetServices<IHostedService>().OfType<OutboxDispatcher>().Single();

        for (var pass = 0; pass < maxPasses; pass++)
        {
            if (!await dispatcher.RunOnceAsync(CancellationToken.None)) return;
        }

        throw new InvalidOperationException(
            $"The outbox still had work after {maxPasses} passes.");
    }

    /// <summary>The slug a record got when it was saved (#279), for asserting the links built from it.</summary>
    public async Task<string> SlugAsync<T>(Guid id) where T : class, Mizan.Domain.ISlugged
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MizanDbContext>();
        return await db.Set<T>().AsNoTracking().Where(e => e.Id == id).Select(e => e.Slug).SingleAsync();
    }

    public async Task<User> SeedUserAsync(Guid id, string email, bool emailVerified = true, string role = "user", bool banned = false, DateTime? banExpires = null)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MizanDbContext>();

        var now = DateTime.UtcNow;
        var user = new User
        {
            Id = id,
            Email = email,
            EmailVerified = emailVerified,
            Name = "Test User",
            ThemePreference = "system",
            CompactMode = false,
            ReduceAnimations = false,
            Role = role,
            Banned = banned,
            BanExpires = banExpires,
            CreatedAt = now,
            UpdatedAt = now
        };

        user.SetRoles([role]);
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    /// <summary>
    /// Tool calls are refused unless the user granted that axis, so any test
    /// exercising a tool needs a consent row. Absence means "never asked",
    /// which means no - see <see cref="Domain.Entities.UserAiConsent"/>.
    /// </summary>
    public async Task GrantAiConsentAsync(Guid userId, bool read = true, bool write = true)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MizanDbContext>();

        db.UserAiConsents.Add(new Domain.Entities.UserAiConsent
        {
            UserId = userId,
            Enabled = read,
            ShareNutrition = read,
            ShareTraining = read,
            ShareBody = read,
            AllowWrites = write,
            WriteNutrition = write,
            WriteTraining = write,
            WriteBody = write,
            UpdatedAt = DateTime.UtcNow,
        });

        await db.SaveChangesAsync();
    }

    // Entitlement is resolved from the subscriptions table (see EntitlementService),
    // not a user flag, so tests hitting Pro-gated endpoints need a row here.
    public async Task GrantProAsync(Guid userId)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MizanDbContext>();

        var now = DateTime.UtcNow;
        db.Subscriptions.Add(new Subscription
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Plan = "pro",
            Status = "active",
            IsLifetime = false,
            CurrentPeriodEnd = now.AddDays(30),
            CreatedAt = now,
            UpdatedAt = now
        });
        await db.SaveChangesAsync();
    }

    public async Task GrantProWithPaddleAsync(Guid userId, string paddleCustomerId, string? paddleSubscriptionId)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MizanDbContext>();

        var now = DateTime.UtcNow;
        db.Subscriptions.Add(new Subscription
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Plan = "pro",
            Status = "active",
            IsLifetime = paddleSubscriptionId is null,
            PaddleCustomerId = paddleCustomerId,
            PaddleSubscriptionId = paddleSubscriptionId,
            CurrentPeriodEnd = now.AddDays(30),
            CreatedAt = now,
            UpdatedAt = now
        });
        await db.SaveChangesAsync();
    }

    public async Task<Recipe> SeedRecipeAsync(Guid userId, string title, string description, int servings, int prepTimeMinutes, bool isPublic = false)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MizanDbContext>();

        var now = DateTime.UtcNow;
        var recipe = new Recipe
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Title = title,
            Description = description,
            Servings = servings,
            PrepTimeMinutes = prepTimeMinutes,
            CookTimeMinutes = 15,
            IsPublic = isPublic,
            CreatedAt = now,
            UpdatedAt = now
        };

        db.Recipes.Add(recipe);
        await db.SaveChangesAsync();
        return recipe;
    }

    public async Task<List<Recipe>> GetRecipesByUserId(Guid userId)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MizanDbContext>();
        return await db.Recipes.Where(r => r.UserId == userId).ToListAsync();
    }

    public async Task<List<Food>> GetFoodsByUserId(Guid userId)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MizanDbContext>();
        return await db.Foods.Where(f => f.UserId == userId).ToListAsync();
    }

    /// <summary>Foods with no owner - the shared catalogue.</summary>
    public async Task<List<Food>> GetPublicFoodsAsync()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MizanDbContext>();
        return await db.Foods.Where(f => f.UserId == null).ToListAsync();
    }

    public async Task<List<FoodDiaryEntry>> GetFoodDiaryEntriesByUserId(Guid userId)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MizanDbContext>();
        return await db.FoodDiaryEntries.Where(e => e.UserId == userId).ToListAsync();
    }

    public async Task<Guid> SeedShoppingListAsync(Guid userId, string name)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MizanDbContext>();

        var list = new ShoppingList
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Name = name,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        db.ShoppingLists.Add(list);
        await db.SaveChangesAsync();
        return list.Id;
    }

    public async Task<Food> SeedFoodAsync(string name, decimal caloriesPer100g, decimal proteinPer100g, decimal carbsPer100g, decimal fatPer100g)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MizanDbContext>();

        var now = DateTime.UtcNow;
        var food = new Food
        {
            Id = Guid.NewGuid(),
            Name = name,
            CaloriesPer100g = caloriesPer100g,
            ProteinPer100g = proteinPer100g,
            CarbsPer100g = carbsPer100g,
            FatPer100g = fatPer100g,
            ServingSize = 100,
            ServingUnit = "g",
            IsVerified = true,
            CreatedAt = now,
            UpdatedAt = now
        };

        db.Foods.Add(food);
        await db.SaveChangesAsync();
        return food;
    }

    public async Task<McpUsageLog> SeedMcpUsageLogAsync(Guid grantId, Guid userId, string toolName, bool success, int executionTimeMs)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MizanDbContext>();

        var log = new McpUsageLog
        {
            Id = Guid.NewGuid(),
            GrantId = grantId,
            UserId = userId,
            ToolName = toolName,
            Parameters = "{}",
            Success = success,
            ExecutionTimeMs = executionTimeMs,
            Timestamp = DateTime.UtcNow
        };

        db.McpUsageLogs.Add(log);
        await db.SaveChangesAsync();
        return log;
    }

    public sealed record McpAccess(string Token, Guid GrantId);

    /// <summary>
    /// An OAuth access token for the MCP server, minted directly. The flow itself is
    /// covered in OAuthFlowTests; tests that exercise tools only need a valid token.
    /// Scopes default to everything the user may hold.
    /// </summary>
    public async Task<McpAccess> CreateMcpAccessAsync(Guid userId, string[]? scopes = null, string householdMode = "all", Guid[]? households = null, string audience = "mcp")
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MizanDbContext>();
        var settings = scope.ServiceProvider.GetRequiredService<IOAuthSettings>();
        var isAdmin = await db.Users.Where(u => u.Id == userId).Select(u => u.Role == "admin").SingleAsync();

        var now = DateTime.UtcNow;
        var client = new OAuthClient
        {
            Id = Guid.NewGuid(),
            ClientId = "mzc_" + SecureToken.Generate()[..16],
            Name = "Test Assistant",
            RedirectUris = ["http://localhost:1/cb"],
            Source = audience == "api" ? OAuthClient.SourceFirstParty : OAuthClient.SourceDynamic,
            CreatedAt = now,
        };
        var grant = new OAuthGrant
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            ClientId = client.Id,
            Scopes = Mizan.Contracts.Mcp.McpScopes.Normalize(scopes ?? Mizan.Contracts.Mcp.McpScopes.All.ToArray(), isAdmin),
            HouseholdMode = householdMode,
            HouseholdIds = (households ?? []).ToList(),
            CreatedAt = now,
            UpdatedAt = now,
        };
        db.OAuthClients.Add(client);
        db.OAuthGrants.Add(grant);
        var issued = Mizan.Application.OAuth.OAuthTokens.Issue(db, await settings.GetLifetimesAsync(), grant.Id, Guid.NewGuid(), audience, now);
        await db.SaveChangesAsync();
        return new McpAccess(issued.AccessToken, grant.Id);
    }

    public async Task<List<McpUsageLog>> GetMcpUsageLogsByUserId(Guid userId)
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MizanDbContext>();
        return await db.McpUsageLogs.Where(l => l.UserId == userId).ToListAsync();
    }

    private async Task EnsureDatabaseAsync()
    {
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MizanDbContext>();

        // Skip migrations for InMemory database
        if (db.Database.IsInMemory())
        {
            // InMemory database doesn't support migrations, just ensure it's created
            await db.Database.EnsureCreatedAsync();
            return;
        }

        // EF Core owns every table now, users included.
        try
        {
            await db.Database.MigrateAsync();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"[ApiTestFixture] MigrateAsync failed: {ex.Message}");
            throw; // Fail fast if migrations fail
        }
    }

    // Helper to get environment variable or throw if missing (for legacy tests)
    internal static string GetRequiredEnvironment(string name)
    {
        // For Testcontainers, we don't rely on env vars for connection strings anymore
        if (name == "ConnectionStrings__PostgreSQL") return "ignored";

        var value = Environment.GetEnvironmentVariable(name);
        if (string.IsNullOrWhiteSpace(value))
        {
            // Default fallbacks for tests if env not set
            if (name == "Jwt__Issuer") return "http://localhost:3000";
            if (name == "Jwt__Audience") return "mizan-api";
            return string.Empty;
        }

        return value;
    }
}

/// <summary>
/// A provider that answers with whatever the test told it to, and records
/// what it was asked. Every message it receives is available, so a test can
/// assert on what actually reached the model rather than on what was meant to.
/// </summary>
public sealed class ScriptedAiProvider : IAiProvider
{
    private readonly List<AiCompletionRequest> _calls = new();
    private readonly Queue<Func<AiCompletionRequest, AiCompletionResponse>> _scripted = new();

    public string Model => "test-model";

    public bool IsConfigured { get; set; } = true;

    /// <summary>Answers an unscripted call when it returns something; the default reply otherwise.</summary>
    public Func<AiCompletionRequest, AiCompletionResponse?>? Fallback { get; set; }

    public Task<AiProviderStatus> GetStatusAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(new AiProviderStatus(IsConfigured, Model));

    public IReadOnlyList<AiCompletionRequest> Calls
    {
        get { lock (_calls) return _calls.ToList(); }
    }

    public AiCompletionRequest LastCall
    {
        get { lock (_calls) return _calls[^1]; }
    }

    public void Reset()
    {
        lock (_calls)
        {
            _calls.Clear();
            _scripted.Clear();
            IsConfigured = true;
            Fallback = null;
        }
    }

    /// <summary>The next call answers with this. Unscripted calls echo a default.</summary>
    public void Reply(string content)
    {
        lock (_calls) _scripted.Enqueue(_ => new AiCompletionResponse(content, new AiTokenUsage(40, 12), Model));
    }

    /// <summary>The next call asks for these tools instead of answering.</summary>
    public void CallTools(params (string Name, string Arguments)[] calls)
    {
        var toolCalls = calls
            .Select((call, i) => new AiToolCall($"call-{i}", call.Name, call.Arguments))
            .ToList();

        lock (_calls)
        {
            _scripted.Enqueue(_ => new AiCompletionResponse(string.Empty, new AiTokenUsage(40, 12), Model)
            {
                ToolCalls = toolCalls,
            });
        }
    }

    public void Fail(string message)
    {
        lock (_calls) _scripted.Enqueue(_ => throw new AiUnavailableException(message));
    }

    /// <summary>The next call is refused with this exception, such as a gateway's typed refusal.</summary>
    public void Refuse(Exception refusal)
    {
        lock (_calls) _scripted.Enqueue(_ => throw refusal);
    }

    /// <summary>The next call is refused the way the real client reports a non-success status.</summary>
    public void Reject(int status, string providerMessage, string? param = null)
    {
        lock (_calls) _scripted.Enqueue(_ => throw new AiProviderRejectedException(status, "invalid_request_error", null, param, providerMessage));
    }

    public Task<AiCompletionResponse> CompleteAsync(
        AiCompletionRequest request, CancellationToken cancellationToken = default)
    {
        if (!IsConfigured)
        {
            throw new AiUnavailableException("The assistant is not configured on this server.");
        }

        Func<AiCompletionRequest, AiCompletionResponse> answer;
        lock (_calls)
        {
            _calls.Add(request);
            answer = _scripted.Count > 0
                ? _scripted.Dequeue()
                : request => Fallback?.Invoke(request) ?? new AiCompletionResponse("Noted.", new AiTokenUsage(40, 12), Model);
        }

        var response = answer(request);

        // A real provider cannot ask for a tool it was not offered, and a fake
        // that can would hide the bug where a caller forgets to stop the loop.
        if (request.Tools.Count == 0 && response.ToolCalls.Count > 0)
        {
            response = response with { ToolCalls = [] };
        }

        // Same rule the real client applies: a turn with no prose and no tool
        // calls is an empty response, not a valid answer.
        if (string.IsNullOrWhiteSpace(response.Content) && response.ToolCalls.Count == 0)
        {
            throw new AiUnavailableException("The assistant returned an empty response.");
        }

        return Task.FromResult(response);
    }
}

/// <summary>
/// Captures what identity would have mailed, so a test can follow the same
/// link a user would click.
/// </summary>
public sealed class RecordingEmailSender : IEmailSender
{
    private readonly List<OutgoingEmail> _sent = new();

    public IReadOnlyList<OutgoingEmail> Sent
    {
        get { lock (_sent) return _sent.ToList(); }
    }

    private string? _failure;

    public void Clear()
    {
        lock (_sent)
        {
            _sent.Clear();
            _failure = null;
        }
    }

    /// <summary>Every send throws this until <see cref="Clear"/> or <see cref="Recover"/>, the way a refusing server would.</summary>
    public void FailWith(string message)
    {
        lock (_sent) _failure = message;
    }

    public void Recover()
    {
        lock (_sent) _failure = null;
    }

    public Task SendAsync(OutgoingEmail message, CancellationToken cancellationToken = default)
    {
        lock (_sent)
        {
            if (_failure is not null) throw new InvalidOperationException(_failure);
            _sent.Add(message);
        }
        return Task.CompletedTask;
    }

    /// <summary>The token from the most recent link mailed to this address.</summary>
    public string? LastTokenFor(string email, string pathSegment)
    {
        var message = Sent.LastOrDefault(m =>
            string.Equals(m.To, email, StringComparison.OrdinalIgnoreCase)
            && m.Text.Contains(pathSegment, StringComparison.Ordinal));
        if (message is null) return null;

        var match = System.Text.RegularExpressions.Regex.Match(
            message.Text, pathSegment + @"\?token=([A-Za-z0-9_\-%]+)");
        return match.Success ? Uri.UnescapeDataString(match.Groups[1].Value) : null;
    }
}

/// <summary>The real time until a test sets one; <see cref="Reset"/> goes back to the real time.</summary>
public sealed class SettableClock : TimeProvider
{
    private DateTimeOffset? _now;

    public void Set(DateTimeOffset now) => _now = now;

    public void Reset() => _now = null;

    public override DateTimeOffset GetUtcNow() => _now ?? TimeProvider.System.GetUtcNow();
}

/// <summary>Captures what the API asks the bot service to send to Telegram.</summary>
public sealed class RecordingTelegramBot : ITelegramBotNotifier
{
    private readonly List<TelegramNotifyRequest> _sent = new();

    public bool IsConfigured { get; set; } = true;

    public Task<bool> IsConfiguredAsync(CancellationToken cancellationToken = default) => Task.FromResult(IsConfigured);

    public IReadOnlyList<TelegramNotifyRequest> Sent
    {
        get { lock (_sent) return _sent.ToList(); }
    }

    public void Reset()
    {
        lock (_sent) _sent.Clear();
        IsConfigured = true;
        SettingsChanges = 0;
        OnSettingsChanged = null;
    }

    public Task<TelegramNotifyOutcome> SendAsync(TelegramNotifyRequest request, CancellationToken cancellationToken)
    {
        lock (_sent) _sent.Add(request);
        return Task.FromResult(TelegramNotifyOutcome.Sent);
    }

    /// <summary>How many times the API signalled a Telegram settings change.</summary>
    public int SettingsChanges { get; private set; }

    /// <summary>What the signal reaches, such as a bot service a test runs; nothing when null.</summary>
    public Func<CancellationToken, Task>? OnSettingsChanged { get; set; }

    public async Task SettingsChangedAsync(CancellationToken cancellationToken = default)
    {
        SettingsChanges++;
        if (OnSettingsChanged is { } changed) await changed(cancellationToken);
    }
}

/// <summary>Captures pushes instead of sending them. A test decides how each token answers.</summary>
public sealed class RecordingPushSender : IPushSender
{
    private readonly List<PushMessage> _sent = new();
    private readonly Dictionary<string, PushOutcome> _answers = new();

    public bool IsConfigured { get; set; } = true;

    public Task<bool> IsConfiguredAsync(CancellationToken cancellationToken = default) => Task.FromResult(IsConfigured);

    public IReadOnlyList<PushMessage> Sent
    {
        get { lock (_sent) return _sent.ToList(); }
    }

    public void Reset()
    {
        lock (_sent) _sent.Clear();
        _answers.Clear();
        IsConfigured = true;
    }

    public void Answer(string token, PushOutcome outcome) => _answers[token] = outcome;

    public Task<PushOutcome> SendAsync(PushMessage message, CancellationToken cancellationToken)
    {
        lock (_sent) _sent.Add(message);
        return Task.FromResult(_answers.GetValueOrDefault(message.Token, PushOutcome.Sent));
    }
}

/// <summary>A window during which database round trips are counted.</summary>
public sealed class CommandCounterScope : IDisposable
{
    private readonly CommandCounter _counter;

    public CommandCounterScope(CommandCounter counter)
    {
        _counter = counter;
        _counter.Reset();
        _counter.Enabled = true;
    }

    public int Count => _counter.Count;

    public void Dispose() => _counter.Enabled = false;
}


/// <summary>The web, as far as image addresses go: serves what a test registered, and 404 for anything else.</summary>
public sealed class FakeImageHost : HttpMessageHandler
{
    private readonly Dictionary<string, Func<HttpResponseMessage>> _answers = new();
    private readonly List<string> _requested = [];

    public IReadOnlyList<string> Requested
    {
        get { lock (_requested) return _requested.ToList(); }
    }

    public void Serve(string url, byte[] body) =>
        _answers[url] = () => new HttpResponseMessage(System.Net.HttpStatusCode.OK) { Content = new ByteArrayContent(body) };

    public void Redirect(string url, string to) =>
        _answers[url] = () => new HttpResponseMessage(System.Net.HttpStatusCode.Found) { Headers = { Location = new Uri(to) } };

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var url = request.RequestUri!.ToString();
        lock (_requested) _requested.Add(url);
        return Task.FromResult(_answers.TryGetValue(url, out var answer) ? answer() : new HttpResponseMessage(System.Net.HttpStatusCode.NotFound));
    }

    // The client factory disposes handlers it rotates out; this one outlives them.
    protected override void Dispose(bool disposing) { }
}

/// <summary>Serves client metadata documents a test registered, and fails for any other URL.</summary>
public sealed class FakeOAuthMetadataFetcher : IOAuthClientMetadataFetcher
{
    private readonly Dictionary<string, OAuthClientMetadata> _documents = new();

    public int Fetches { get; private set; }

    public void Serve(OAuthClientMetadata metadata) => _documents[metadata.ClientId] = metadata;

    public Task<OAuthClientMetadata> FetchAsync(string clientIdUrl, CancellationToken cancellationToken)
    {
        Fetches++;
        return _documents.TryGetValue(clientIdUrl, out var metadata)
            ? Task.FromResult(metadata)
            : throw new Mizan.Application.OAuth.OAuthException("invalid_client", "The client metadata document could not be loaded.");
    }
}
