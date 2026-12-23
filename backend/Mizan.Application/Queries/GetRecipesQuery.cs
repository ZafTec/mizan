using System.Linq.Expressions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Mizan.Application.Common;
using Mizan.Application.Interfaces;
using Mizan.Domain.Recipes;

namespace Mizan.Application.Queries;

public record GetRecipesQuery : IRequest<PagedResult<RecipeDto>>, IPagedQuery, ISortableQuery
{
    public string? SearchTerm { get; init; }
    public bool IncludePublic { get; init; } = true;
    public bool FavoritesOnly { get; init; } = false;

    /// <summary>Adds the public recipes the viewer favourited to their own, without the rest of the public ones.</summary>
    public bool IncludeFavorites { get; init; } = false;

    /// <summary>The share of a serving's calories that comes from protein, in percent (protein × 4 / calories × 100).</summary>
    public decimal? MinProteinCalorieRatio { get; init; }

    // Per serving (#242). A recipe with no nutrition never passes one of these.
    public decimal? MinCalories { get; init; }
    public decimal? MaxCalories { get; init; }
    public decimal? MinProtein { get; init; }
    public decimal? MaxProtein { get; init; }
    public decimal? MinCarbs { get; init; }
    public decimal? MaxCarbs { get; init; }
    public decimal? MinFat { get; init; }
    public decimal? MaxFat { get; init; }

    /// <summary>Prep plus cook time, in minutes. A recipe with neither time never passes it.</summary>
    public int? MaxTotalMinutes { get; init; }

    // Days in UTC, both ends included.
    public DateOnly? AddedFrom { get; init; }
    public DateOnly? AddedTo { get; init; }
    public DateOnly? EditedFrom { get; init; }
    public DateOnly? EditedTo { get; init; }

    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
    /// <summary>
    /// title, createdAt, updatedAt, frequent, totalTime, or a nutrition key: calories, protein, carbs, fat,
    /// proteinCalorieRatio. Without a sortOrder, protein and protein per calorie sort highest first,
    /// the rest lowest first.
    /// </summary>
    public string? SortBy { get; init; }
    public string? SortOrder { get; init; }

    public bool FiltersNutrition =>
        MinProteinCalorieRatio is not null || MinCalories is not null || MaxCalories is not null
        || MinProtein is not null || MaxProtein is not null || MinCarbs is not null || MaxCarbs is not null
        || MinFat is not null || MaxFat is not null;

    /// <summary>The query's filters as one cache-key part.</summary>
    public string FilterKey =>
        $"{MinProteinCalorieRatio}:{MinCalories}-{MaxCalories}:{MinProtein}-{MaxProtein}:{MinCarbs}-{MaxCarbs}:{MinFat}-{MaxFat}:{MaxTotalMinutes}:{AddedFrom:O}-{AddedTo:O}:{EditedFrom:O}-{EditedTo:O}";
}

[Mizan.Contracts.WebPage(Mizan.Contracts.WebPageAttribute.Recipe)]
public record RecipeDto
{
    public Guid Id { get; init; }
    public string Slug { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string? Description { get; init; }
    public int Servings { get; init; }
    public int? PrepTimeMinutes { get; init; }
    public int? CookTimeMinutes { get; init; }
    public string? ImageUrl { get; init; }
    public bool IsPublic { get; init; }
    public bool IsOwner { get; init; }
    public bool IsFavorited { get; init; }
    public DateTime? LastUsedAt { get; init; }
    public DateTime UpdatedAt { get; init; }

    /// <summary>How many times the viewer has logged this recipe. Drives the "often logged" list.</summary>
    public int TimesLogged { get; init; }
    public RecipeNutritionDto? Nutrition { get; init; }
    public DateTime CreatedAt { get; init; }
}

public record RecipeNutritionDto
{
    public decimal? CaloriesPerServing { get; init; }
    public decimal? ProteinGrams { get; init; }
    public decimal? CarbsGrams { get; init; }
    public decimal? FatGrams { get; init; }
    public decimal? FiberGrams { get; init; }
    public decimal? ProteinCalorieRatio { get; init; }
}

public class GetRecipesQueryHandler : IRequestHandler<GetRecipesQuery, PagedResult<RecipeDto>>
{
    private static readonly Dictionary<string, Expression<Func<Domain.Entities.Recipe, object>>> SortMappings = new(StringComparer.OrdinalIgnoreCase)
    {
        ["title"] = r => r.Title,
        ["createdat"] = r => r.CreatedAt,
        ["updatedat"] = r => r.UpdatedAt
        // Nutrition keys sort in memory over every match, not here: nutrition is summed from the
        // ingredients on read (docs/ARCHITECTURE.md#navigation-and-logging), or stated, and sorting
        // only the page after paging would order only that page.
    };

