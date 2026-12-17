using Microsoft.EntityFrameworkCore;
using Mizan.Domain;
using Npgsql;

namespace Mizan.Infrastructure.Data;

/// <summary>
/// Gives every record from before slugs (#279) its slug. The migration adds the column empty; this runs right
/// after it, in the same <c>--migrate</c> step, and on every later deploy finds nothing to do. It writes the slug
/// column alone, so no record looks edited: its <c>updated_at</c> stays as it was.
/// </summary>
public static class SlugBackfill
{
    private const int BatchSize = 1000;

    /// <summary>Returns how many records got a slug.</summary>
    public static async Task<int> FillAsync(MizanDbContext db, CancellationToken cancellationToken = default)
    {
        var filled = 0;
        foreach (var type in db.Model.GetEntityTypes().Where(t => typeof(ISlugged).IsAssignableFrom(t.ClrType) && !t.IsOwned()))
        {
            var method = typeof(SlugBackfill).GetMethod(nameof(FillTableAsync), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!
                .MakeGenericMethod(type.ClrType);
            var dated = type.FindProperty("CreatedAt") is not null;
            filled += await (Task<int>)method.Invoke(null, [db, type.GetTableName()!, dated, cancellationToken])!;
        }

        return filled;
    }

    private static async Task<int> FillTableAsync<T>(MizanDbContext db, string table, bool dated, CancellationToken cancellationToken)
        where T : class, ISlugged
    {
        var set = db.Set<T>().IgnoreQueryFilters().AsNoTracking();
        if (!await set.AnyAsync(e => e.Slug == string.Empty, cancellationToken)) return 0;

        var taken = (await set.Where(e => e.Slug != string.Empty).Select(e => e.Slug).ToListAsync(cancellationToken))
            .ToHashSet(StringComparer.Ordinal);

        var filled = 0;
        while (true)
        {
            // Oldest first, so the first record of a name keeps the plain slug.
            var pending = set.Where(e => e.Slug == string.Empty);
            var batch = await (dated ? pending.OrderBy(e => EF.Property<DateTime>(e, "CreatedAt")).ThenBy(e => e.Id) : pending.OrderBy(e => e.Id))
                .Take(BatchSize)
                .ToListAsync(cancellationToken);
            if (batch.Count == 0) return filled;

            // The table name comes from the EF model, never from input; the values go in as parameters.
            var sql = "UPDATE \"" + table + "\" AS t SET slug = v.slug FROM unnest(@ids, @slugs) AS v(id, slug) WHERE t.id = v.id AND t.slug = ''";
            var ids = new Guid[batch.Count];
            var slugs = new string[batch.Count];
            for (var i = 0; i < batch.Count; i++)
            {
                var slug = await Slugs.PickAsync(batch[i].SlugSource, batch[i].SlugKind, candidate => Task.FromResult(taken.Contains(candidate)));
                taken.Add(slug);
                ids[i] = batch[i].Id;
                slugs[i] = slug;
            }

            await db.Database.ExecuteSqlRawAsync(
                sql,
                [new NpgsqlParameter("ids", ids), new NpgsqlParameter("slugs", slugs)],
                cancellationToken);
            filled += batch.Count;
        }
    }
}
