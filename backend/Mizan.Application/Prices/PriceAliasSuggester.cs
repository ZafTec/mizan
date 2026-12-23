using System.Linq.Expressions;
using Microsoft.EntityFrameworkCore;
using Mizan.Application.Interfaces;
using Mizan.Domain.Entities;
using Mizan.Domain.Planning;
using Mizan.Domain.Pricing;

namespace Mizan.Application.Prices;

/// <summary>
/// What the review queue suggests for one product: a shared food and the package size, each when found, and the
/// foods it could be, the suggested one first. <c>Clear</c> means no other food could be meant (<see cref="ProductMatch"/>).
/// </summary>
public sealed record PriceAliasSuggestion(
    Guid? FoodId, string? FoodName, decimal? Quantity, string? Unit, bool Clear, IReadOnlyList<Food> Candidates);

/// <summary>
/// Suggests a mapping for products in the price review queue. The package size comes from the
/// product name (<see cref="PackageSize"/>); the food is the shared catalogue food whose name the
/// rest of the product name matches by whole words (<see cref="FoodNameMatch"/>), as the planner
/// resolves a written food. The queue shows the suggestion, and accepting it writes the same
/// mapping an administrator would.
/// </summary>
public sealed class PriceAliasSuggester
{
    /// <summary>The candidate foods read for one batch, at most.</summary>
    private const int MaxCandidates = 2000;

    /// <summary>The foods shown for one product, at most.</summary>
    private const int ShownCandidates = 3;

    private readonly IMizanDbContext _context;

    public PriceAliasSuggester(IMizanDbContext context) => _context = context;

    public async Task<IReadOnlyDictionary<Guid, PriceAliasSuggestion>> SuggestAsync(
        IReadOnlyCollection<(Guid Id, string ProductName)> products, CancellationToken cancellationToken)
    {
        var parsed = products.ToDictionary(
            p => p.Id,
            p =>
            {
                var known = KnownProducts.Find(p.ProductName);
                var size = known is null ? PackageSize.Parse(p.ProductName) : null;
                var listing = known?.Size ?? (size is null ? null : new ListingSize(size.Quantity, size.Unit, false));
                return (Product: p.ProductName, Known: known, Size: listing, Name: ProductMatch.WithoutSize(p.ProductName));
            });

        var words = parsed.Values
            .SelectMany(p => p.Known is { } known ? known.FoodNames.SelectMany(FoodNameMatch.Words) : FoodNameMatch.Words(p.Name))
            .SelectMany(w => new[] { w, FoodNameMatch.Canonical(w) })
            .Where(w => w.Length >= FoodNameMatch.MinimumContainedLength && !w.All(char.IsDigit))
            .Distinct()
            .Take(400)
            .ToList();

        List<Food> candidates = [];
        if (words.Count > 0)
        {
            candidates = await _context.Foods.AsNoTracking()
                .Where(f => f.UserId == null)
                .Where(NameContainsAny(words))
                .OrderByDescending(f => f.IsVerified).ThenBy(f => f.Name.Length)
                .Take(MaxCandidates)
                .ToListAsync(cancellationToken);
        }

        var suggestions = new Dictionary<Guid, PriceAliasSuggestion>();
        foreach (var (id, product) in parsed)
        {
            var clear = ProductMatch.Clear(product.Product, candidates, f => f.Name);
            var food = clear
                ?? product.Known?.FoodNames.Select(n => candidates.FirstOrDefault(f => FoodNameMatch.SameName(n, f.Name))).FirstOrDefault(f => f is not null)
                ?? ProductMatch.Suggest(product.Product, candidates, f => f.Name);
            suggestions[id] = new PriceAliasSuggestion(
                food?.Id, food?.Name, product.Size?.Quantity, product.Size?.Unit, clear is not null, Shown(product.Product, food, candidates));
        }
        return suggestions;
    }

    /// <summary>The suggested food, its near twins, then the next closest names.</summary>
    private static List<Food> Shown(string name, Food? suggested, List<Food> candidates)
    {
        var shown = new List<Food>();
        if (suggested is not null)
        {
            shown.Add(suggested);
            shown.AddRange(ProductMatch.Twins(suggested.Name, candidates, f => f.Name).Where(f => f.Id != suggested.Id).Take(ShownCandidates - 1));
        }
        while (shown.Count < ShownCandidates
            && ProductMatch.Suggest(name, candidates.Where(c => shown.All(s => s.Id != c.Id)), f => f.Name) is { } next)
        {
            shown.Add(next);
        }
        return shown;
    }

    /// <summary><c>f.Name.ToLower().Contains(w1) || ...</c>, one SQL query for the whole batch.</summary>
    private static Expression<Func<Food, bool>> NameContainsAny(IReadOnlyList<string> words)
    {
        var food = Expression.Parameter(typeof(Food), "f");
        var lower = Expression.Call(Expression.Property(food, nameof(Food.Name)), typeof(string).GetMethod(nameof(string.ToLower), Type.EmptyTypes)!);
        var contains = typeof(string).GetMethod(nameof(string.Contains), [typeof(string)])!;
        Expression? body = null;
        foreach (var word in words)
        {
            Expression<Func<string>> value = () => word;
            var test = Expression.Call(lower, contains, value.Body);
            body = body is null ? test : Expression.OrElse(body, test);
        }
        return Expression.Lambda<Func<Food, bool>>(body ?? Expression.Constant(false), food);
    }
}