    /// <summary>Sort keys on nutrition per serving, and whether each sorts highest first by default.</summary>
    private static readonly Dictionary<string, (Func<RecipeNutritionTotals, decimal> Value, bool HighFirst)> NutritionSorts = new(StringComparer.OrdinalIgnoreCase)
    {
        ["calories"] = (t => t.Calories, false),
        ["protein"] = (t => t.ProteinGrams, true),
        ["carbs"] = (t => t.CarbsGrams, false),
        ["fat"] = (t => t.FatGrams, false),
        ["proteinCalorieRatio"] = (t => t.ProteinCalorieRatio, true),
    };

    /// <summary>The most matches a nutrition filter or sort reads. Nutrition is computed for each, in two queries.</summary>
    public const int MaxNutritionCandidates = 5000;

    private static readonly HybridCacheEntryOptions CacheOptions = new()
    {
        Expiration = TimeSpan.FromHours(1),
        LocalCacheExpiration = TimeSpan.FromMinutes(5)
    };

    private readonly IMizanDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly HybridCache _cache;

    private readonly IHouseholdAccess _households;

    public GetRecipesQueryHandler(IMizanDbContext context, ICurrentUserService currentUser, HybridCache cache, IHouseholdAccess households)
    {
        _households = households;
        _context = context;
        _currentUser = currentUser;
        _cache = cache;
    }

    public async Task<PagedResult<RecipeDto>> Handle(GetRecipesQuery request, CancellationToken cancellationToken)
    {
        // Own-plus-public or favorites-only, both scoped to the viewer - the
        // viewer's id has to be part of the key for the same reason
        // SearchFoodsQuery keys on it.
        var viewerId = _currentUser.UserId?.ToString() ?? "anon";
        var cacheKey = $"recipes:search:{viewerId}:{GrantContext.KeyFor(_currentUser.Grant)}:{request.SearchTerm?.ToLower() ?? ""}:{request.IncludePublic}:{request.IncludeFavorites}:{request.FavoritesOnly}:{request.FilterKey}:{request.Page}:{request.PageSize}:{request.SortBy ?? ""}:{request.SortOrder ?? ""}";

        return await _cache.GetOrCreateAsync(
            cacheKey,
            request,
            LoadAsync,
            CacheOptions,
            tags: _currentUser.UserId.HasValue ? [CacheTags.Recipes, CacheTags.Nutrition(_currentUser.UserId.Value)] : [CacheTags.Recipes],
            cancellationToken: cancellationToken);
    }

    private async ValueTask<PagedResult<RecipeDto>> LoadAsync(GetRecipesQuery request, CancellationToken cancellationToken)
    {
        var query = _context.Recipes.AsQueryable();

        // A connected app does not see the user's own recipes filed under households it was not given.
        var restrict = _currentUser.Grant is not null;
        var accessible = restrict ? await _households.AccessibleIdsAsync(cancellationToken) : [];

        if (_currentUser.UserId.HasValue)
        {
            if (request.FavoritesOnly)
            {
                query = from r in query
                        join f in _context.FavoriteRecipes on r.Id equals f.RecipeId
                        where f.UserId == _currentUser.UserId && (r.IsPublic || (r.UserId == _currentUser.UserId
                            && (!restrict || r.HouseholdId == null || accessible.Contains(r.HouseholdId.Value))))
                        select r;
            }
            else
            {
                query = query.Where(r =>
                    (r.UserId == _currentUser.UserId
                        && (!restrict || r.HouseholdId == null || accessible.Contains(r.HouseholdId.Value))) ||
                    (request.IncludePublic && r.IsPublic) ||
                    (request.IncludeFavorites && r.IsPublic
                        && _context.FavoriteRecipes.Any(f => f.RecipeId == r.Id && f.UserId == _currentUser.UserId)));
            }
        }
        else
        {
            if (request.FavoritesOnly)
            {
                query = query.Where(r => false);
            }
            else
            {
                query = query.Where(r => r.IsPublic);
            }
        }

        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var searchTerm = request.SearchTerm.ToLower();
            query = query.Where(r =>
                r.Title.ToLower().Contains(searchTerm) ||
                (r.Description != null && r.Description.ToLower().Contains(searchTerm)) ||
                r.Ingredients.Any(i => i.IngredientText.ToLower().Contains(searchTerm)));
        }

