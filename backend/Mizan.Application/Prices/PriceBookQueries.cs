using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Mizan.Application.Common;
using Mizan.Application.Exceptions;
using Mizan.Application.Interfaces;
using Mizan.Contracts.Prices;
using Mizan.Domain.Entities;
using Mizan.Domain.Planning;
using Mizan.Domain.Pricing;

namespace Mizan.Application.Prices;

/// <summary>A shared food with how often the people of one region plan it or have it on a list.</summary>
public sealed record FoodUse(Guid FoodId, int PlanUses, int ListUses)
{
    public int Total => PlanUses + ListUses;
}

/// <summary>
/// Counts which shared foods the people of a region use: entries of plans that are not archived, the
/// ingredients of the recipes in them, and shopping list lines. A food nobody uses needs no price.
/// </summary>
public sealed class FoodsInUseReader
{
    private readonly IMizanDbContext _context;

    public FoodsInUseReader(IMizanDbContext context) => _context = context;

    /// <summary>The people who see the region's prices: those who chose it, and for the default region also those who chose none or a disabled one.</summary>
    public IQueryable<User> PeopleOf(string regionCode)
    {
        if (regionCode != PriceRegionDefaults.Code) return _context.Users.Where(u => u.PriceRegionCode == regionCode);
        var disabled = _context.PriceRegions.Where(r => !r.Enabled).Select(r => r.Code);
        return _context.Users.Where(u => u.PriceRegionCode == null || u.PriceRegionCode == regionCode || disabled.Contains(u.PriceRegionCode));
    }

    public async Task<IReadOnlyList<FoodUse>> InRegionAsync(string regionCode, CancellationToken cancellationToken)
    {
        var people = PeopleOf(regionCode).Select(u => (Guid?)u.Id);
        var entries = _context.PlanEntries.AsNoTracking()
            .Where(e => e.MealPlan.Kind == PlanKind.Personal && e.MealPlan.Status != PlanStatus.Archived && people.Contains(e.MealPlan.UserId));
        var direct = await entries
            .Where(e => e.FoodId != null && e.Food!.UserId == null)
            .GroupBy(e => e.FoodId!.Value).Select(g => new { FoodId = g.Key, Uses = g.Count() })
            .ToListAsync(cancellationToken);
        var inRecipes = await entries
            .Where(e => e.RecipeId != null)
            .SelectMany(e => e.Recipe!.Ingredients)
            .Where(i => i.FoodId != null && i.Food!.UserId == null)
            .GroupBy(i => i.FoodId!.Value).Select(g => new { FoodId = g.Key, Uses = g.Count() })
            .ToListAsync(cancellationToken);
        var onLists = await _context.ShoppingListItems.AsNoTracking()
            .Where(i => i.FoodId != null && i.Food!.UserId == null && people.Contains(i.ShoppingList.UserId))
            .GroupBy(i => i.FoodId!.Value).Select(g => new { FoodId = g.Key, Uses = g.Count() })
            .ToListAsync(cancellationToken);

        var plans = direct.Concat(inRecipes).GroupBy(x => x.FoodId).ToDictionary(g => g.Key, g => g.Sum(x => x.Uses));
        var lists = onLists.ToDictionary(x => x.FoodId, x => x.Uses);
        return plans.Keys.Union(lists.Keys)
            .Select(id => new FoodUse(id, plans.GetValueOrDefault(id), lists.GetValueOrDefault(id)))
            .OrderByDescending(u => u.Total).ThenBy(u => u.FoodId)
            .ToList();
    }
}

/// <summary>Foods in use that have no price, or only an estimate, in a region, the most used first.</summary>
public record GetUnpricedFoodsQuery(string? RegionCode = null, bool IncludeEstimates = true, int Page = 1, int PageSize = 25)
    : IRequest<PagedResult<UnpricedFoodDto>>;

public class GetUnpricedFoodsQueryHandler : IRequestHandler<GetUnpricedFoodsQuery, PagedResult<UnpricedFoodDto>>
{
    /// <summary>Waiting products looked through for a match, at most.</summary>
    private const int MaxWaiting = 1000;

