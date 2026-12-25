using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Mizan.Application.Interfaces;

namespace Mizan.Application.Common;

/// <summary>
/// Two requests can both find no row and both insert one. The unique index lets one through; the other drops its
/// insert, reads the row that won and applies its values to it.
/// </summary>
internal static class UniqueRace
{
    public static bool Lost(DbUpdateException exception, string index) =>
        exception.InnerException is DbException { SqlState: "23505" } inner && inner.Message.Contains(index, StringComparison.Ordinal);

    /// <summary>Forgets the rows of <typeparamref name="T"/> this context was about to insert, so a retry does not send them again.</summary>
    public static void DropPendingInserts<T>(IMizanDbContext context) where T : class
    {
        if (context is not DbContext db) return;
        foreach (var entry in db.ChangeTracker.Entries<T>().Where(e => e.State == EntityState.Added).ToList())
            entry.State = EntityState.Detached;
    }
}