        // Day bounds in UTC: from the start of the first day to the end of the last.
        if (request.AddedFrom is { } addedFrom)
        {
            var from = addedFrom.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            query = query.Where(r => r.CreatedAt >= from);
        }
        if (request.AddedTo is { } addedTo)
        {
            var before = addedTo.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            query = query.Where(r => r.CreatedAt < before);
        }
        if (request.EditedFrom is { } editedFrom)
        {
            var from = editedFrom.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            query = query.Where(r => r.UpdatedAt >= from);
        }
        if (request.EditedTo is { } editedTo)
        {
            var before = editedTo.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
            query = query.Where(r => r.UpdatedAt < before);
        }

        if (request.MaxTotalMinutes is { } maxMinutes)
        {
            query = query.Where(r => (r.PrepTimeMinutes != null || r.CookTimeMinutes != null)
                && (r.PrepTimeMinutes ?? 0) + (r.CookTimeMinutes ?? 0) <= maxMinutes);
        }

        // "frequent" is the recipes this viewer logs most, most-logged first. It leaves out ones never logged.
        var frequent = _currentUser.UserId is not null
            && string.Equals(request.SortBy, "frequent", StringComparison.OrdinalIgnoreCase);
        if (frequent) query = query.Where(r => r.DiaryEntries.Any(e => e.UserId == _currentUser.UserId));


        var sortedQuery = query.ApplySorting(
            request,
            SortMappings,
            defaultSort: r => r.CreatedAt,
            defaultDescending: true);
        if (frequent)
        {
            sortedQuery = query
                .OrderByDescending(r => r.DiaryEntries.Count(e => e.UserId == _currentUser.UserId))
                .ThenByDescending(r => r.DiaryEntries.Where(e => e.UserId == _currentUser.UserId).Max(e => (DateTime?)e.LoggedAt) ?? DateTime.MinValue);
        }
        else if (string.Equals(request.SortBy, "totalTime", StringComparison.OrdinalIgnoreCase))
        {
            // Quickest first unless desc; a recipe with no time at all sorts last either way.
            var slowest = string.Equals(request.SortOrder, "desc", StringComparison.OrdinalIgnoreCase);
            var withTime = query.OrderBy(r => r.PrepTimeMinutes == null && r.CookTimeMinutes == null);
            sortedQuery = slowest
                ? withTime.ThenByDescending(r => (r.PrepTimeMinutes ?? 0) + (r.CookTimeMinutes ?? 0))
                : withTime.ThenBy(r => (r.PrepTimeMinutes ?? 0) + (r.CookTimeMinutes ?? 0));
        }
        else if (string.IsNullOrWhiteSpace(request.SortBy) && _currentUser.UserId.HasValue)
        {
            sortedQuery = query
                .OrderByDescending(r => _context.FavoriteRecipes.Any(f => f.RecipeId == r.Id && f.UserId == _currentUser.UserId))
                .ThenByDescending(r => r.DiaryEntries.Where(e => e.UserId == _currentUser.UserId).Max(e => (DateTime?)e.LoggedAt) ?? DateTime.MinValue)
                .ThenByDescending(r => r.CreatedAt);
        }

        // A nutrition filter or sort reads every match in this order: nutrition is summed or stated
        // per recipe on read, so it is filtered and ordered here and then paged (#242).
        if (request.FiltersNutrition || (request.SortBy is { } key && NutritionSorts.ContainsKey(key)))
        {
            return await ByNutritionAsync(request, sortedQuery.ThenBy(r => r.Id), cancellationToken);
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var recipes = await Project(sortedQuery.ThenBy(r => r.Id).ApplyPaging(request)).ToListAsync(cancellationToken);

        // Nutrition is summed from ingredients for the current page only - two
        // extra queries, rather than a stored column that drifts.
        var totalsById = await RecipeNutritionLookup.ForRecipesAsync(
            _context, recipes.Select(r => r.Id).ToList(), cancellationToken);

        return new PagedResult<RecipeDto>
        {
            Items = recipes.Select(r => WithNutrition(r, totalsById)).ToList(),
            TotalCount = totalCount,
            Page = request.Page,
            PageSize = request.PageSize
        };
    }