    private readonly IMizanDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly FoodsInUseReader _uses;
    private readonly PriceBookReader _prices;
    private readonly PriceAliasSuggester _suggester;

    public GetUnpricedFoodsQueryHandler(
        IMizanDbContext context, ICurrentUserService currentUser, FoodsInUseReader uses, PriceBookReader prices, PriceAliasSuggester suggester)
    {
        _context = context;
        _currentUser = currentUser;
        _uses = uses;
        _prices = prices;
        _suggester = suggester;
    }

    public async Task<PagedResult<UnpricedFoodDto>> Handle(GetUnpricedFoodsQuery request, CancellationToken cancellationToken)
    {
        PriceAdmin.Require(_currentUser);
        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, 100);
        var region = await _prices.RequireRegionAsync(request.RegionCode ?? PriceRegionDefaults.Code, cancellationToken);
        var info = new PriceRegionInfo(region.Code, region.Currency);

        var uses = await _uses.InRegionAsync(region.Code, cancellationToken);
        var ids = uses.Select(u => u.FoodId).ToList();
        var foods = await _context.Foods.AsNoTracking().Where(f => ids.Contains(f.Id)).ToDictionaryAsync(f => f.Id, cancellationToken);
        var quotes = await _prices.QuotesAsync(foods.Values, info, cancellationToken);
        var now = DateTime.UtcNow;
        bool Old(FoodPriceQuote q) => PriceBook.IsOutOfDate(q.Confidence, q.ObservedAt, now);
        var missing = uses
            .Where(u => !quotes.TryGetValue(u.FoodId, out var q) || (request.IncludeEstimates && (q.Confidence == PriceConfidence.Estimated || Old(q))))
            .OrderBy(u => quotes.ContainsKey(u.FoodId) ? 1 : 0).ThenByDescending(u => u.Total).ThenBy(u => foods[u.FoodId].Name)
            .ToList();
        var shown = missing.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        var shownIds = shown.Select(u => u.FoodId).ToList();

        var products = await ProductsAsync(region.Code, shownIds, cancellationToken);
        var paid = await PaidAsync(region.Code, shownIds, cancellationToken);
        var similar = await SimilarAsync(shown.Select(u => foods[u.FoodId]).ToList(), info, cancellationToken);

