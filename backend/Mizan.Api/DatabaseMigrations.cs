using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Mizan.Application.Common;
using Mizan.Application.Interfaces;
using Mizan.Application.Prices;
using Mizan.Infrastructure.Data;
using Serilog;

namespace Mizan.Api;

/// <summary>
/// How the EF migration chain reaches a database - docs/ARCHITECTURE.md#data-and-migrations.
/// </summary>
public static class DatabaseMigrations
{
    /// <summary>
    /// Applies pending migrations, then gives a catalogue with no shared food the starter foods.
    /// Returns a process exit code: 0 when the schema is current, 1 when a migration failed. EF Core
    /// takes a database lock while it migrates, so two runs cannot interleave.
    /// </summary>
    public static async Task<int> ApplyAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MizanDbContext>();
        var migrated = false;
        try
        {
            var pending = (await db.Database.GetPendingMigrationsAsync()).ToList();
            if (pending.Count == 0)
            {
                Log.Information("Database schema is current; no migrations to apply");
            }
            else
            {
                Log.Information("Applying {Count} migration(s): {Migrations}", pending.Count, string.Join(", ", pending));
                await db.Database.MigrateAsync();
                Log.Information("Database migrations applied successfully");
                migrated = true;
            }
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Failed to apply database migrations");
            return 1;
        }

        // A migration can change foods and recipes that are still cached. A failure is logged; the entries expire by themselves.
        if (migrated)
        {
            try
            {
                await scope.ServiceProvider.GetRequiredService<HybridCache>().RemoveByTagAsync([CacheTags.Foods, CacheTags.Recipes, CacheTags.Prices]);
            }
            catch (Exception ex)
            {
                Log.Error(ex, "Could not clear the cached catalogue after the migration");
            }
        }

        // Accounts from before role sets (#211) hold only their single role: grant it as a set of one. Safe to run on
        // every deploy, since a grant that exists is left alone.
        try
        {
            var backfilled = await BackfillRoleSetsAsync(db);
            if (backfilled > 0) Log.Information("Gave {Count} account(s) a role set from their role", backfilled);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Could not fill the role sets from the single roles");
        }

        // Records from before slugs (#279) get theirs, so every page and link can name them. Not a schema step: a
        // failure is logged and the deploy goes on, and a record without a slug is still opened by its id.
        try
        {
            var slugged = await SlugBackfill.FillAsync(db);
            if (slugged > 0) Log.Information("Gave {Count} record(s) a slug", slugged);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Could not fill the missing slugs");
        }

        // A catalogue with no shared food leaves logging and planning with nothing to offer (issue #122). It is not
        // a schema step, so a failure is logged and the deploy goes on; an administrator can import from the prices page.
        try
        {
            var starters = scope.ServiceProvider.GetRequiredService<StarterFoodImport>();
            var seeded = await starters.ImportIfEmptyAsync(CancellationToken.None);
            if (seeded is not null) Log.Information("The catalogue was empty; imported {Count} starter foods", seeded.Created);
            var filled = await starters.FillMissingFiberAsync(CancellationToken.None);
            if (filled > 0) Log.Information("Filled the fiber of {Count} starter foods", filled);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Could not import the starter foods into an empty catalogue");
        }

        // Matches accepted before 4.2 stored no price until the source ran again (#329). Not a schema step.
        try
        {
            var settings = scope.ServiceProvider.GetRequiredService<IServiceSettings>();
            var matches = await scope.ServiceProvider.GetRequiredService<PriceMatchBackfill>()
                .RunAsync(await settings.GetPriceAutoMatchAsync(), CancellationToken.None);
            if (matches.Matched + matches.PricesSaved > 0)
                Log.Information("Matched {Matched} product(s) and saved {Saved} price(s); {Waiting} wait for an administrator",
                    matches.Matched, matches.PricesSaved, matches.StillWaiting);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Could not save the prices of the product matches");
        }

        return 0;
    }

    /// <summary>Grants each account its single role as a role set (#211). Returns how many grants it added.</summary>
    public static Task<int> BackfillRoleSetsAsync(MizanDbContext db) =>
        db.Database.ExecuteSqlRawAsync(
            "INSERT INTO user_roles (user_id, role) SELECT id, role FROM users WHERE role <> 'user' ON CONFLICT DO NOTHING");

    /// <summary>Throws when the database is behind this build, so the API does not start on the wrong schema.</summary>
    public static async Task RequireCurrentAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MizanDbContext>();
        var pending = (await db.Database.GetPendingMigrationsAsync()).ToList();
        if (pending.Count > 0)
        {
            var message = $"The database is missing {pending.Count} migration(s): {string.Join(", ", pending)}. "
                + "Run this image with --migrate first; the production Compose file's mizan-db-migrate step does.";
            Log.Fatal(message);
            throw new InvalidOperationException(message);
        }
    }
}
