using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Mizan.Application.Interfaces;
using Mizan.Domain.Entities;
using Mizan.Domain.Planning;

namespace Mizan.Application.Common;

/// <summary>The queued end of a deleted account's paid plan. It names no person.</summary>
public sealed record SubscriptionCancel(string SubscriptionId);

/// <summary>
/// Erases an account, for the person and for an administrator. The database removes most of what a person owns with
/// their row. Three things it does not: household invitations and plan entries refuse the delete, and recipes would
/// stay behind without an owner. What lives outside the database, their photos and a plan billed by Paddle, goes
/// through outbox jobs saved with the removal, so an outage there delays it but cannot lose it.
/// </summary>
public sealed class AccountRemoval
{
    private const int PlanLineLength = 255;

    private readonly IMizanDbContext _context;
    private readonly IOutbox _outbox;
    private readonly StoredPhotos _photos;
    private readonly IUserCacheInvalidator _users;
    private readonly HybridCache _cache;

    public AccountRemoval(
        IMizanDbContext context, IOutbox outbox, StoredPhotos photos, IUserCacheInvalidator users, HybridCache cache)
    {
        _context = context;
        _outbox = outbox;
        _photos = photos;
        _users = users;
        _cache = cache;
    }

    public async Task RemoveAsync(User user, CancellationToken cancellationToken)
    {
        await _context.ExecuteInTransactionAsync(async ct =>
        {
            var billed = await _context.Subscriptions.AsNoTracking()
                .Where(s => s.UserId == user.Id && s.PaddleSubscriptionId != null && (s.Status != "canceled" || s.IsLifetime))
                .Select(s => s.PaddleSubscriptionId!)
                .FirstOrDefaultAsync(ct);
            if (billed is not null)
            {
                await _outbox.EnqueueAsync(
                    OutboxJobTypes.SubscriptionCancel, new SubscriptionCancel(billed), $"subscription-cancel:{billed}", ct);
            }
            await _photos.StageAccountRemovalAsync(user, ct);

            // Someone else's plan keeps its line, as words, when the recipe or food behind it goes.
            var entries = await _context.PlanEntries.Include(e => e.Recipe).Include(e => e.Food)
                .Where(e => e.Recipe!.UserId == user.Id || e.Food!.UserId == user.Id)
                .ToListAsync(ct);
            foreach (var entry in entries)
            {
                var name = entry.Recipe?.Title ?? entry.Food!.Name;
                entry.Kind = PlanEntryKind.Text;
                entry.Text = name.Length > PlanLineLength ? name[..PlanLineLength] : name;
                entry.RecipeId = null;
                entry.Servings = null;
                entry.FoodId = null;
                entry.Grams = null;
            }

            _context.HouseholdInvitations.RemoveRange(await _context.HouseholdInvitations
                .Where(i => i.InvitedUserId == user.Id || i.InvitedByUserId == user.Id).ToListAsync(ct));
            _context.Recipes.RemoveRange(await _context.Recipes.Where(r => r.UserId == user.Id).ToListAsync(ct));
            // Saved before the person goes: deleting a recipe also updates their activity counter.
            await _context.SaveChangesAsync(ct);

            _context.Users.Remove(user);
            return await _context.SaveChangesAsync(ct);
        }, cancellationToken);

        await _users.InvalidateAsync(user.Id, cancellationToken);
        await _cache.RemoveByTagAsync([CacheTags.Recipes, CacheTags.Foods], cancellationToken);
    }
}