        var items = shown.Select(u =>
        {
            var food = foods[u.FoodId];
            var like = similar.GetValueOrDefault(food.Id);
            var spent = paid.GetValueOrDefault(food.Id);
            return new UnpricedFoodDto
            {
                FoodId = food.Id,
                FoodSlug = food.Slug,
                FoodName = food.Name,
                RegionCode = region.Code,
                Currency = region.Currency,
                PlanUses = u.PlanUses,
                ListUses = u.ListUses,
                EstimatePerKg = quotes.GetValueOrDefault(food.Id) is { Confidence: PriceConfidence.Estimated } estimate ? estimate.PricePerKg : null,
                OutOfDatePerKg = quotes.GetValueOrDefault(food.Id) is { } old && Old(old) ? old.PricePerKg : null,
                OutOfDateSince = quotes.GetValueOrDefault(food.Id) is { } seen && Old(seen) ? seen.ObservedAt : null,
                Products = products.GetValueOrDefault(food.Id) ?? [],
                PaidByPeople = spent.People,
                PaidPerKg = spent.PerKg,
                SimilarFoodId = like.Quote?.FoodId,
                SimilarFoodName = like.Name,
                SimilarPerKg = like.Quote?.PricePerKg,
            };
        }).ToList();
        return new PagedResult<UnpricedFoodDto> { Items = items, TotalCount = missing.Count, Page = page, PageSize = pageSize };
    }

    /// <summary>The waiting products whose suggestion is one of the foods, or could be.</summary>
    private async Task<Dictionary<Guid, List<PriceSourceAliasDto>>> ProductsAsync(string regionCode, List<Guid> foodIds, CancellationToken cancellationToken)
    {
        if (foodIds.Count == 0) return [];
        var waiting = await _context.PriceSourceAliases.AsNoTracking()
            .Where(a => a.Source.RegionCode == regionCode)
            .WhereWaiting(_context)
            .OrderByDescending(a => a.LastSeenAt)
            .Take(MaxWaiting)
            .SelectDto(_context)
            .ToListAsync(cancellationToken);
        waiting = await _suggester.WithSuggestionsAsync(waiting, cancellationToken);
        return foodIds.ToDictionary(
            id => id,
            id => waiting
                .Where(a => a.FoodId == id || a.SuggestedFoodId == id || a.Candidates.Any(c => c.FoodId == id))
                .OrderBy(a => a.SuggestedFoodId == id ? 0 : 1)
                .Take(3)
                .ToList());
    }

    /// <summary>How many people paid for each food and the middle of their latest prices per kilogram. No name and no single amount leaves here.</summary>
    private async Task<Dictionary<Guid, (int People, decimal? PerKg)>> PaidAsync(string regionCode, List<Guid> foodIds, CancellationToken cancellationToken)
    {
        var rows = await _context.FoodPurchases.AsNoTracking()
            .Where(p => p.RegionCode == regionCode && foodIds.Contains(p.FoodId))
            .Select(p => new { p.FoodId, p.UserId, p.PricePerKg, p.PaidAt })
            .ToListAsync(cancellationToken);
        return rows.GroupBy(r => r.FoodId).ToDictionary(g => g.Key, g =>
        {
            var latest = g.GroupBy(r => r.UserId).Select(u => u.OrderByDescending(r => r.PaidAt).First().PricePerKg).Order().ToList();
            var middle = latest.Count % 2 == 1 ? latest[latest.Count / 2] : (latest[latest.Count / 2 - 1] + latest[latest.Count / 2]) / 2;
            return (latest.Count, (decimal?)Math.Round(middle, 2));
        });
    }

    /// <summary>For each food, a food that differs only by its state and has a real price: "Chicken breast" for "Chicken breast (raw)".</summary>
    private async Task<Dictionary<Guid, (string? Name, FoodPriceQuote? Quote)>> SimilarAsync(List<Food> foods, PriceRegionInfo region, CancellationToken cancellationToken)
    {
        if (foods.Count == 0) return [];
        var priced = await _context.Foods.AsNoTracking()
            .Where(f => f.UserId == null && _context.FoodPrices.Any(p => p.FoodId == f.Id && p.RegionCode == region.Code && p.Confidence != PriceConfidence.Estimated))
            .ToListAsync(cancellationToken);
        var pairs = foods
            .Select(f => (Food: f, Like: ProductMatch.Twins(f.Name, priced, p => p.Name)
                .Where(p => p.Id != f.Id && ProductMatch.SameState(p.Name, f.Name))
                .OrderBy(p => p.Name.Length).FirstOrDefault()))
            .Where(p => p.Like is not null)
            .ToList();
        var quotes = await _prices.QuotesAsync(pairs.Select(p => p.Like!).DistinctBy(p => p.Id).ToList(), region, cancellationToken);
        return pairs.Where(p => quotes.ContainsKey(p.Like!.Id))
            .ToDictionary(p => p.Food.Id, p => ((string?)p.Like!.Name, (FoodPriceQuote?)quotes[p.Like!.Id]));
    }
}

/// <summary>Whether prices are set up: the worker, each region's cover of the foods in use, what waits, and known sources nobody added.</summary>
public record GetPriceOverviewQuery : IRequest<PriceOverviewDto>;

public class GetPriceOverviewQueryHandler : IRequestHandler<GetPriceOverviewQuery, PriceOverviewDto>
{
    private readonly IMizanDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly FoodsInUseReader _uses;
    private readonly PriceBookReader _prices;
    private readonly IPricesWorkerClient _worker;

