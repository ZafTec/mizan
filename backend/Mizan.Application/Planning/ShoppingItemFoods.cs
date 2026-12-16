using Microsoft.EntityFrameworkCore;
using Mizan.Application.Interfaces;
using Mizan.Domain.Planning;

namespace Mizan.Application.Planning;

/// <summary>Links a shopping item typed by name to its catalogue food, so it can be priced (#225).</summary>
public static class ShoppingItemFoods
{
    /// <summary>
    /// The shared or own food whose name is the typed name (case, spacing and plurals aside), or
    /// null. A food the name only contains is not taken: "chicken stock" is not Chicken.
    /// </summary>
    public static async Task<Guid?> NamedAsync(IMizanDbContext context, string name, Guid userId, CancellationToken cancellationToken)
    {
        var first = FoodNameMatch.Normalize(name).Split(' ')[0];
        if (first.Length < FoodNameMatch.MinimumContainedLength) return null;
        var stem = first[..Math.Min(first.Length, first.Length >= 5 ? 4 : 3)];
        var candidates = await context.Foods.AsNoTracking()
            .Where(f => (f.UserId == null || f.UserId == userId) && f.Name.ToLower().StartsWith(stem))
            .OrderByDescending(f => f.UserId == userId).ThenByDescending(f => f.IsVerified)
            .Take(200)
            .Select(f => new { f.Id, f.Name })
            .ToListAsync(cancellationToken);
        var exact = candidates.Where(c => FoodNameMatch.SameName(name, c.Name));
        return exact.Select(c => (Guid?)c.Id).FirstOrDefault();
    }
}
