using Mizan.Application.Notifications;
using Microsoft.EntityFrameworkCore;
using Mizan.Application.Achievements;
using Mizan.Application.Interfaces;
using Mizan.Domain.Achievements;
using Mizan.Domain.Entities;

namespace Mizan.Infrastructure.Services;

public class AchievementEvaluator : IAchievementEvaluator
{
    private readonly IMizanDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly IUserStatsProvider _stats;
    private readonly IAchievementCatalogue _catalogue;
    private readonly IAppUrls _urls;
    private readonly INotificationWriter? _notifications;
    private readonly IAchievementCards? _cards;

    public AchievementEvaluator(
        IMizanDbContext context,
        ICurrentUserService currentUser,
        IUserStatsProvider stats,
        IAchievementCatalogue catalogue,
        IAppUrls urls,
        INotificationWriter? notifications = null,
        IAchievementCards? cards = null)
    {
        _context = context;
        _currentUser = currentUser;
        _stats = stats;
        _catalogue = catalogue;
        _urls = urls;
        _notifications = notifications;
        _cards = cards;
    }

    public async Task<IReadOnlyList<UnlockedAchievement>> EvaluateAsync(
        CancellationToken cancellationToken = default,
        IReadOnlyCollection<string>? criteriaTypes = null)
    {
        if (!_currentUser.UserId.HasValue)
        {
            return Array.Empty<UnlockedAchievement>();
        }

        var userId = _currentUser.UserId.Value;

        var earnedIds = await _context.UserAchievements
            .Where(ua => ua.UserId == userId)
            .Select(ua => ua.AchievementId)
            .ToListAsync(cancellationToken);

        // The catalogue is seed data that changes when an admin edits it, not
        // when a user logs a meal. Reading it from Redis keeps a table scan off
        // the hot path.
        var earned = earnedIds.ToHashSet();
        var candidates = (await _catalogue.MeasurableAsync(cancellationToken))
            .Where(a => !earned.Contains(a.Id))
            .Where(a => criteriaTypes is null
                || a.CriteriaType == CriteriaTypes.PointsTotal
                || criteriaTypes.Contains(a.CriteriaType!))
            .ToList();

        if (candidates.Count == 0)
        {
            return Array.Empty<UnlockedAchievement>();
        }

        var stats = await _stats.BuildAsync(
            userId, candidates.Select(candidate => candidate.CriteriaType!).ToHashSet(), cancellationToken);

        // Pass 1: evaluate everything except points-based criteria (which depend on this pass's results).
        var unlocks = new List<Achievement>();
        foreach (var achievement in candidates)
        {
            if (achievement.CriteriaType == CriteriaTypes.PointsTotal) continue;
            if (stats.Meets(achievement.CriteriaType, achievement.Threshold)) unlocks.Add(achievement);
        }

        stats = stats with { EarnedPoints = stats.EarnedPoints + unlocks.Sum(a => a.Points) };

        // Pass 2: evaluate points-based achievements with the updated total.
        foreach (var achievement in candidates)
        {
            if (achievement.CriteriaType != CriteriaTypes.PointsTotal) continue;
            if (unlocks.Contains(achievement)) continue;
            if (stats.Meets(achievement.CriteriaType, achievement.Threshold)) unlocks.Add(achievement);
        }

        if (unlocks.Count == 0)
        {
            return Array.Empty<UnlockedAchievement>();
        }

        await _context.ExecuteInTransactionAsync(async ct =>
        {
            await _context.LockRewardsAsync(userId, ct);
            // Another request can have earned the same ones since the first read.
            var ids = unlocks.Select(a => a.Id).ToList();
            var taken = await _context.UserAchievements
                .Where(ua => ua.UserId == userId && ids.Contains(ua.AchievementId))
                .Select(ua => ua.AchievementId)
                .ToListAsync(ct);
            unlocks.RemoveAll(a => taken.Contains(a.Id));
            if (unlocks.Count == 0) return 0;

            var now = DateTime.UtcNow;
            foreach (var a in unlocks)
            {
                _context.UserAchievements.Add(new UserAchievement { UserId = userId, AchievementId = a.Id, EarnedAt = now });
                if (_notifications is null) continue;
                var image = _cards is null ? null : await _cards.ImageUrlAsync(a, ct);
                await _notifications.SendAsync(
                    new NotificationSend(userId, "achievement_unlocked", NotificationMessages.Achievement(a, image), NotificationMessages.AchievementsPath),
                    ct);
            }

            return await _context.SaveChangesAsync(ct);
        }, cancellationToken);

        return unlocks
            .Select(a => new UnlockedAchievement(a.Id, a.Name, a.Description, _urls.Asset(a.IconUrl), a.Points, a.Category, a.Slug, ShippedBadge.Key(a.IconUrl) is not null))
            .ToList();
    }

}