    public GetPriceOverviewQueryHandler(
        IMizanDbContext context, ICurrentUserService currentUser, FoodsInUseReader uses, PriceBookReader prices, IPricesWorkerClient worker)
    {
        _context = context;
        _currentUser = currentUser;
        _uses = uses;
        _prices = prices;
        _worker = worker;
    }

    public async Task<PriceOverviewDto> Handle(GetPriceOverviewQuery request, CancellationToken cancellationToken)
    {
        PriceAdmin.Require(_currentUser);
        var worker = await _worker.StatusAsync(cancellationToken);
        var sources = await _context.PriceSources.AsNoTracking()
            .Where(s => s.ScraperKey != null).Select(s => new { s.RegionCode, s.ScraperKey }).ToListAsync(cancellationToken);
        return new PriceOverviewDto
        {
            Worker = worker.State,
            WorkerDetail = worker.Detail,
            Scrapers = worker.Scrapers.ToList(),
            WaitingProducts = await _context.PriceSourceAliases.WhereWaiting(_context).CountAsync(cancellationToken),
            AutoMatched = await _context.PriceSourceAliases.CountAsync(a => a.AutoMatchedAt != null && !a.Ignored, cancellationToken),
            OpenReports = await _context.PriceReports.CountAsync(r => r.Status == PriceReportStatus.Open, cancellationToken),
            HasSharedFoods = await _context.Foods.AnyAsync(f => f.UserId == null, cancellationToken),
            Regions = await RegionsAsync(cancellationToken),
            MissingSources = KnownPriceSources.All
                .Where(k => !sources.Any(s => s.RegionCode == k.RegionCode && s.ScraperKey == k.ScraperKey))
                .Select(k => new SavePriceSourceRequest(k.Name, nameof(PriceSourceKind.Scraper), k.RegionCode, k.Url, k.ScraperKey, k.Schedule))
                .ToList(),
        };
    }

    private async Task<List<PriceRegionOverviewDto>> RegionsAsync(CancellationToken cancellationToken)
    {
        var regions = await _context.PriceRegions.AsNoTracking().OrderBy(r => r.Name).ToListAsync(cancellationToken);
        var result = new List<PriceRegionOverviewDto>();
        foreach (var region in regions)
        {
            var uses = await _uses.InRegionAsync(region.Code, cancellationToken);
            var ids = uses.Select(u => u.FoodId).ToList();
            var foods = await _context.Foods.AsNoTracking().Where(f => ids.Contains(f.Id)).ToListAsync(cancellationToken);
            var quotes = await _prices.QuotesAsync(foods, new PriceRegionInfo(region.Code, region.Currency), cancellationToken);
            result.Add(new PriceRegionOverviewDto(
                region.Code, region.Name, region.Currency, region.Enabled,
                await _uses.PeopleOf(region.Code).CountAsync(cancellationToken),
                await _context.FoodPrices.Where(p => p.RegionCode == region.Code).Select(p => p.FoodId).Distinct().CountAsync(cancellationToken),
                foods.Count,
                foods.Count(f => !quotes.ContainsKey(f.Id)),
                quotes.Values.Count(q => q.Confidence == PriceConfidence.Estimated),
                quotes.Values.Count(q => PriceBook.IsOutOfDate(q.Confidence, q.ObservedAt, DateTime.UtcNow))));
        }
        return result;
    }
}

/// <summary>The stored prices, newest first, by region, food, source or part of a food's name.</summary>
public record GetFoodPricesQuery(
    string? RegionCode = null, Guid? FoodId = null, Guid? SourceId = null, string? Search = null, int Page = 1, int PageSize = 50)
    : IRequest<PagedResult<FoodPriceDto>>;

public class GetFoodPricesQueryHandler : IRequestHandler<GetFoodPricesQuery, PagedResult<FoodPriceDto>>
{
    private readonly IMizanDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly PriceBookReader _prices;

    public GetFoodPricesQueryHandler(IMizanDbContext context, ICurrentUserService currentUser, PriceBookReader prices)
    {
        _context = context;
        _currentUser = currentUser;
        _prices = prices;
    }