    private async Task<PagedResult<RecipeDto>> ByNutritionAsync(GetRecipesQuery request, IQueryable<Domain.Entities.Recipe> query, CancellationToken cancellationToken)
    {
        var candidates = await query
            .Select(r => new { r.Id, r.Title })
            .Take(MaxNutritionCandidates)
            .ToListAsync(cancellationToken);

        // The same lookup the recipe shows: a sum of linked ingredients, else stated nutrition.
        var totals = await RecipeNutritionLookup.ForRecipesAsync(_context, candidates.Select(c => c.Id).ToList(), cancellationToken);

        bool Passes(Guid id)
        {
            if (!request.FiltersNutrition) return true;
            if (!totals.TryGetValue(id, out var t)) return false;
            return Within(t.Calories, request.MinCalories, request.MaxCalories)
                && Within(t.ProteinGrams, request.MinProtein, request.MaxProtein)
                && Within(t.CarbsGrams, request.MinCarbs, request.MaxCarbs)
                && Within(t.FatGrams, request.MinFat, request.MaxFat)
                && Within(t.ProteinCalorieRatio, request.MinProteinCalorieRatio, null);
        }

        var matches = candidates.Where(c => Passes(c.Id)).ToList();
        IEnumerable<Guid> ordered;
        if (request.SortBy is { } key && NutritionSorts.TryGetValue(key, out var sort))
        {
            var highFirst = request.SortOrder is null ? sort.HighFirst : string.Equals(request.SortOrder, "desc", StringComparison.OrdinalIgnoreCase);
            // A recipe with no nutrition sorts last whichever way the rest go.
            var known = matches.Where(c => totals.ContainsKey(c.Id));
            var byValue = highFirst
                ? known.OrderByDescending(c => sort.Value(totals[c.Id]))
                : known.OrderBy(c => sort.Value(totals[c.Id]));
            ordered = byValue.ThenBy(c => c.Title).Select(c => c.Id)
                .Concat(matches.Where(c => !totals.ContainsKey(c.Id)).Select(c => c.Id));
        }
        else
        {
            ordered = matches.Select(c => c.Id);
        }

        var page = Math.Max(1, request.Page);
        var size = Math.Clamp(request.PageSize, 1, 100);
        var pageIds = ordered.Skip((page - 1) * size).Take(size).ToList();
        var rows = await Project(_context.Recipes.Where(r => pageIds.Contains(r.Id))).ToListAsync(cancellationToken);
        var byId = rows.ToDictionary(r => r.Id);

        return new PagedResult<RecipeDto>
        {
            Items = pageIds.Where(byId.ContainsKey).Select(id => WithNutrition(byId[id], totals)).ToList(),
            TotalCount = matches.Count,
            Page = request.Page,
            PageSize = request.PageSize
        };
    }

    private static bool Within(decimal value, decimal? min, decimal? max) =>
        (min is null || value >= min) && (max is null || value <= max);

    private IQueryable<RecipeDto> Project(IQueryable<Domain.Entities.Recipe> recipes) => recipes.Select(r => new RecipeDto
    {
        Id = r.Id,
        Slug = r.Slug,
        Title = r.Title,
        Description = r.Description,
        Servings = r.Servings,
        PrepTimeMinutes = r.PrepTimeMinutes,
        CookTimeMinutes = r.CookTimeMinutes,
        ImageUrl = r.ImageUrl,
        IsPublic = r.IsPublic,
        IsOwner = _currentUser.UserId.HasValue && r.UserId == _currentUser.UserId,
        IsFavorited = _context.FavoriteRecipes.Any(f => f.RecipeId == r.Id && f.UserId == _currentUser.UserId),
        LastUsedAt = r.DiaryEntries.Where(e => e.UserId == _currentUser.UserId).Max(e => (DateTime?)e.LoggedAt),
        TimesLogged = r.DiaryEntries.Count(e => e.UserId == _currentUser.UserId),
        CreatedAt = r.CreatedAt,
        UpdatedAt = r.UpdatedAt
    });

    private static RecipeDto WithNutrition(RecipeDto recipe, IReadOnlyDictionary<Guid, RecipeNutritionTotals> totals) =>
        totals.TryGetValue(recipe.Id, out var t)
            ? recipe with
            {
                Nutrition = new RecipeNutritionDto
                {
                    CaloriesPerServing = t.Calories,
                    ProteinGrams = t.ProteinGrams,
                    CarbsGrams = t.CarbsGrams,
                    FatGrams = t.FatGrams,
                    FiberGrams = t.FiberGrams,
                    ProteinCalorieRatio = t.ProteinCalorieRatio
                }
            }
            : recipe;
}
