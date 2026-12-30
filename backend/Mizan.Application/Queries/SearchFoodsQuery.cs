using System.Linq.Expressions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Mizan.Application.Common;
using Mizan.Application.Interfaces;

namespace Mizan.Application.Queries;

public record SearchFoodsQuery : IRequest<PagedResult<FoodDto>>, IPagedQuery, ISortableQuery
{
    public string? SearchTerm { get; init; }
    public string? Barcode { get; init; }
    public decimal? MinProteinCalorieRatio { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 20;
    public string? SortBy { get; init; }
    public string? SortOrder { get; init; }
}

[Mizan.Contracts.WebPage(Mizan.Contracts.WebPageAttribute.Food)]
public record FoodDto
{
    public Guid Id { get; init; }
    public string Slug { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string? Brand { get; init; }
    public string? Barcode { get; init; }
    public decimal ServingSize { get; init; }
    public string ServingUnit { get; init; } = string.Empty;
    public decimal CaloriesPer100g { get; init; }
    public decimal ProteinPer100g { get; init; }
    public decimal CarbsPer100g { get; init; }
    public decimal FatPer100g { get; init; }
    public decimal? FiberPer100g { get; init; }
    public decimal? SugarPer100g { get; init; }
    public decimal? SodiumPer100g { get; init; }
    public decimal ProteinCalorieRatio { get; init; }
    public bool IsVerified { get; init; }

    /// <summary>The viewer's own food: only they see it, and they may change and delete it.</summary>
    public bool IsMine { get; init; }
    public DateTime? LastUsedAt { get; init; }
}

public class SearchFoodsQueryHandler : IRequestHandler<SearchFoodsQuery, PagedResult<FoodDto>>
{
    private static readonly Dictionary<string, Expression<Func<Domain.Entities.Food, object>>> SortMappings = new(StringComparer.OrdinalIgnoreCase)
    {
        ["name"] = f => f.Name,
        ["calories"] = f => f.CaloriesPer100g,
        ["protein"] = f => f.ProteinPer100g,
        ["verified"] = f => f.IsVerified,
        ["proteinCalorieRatio"] = f => f.ProteinCalorieRatio
    };

    private static readonly HybridCacheEntryOptions CacheOptions = new()
    {
        Expiration = TimeSpan.FromHours(1),
        LocalCacheExpiration = TimeSpan.FromMinutes(5)
    };

    private readonly IMizanDbContext _context;
    private readonly HybridCache _cache;
    private readonly ICurrentUserService _currentUser;

    public SearchFoodsQueryHandler(IMizanDbContext context, HybridCache cache, ICurrentUserService currentUser)
    {
        _context = context;
        _cache = cache;
        _currentUser = currentUser;
    }

    public async Task<PagedResult<FoodDto>> Handle(SearchFoodsQuery request, CancellationToken cancellationToken)
    {
        // The user id is part of the key because results now include that user's
        // private foods. Without it, one user's cached page would be served to
        // another - a leak introduced by scoping, not present before it.
        var userId = _currentUser.UserId;
        var cacheKey = $"foods:search:{userId?.ToString() ?? "anon"}:{request.SearchTerm?.ToLower() ?? ""}:{request.Barcode ?? ""}:{request.MinProteinCalorieRatio}:{request.Page}:{request.PageSize}:{request.SortBy ?? ""}:{request.SortOrder ?? ""}";

        return await _cache.GetOrCreateAsync(
            cacheKey,
            request,
            LoadAsync,
            CacheOptions,
            tags: userId.HasValue ? [CacheTags.Foods, CacheTags.Nutrition(userId.Value)] : [CacheTags.Foods],
            cancellationToken: cancellationToken);
    }

    private async ValueTask<PagedResult<FoodDto>> LoadAsync(SearchFoodsQuery request, CancellationToken cancellationToken)
    {
        // Public foods, plus the caller's own. See docs/ARCHITECTURE.md#navigation-and-logging - before
        // Food.UserId existed, every user-created food was visible to everyone.
        var currentUserId = _currentUser.UserId;
        IQueryable<Domain.Entities.Food> query = _context.Foods
            .Where(f => f.UserId == null || f.UserId == currentUserId);

        if (!string.IsNullOrWhiteSpace(request.Barcode))
        {
            query = query.Where(f => f.Barcode == request.Barcode);
        }
        else if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            query = _context.FoodsMatching(query, request.SearchTerm);
        }

        if (request.MinProteinCalorieRatio.HasValue)
        {
            query = query.Where(f => f.ProteinCalorieRatio >= request.MinProteinCalorieRatio.Value);
        }

        var totalCount = await query.CountAsync(cancellationToken);

        var sortedQuery = query.ApplySorting(
            request,
            SortMappings,
            defaultSort: f => f.Name,
            defaultDescending: false);
        if (string.IsNullOrWhiteSpace(request.SortBy) && currentUserId.HasValue)
        {
            sortedQuery = query.OrderByDescending(f => f.DiaryEntries.Where(e => e.UserId == currentUserId).Max(e => (DateTime?)e.LoggedAt) ?? DateTime.MinValue)
                .ThenBy(f => f.Name);
        }

        var foods = await sortedQuery
            .ThenBy(f => f.Id)
            .ApplyPaging(request)
            .Select(f => new FoodDto
            {
                Id = f.Id,
                Slug = f.Slug,
                Name = f.Name,
                Brand = f.Brand,
                Barcode = f.Barcode,
                ServingSize = f.ServingSize,
                ServingUnit = f.ServingUnit,
                CaloriesPer100g = f.CaloriesPer100g,
                ProteinPer100g = f.ProteinPer100g,
                CarbsPer100g = f.CarbsPer100g,
                FatPer100g = f.FatPer100g,
                FiberPer100g = f.FiberPer100g,
                SugarPer100g = f.SugarPer100g,
                SodiumPer100g = f.SodiumPer100g,
                ProteinCalorieRatio = f.ProteinCalorieRatio,
                IsVerified = f.IsVerified,
                IsMine = f.UserId != null,
                LastUsedAt = f.DiaryEntries.Where(e => e.UserId == currentUserId).Max(e => (DateTime?)e.LoggedAt)
            })
            .ToListAsync(cancellationToken);

        return new PagedResult<FoodDto>
        {
            Items = foods,
            TotalCount = totalCount,
            Page = request.Page,
            PageSize = request.PageSize
        };
    }
}