    public async Task<PagedResult<FoodPriceDto>> Handle(GetFoodPricesQuery request, CancellationToken cancellationToken)
    {
        PriceAdmin.Require(_currentUser);
        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, 200);
        var query = _context.FoodPrices.AsNoTracking()
            .Where(p => request.RegionCode == null || p.RegionCode == request.RegionCode)
            .Where(p => request.FoodId == null || p.FoodId == request.FoodId)
            .Where(p => request.SourceId == null || p.SourceId == request.SourceId);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLowerInvariant();
            query = query.Where(p => p.Food.Name.ToLower().Contains(term));
        }

        var total = await query.CountAsync(cancellationToken);
        var rows = await query
            .OrderByDescending(p => p.ObservedAt).ThenBy(p => p.Food.Name).ThenBy(p => p.Id)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(p => new { Price = p, p.Food, SourceName = p.Source != null ? p.Source.Name : null, p.Region.Currency })
            .ToListAsync(cancellationToken);

        var inForce = new HashSet<(string, Guid, DateTime, decimal, Guid?)>();
        foreach (var region in rows.GroupBy(r => (r.Price.RegionCode, r.Currency)))
        {
            var quotes = await _prices.QuotesAsync(
                region.Select(r => r.Food).DistinctBy(f => f.Id).ToList(), new PriceRegionInfo(region.Key.RegionCode, region.Key.Currency), cancellationToken);
            foreach (var q in quotes.Values) inForce.Add((q.RegionCode, q.FoodId, q.ObservedAt, q.Price, q.SourceId));
        }

        var items = rows.Select(r => new FoodPriceDto
        {
            Id = r.Price.Id,
            FoodId = r.Price.FoodId,
            FoodSlug = r.Food.Slug,
            FoodName = r.Food.Name,
            RegionCode = r.Price.RegionCode,
            Currency = r.Currency,
            SourceId = r.Price.SourceId,
            SourceName = r.SourceName,
            Price = r.Price.Price,
            Quantity = r.Price.Quantity,
            Unit = r.Price.Unit,
            IsPack = r.Price.IsPack,
            PricePerKg = PriceBook.PerGram(r.Price, r.Food) is { } perGram ? PriceBook.PerKg(perGram) : null,
            InForce = inForce.Contains((r.Price.RegionCode, r.Price.FoodId, r.Price.ObservedAt, r.Price.Price, r.Price.SourceId)),
            OutOfDate = PriceBook.IsOutOfDate(r.Price.Confidence, r.Price.ObservedAt, DateTime.UtcNow),
            Confidence = r.Price.Confidence.ToString(),
            ObservedAt = r.Price.ObservedAt,
            SourceUrl = r.Price.SourceUrl,
            ReportedByUserId = r.Price.ReportedByUserId,
            CreatedAt = r.Price.CreatedAt,
        }).ToList();
        return new PagedResult<FoodPriceDto> { Items = items, TotalCount = total, Page = page, PageSize = pageSize };
    }
}

/// <summary>Removes one stored price. The next best one takes its place; a scraped price comes back with the next run unless its match is corrected.</summary>
public record DeleteFoodPriceCommand(Guid Id) : IRequest;

public class DeleteFoodPriceCommandHandler : IRequestHandler<DeleteFoodPriceCommand>
{
    private readonly IMizanDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly HybridCache _cache;

    public DeleteFoodPriceCommandHandler(IMizanDbContext context, ICurrentUserService currentUser, HybridCache cache)
    {
        _context = context;
        _currentUser = currentUser;
        _cache = cache;
    }

    public async Task Handle(DeleteFoodPriceCommand request, CancellationToken cancellationToken)
    {
        PriceAdmin.Require(_currentUser);
        var price = await _context.FoodPrices.FirstOrDefaultAsync(p => p.Id == request.Id, cancellationToken)
            ?? throw new EntityNotFoundException("FoodPrice", request.Id);
        _context.FoodPrices.Remove(price);
        await _context.SaveChangesAsync(cancellationToken);
        await PriceBookReader.InvalidateAsync(_cache, cancellationToken);
    }
}
