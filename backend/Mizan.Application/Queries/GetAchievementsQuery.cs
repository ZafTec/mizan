using System.Linq.Expressions;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Mizan.Application.Achievements;
using Mizan.Application.Common;
using Mizan.Application.Interfaces;

namespace Mizan.Application.Queries;

public record GetAchievementsQuery : IRequest<GetAchievementsResult>, IPagedQuery, ISortableQuery
{
    public string? Category { get; init; }
    public string? SearchTerm { get; init; }
    public int Page { get; init; } = 1;
    public int PageSize { get; init; } = 50;
    public string? SortBy { get; init; }
    public string? SortOrder { get; init; }
}

public record GetAchievementsResult
{
    public List<AchievementDto> Items { get; init; } = new();
    public int TotalCount { get; init; }
    public int Page { get; init; }
    public int PageSize { get; init; }
    public int TotalPages => PageSize > 0 ? (int)Math.Ceiling((double)TotalCount / PageSize) : 0;
    public int TotalPoints { get; init; }
    public int EarnedCount { get; init; }
    public int Level { get; init; }
    public string LevelName { get; init; } = "Rookie";

    /// <summary>The mark of the level, small.</summary>
    public string? LevelIconUrl { get; init; }
    public int LevelFloor { get; init; }
    public int? NextLevelAt { get; init; }

    /// <summary>Null at the top level, with <see cref="PointsToNextLevel"/>.</summary>
    public string? NextLevelName { get; init; }
    public int? PointsToNextLevel { get; init; }
}

public record AchievementDto
{
    public Guid Id { get; init; }
    public string Slug { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string? Description { get; init; }


    /// <summary>The badge, small, or the icon that an administrator uploaded.</summary>
    public string? IconUrl { get; init; }

    /// <summary>The same picture to show at full size.</summary>
    public string? LargeIconUrl { get; init; }

    /// <summary>The badge folding itself out of a flat sheet, once: an animated picture that ends on the badge. Null for an uploaded icon.</summary>
    public string? FoldingIconUrl { get; init; }
    public int Points { get; init; }
    public string? Category { get; init; }
    public string? CriteriaType { get; init; }
    public int Threshold { get; init; }
    public int Progress { get; init; }
    public bool IsEarned { get; init; }

    /// <summary>The badge folds itself when it opens, and a video shows how to fold it in paper. The video is unlocked by earning it.</summary>
    public bool HasFoldGuide { get; init; }
    public DateTime? EarnedAt { get; init; }
}

public class GetAchievementsQueryHandler : IRequestHandler<GetAchievementsQuery, GetAchievementsResult>
{
    private static readonly Dictionary<string, Expression<Func<Domain.Entities.Achievement, object>>> SortMappings =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ["name"] = a => a.Name,
            ["category"] = a => a.Category ?? string.Empty,
            ["points"] = a => a.Points,
            ["threshold"] = a => a.Threshold,
            ["criteriatype"] = a => a.CriteriaType ?? string.Empty,
        };

    private readonly IMizanDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly IUserStatsProvider _stats;
    private readonly IAppUrls _urls;

    public GetAchievementsQueryHandler(
        IMizanDbContext context, ICurrentUserService currentUser, IUserStatsProvider stats, IAppUrls urls)
    {
        _context = context;
        _currentUser = currentUser;
        _stats = stats;
        _urls = urls;
    }

    public async Task<GetAchievementsResult> Handle(GetAchievementsQuery request, CancellationToken cancellationToken)
    {
        if (!_currentUser.UserId.HasValue)
        {
            throw new UnauthorizedAccessException("User must be authenticated");
        }

        var userId = _currentUser.UserId.Value;

        var query = _context.Achievements.AsQueryable();

        if (!string.IsNullOrWhiteSpace(request.Category))
        {
            query = query.Where(a => a.Category == request.Category);
        }

        if (!string.IsNullOrWhiteSpace(request.SearchTerm))
        {
            var searchTerm = request.SearchTerm.Trim().ToLower();
            query = query.Where(a =>
                a.Name.ToLower().Contains(searchTerm) ||
                (a.Description != null && a.Description.ToLower().Contains(searchTerm)) ||
                (a.Category != null && a.Category.ToLower().Contains(searchTerm)));
        }

        var userAchievements = await _context.UserAchievements
            .Where(ua => ua.UserId == userId)
            .ToListAsync(cancellationToken);

        var userAchievementDict = userAchievements.ToDictionary(ua => ua.AchievementId, ua => ua.EarnedAt);

        var totalCount = await query.CountAsync(cancellationToken);

        // Append Id as tie-breaker so pages don't overlap when many rows share the
        // primary sort key (e.g. 30 achievements with distinct categories but
        // several in each, without this the DB may return the same row twice).
        var sortedQuery = query.ApplySorting(
            request,
            SortMappings,
            defaultSort: a => a.Category ?? string.Empty,
            defaultDescending: false)
            .ThenBy(a => a.Id);

        var pageAchievements = await sortedQuery
            .ApplyPaging(request)
            .ToListAsync(cancellationToken);

        // The same provider the evaluator uses. These were two separate
        // methods that disagreed, so a bar could sit at 30/30 without the
        // badge unlocking, or the reverse.
        var stats = await _stats.BuildAsync(
            userId,
            pageAchievements.Where(a => a.CriteriaType is not null).Select(a => a.CriteriaType!).ToHashSet(),
            cancellationToken);

        var items = pageAchievements.Select(a => (Achievement: a, Badge: ShippedBadge.Of(a.IconUrl))).Select(row => new AchievementDto
        {
            Id = row.Achievement.Id,
            Slug = row.Achievement.Slug,
            Name = row.Achievement.Name,
            Description = row.Achievement.Description,
            IconUrl = _urls.Asset(row.Achievement.IconUrl),
            LargeIconUrl = _urls.Asset(row.Badge?.Large ?? row.Achievement.IconUrl),
            FoldingIconUrl = _urls.Asset(row.Badge?.Folding),
            Points = row.Achievement.Points,
            Category = row.Achievement.Category,
            CriteriaType = row.Achievement.CriteriaType,
            Threshold = row.Achievement.Threshold,
            Progress = (int)stats.Value(row.Achievement.CriteriaType),
            IsEarned = userAchievementDict.ContainsKey(row.Achievement.Id),
            HasFoldGuide = row.Badge?.Folding is not null,
            EarnedAt = userAchievementDict.TryGetValue(row.Achievement.Id, out var earnedAt) ? earnedAt : null
        }).ToList();

        // Over everything earned, not over the page or the filter.
        var earnedIds = userAchievementDict.Keys.ToList();
        var earnedPoints = await _context.Achievements
            .Where(a => earnedIds.Contains(a.Id))
            .SumAsync(a => a.Points, cancellationToken);
        var level = Array.FindLastIndex(Levels, l => earnedPoints >= l.Floor);
        var next = level + 1 < Levels.Length ? Levels[level + 1] : default;

        return new GetAchievementsResult
        {
            Items = items,
            TotalCount = totalCount,
            Page = request.Page,
            PageSize = request.PageSize,
            TotalPoints = earnedPoints,
            EarnedCount = earnedIds.Count,
            Level = level + 1,
            LevelName = Levels[level].Name,
            LevelIconUrl = _urls.Asset(ShippedBadge.Level(Levels[level].Name)?.Small),
            LevelFloor = Levels[level].Floor,
            NextLevelAt = next.Name is null ? null : next.Floor,
            NextLevelName = next.Name,
            PointsToNextLevel = next.Name is null ? null : next.Floor - earnedPoints,
        };
    }

    private static readonly (string Name, int Floor)[] Levels =
        [("Rookie", 0), ("Bronze", 100), ("Silver", 500), ("Gold", 1500), ("Platinum", 5000)];
}
