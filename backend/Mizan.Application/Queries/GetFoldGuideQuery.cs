using MediatR;
using Microsoft.EntityFrameworkCore;
using Mizan.Application.Achievements;
using Mizan.Application.Exceptions;
using Mizan.Application.Interfaces;
using Mizan.Contracts.Achievements;
using Mizan.Domain.Entities;

namespace Mizan.Application.Queries;

/// <summary>How to fold a badge the person has earned.</summary>
/// <param name="Achievement">The achievement's slug or id.</param>
public sealed record GetFoldGuideQuery(string Achievement) : IRequest<FoldGuideDto>;

/// <summary>The path of that guide's video on this server.</summary>
public sealed record GetFoldGuideVideoQuery(string Achievement) : IRequest<string>;

public sealed class GetFoldGuideQueryHandler : IRequestHandler<GetFoldGuideQuery, FoldGuideDto>, IRequestHandler<GetFoldGuideVideoQuery, string>
{
    public const string Locked = "Earn this badge first. Its fold guide unlocks with it.";

    private readonly IMizanDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly IRecordKeys _keys;
    private readonly IFoldGuides _guides;

    public GetFoldGuideQueryHandler(IMizanDbContext context, ICurrentUserService currentUser, IRecordKeys keys, IFoldGuides guides)
    {
        _context = context;
        _currentUser = currentUser;
        _keys = keys;
        _guides = guides;
    }

    public async Task<FoldGuideDto> Handle(GetFoldGuideQuery request, CancellationToken cancellationToken)
    {
        var (achievement, guide) = await UnlockedAsync(request.Achievement, cancellationToken);
        return new FoldGuideDto(
            achievement.Name,
            achievement.Slug,
            guide.Model,
            guide.Paper,
            guide.Traditional,
            guide.Seconds,
            guide.Steps.Select(step => new FoldStepDto(step.Text, step.Start)).ToList());
    }

    public async Task<string> Handle(GetFoldGuideVideoQuery request, CancellationToken cancellationToken) =>
        (await UnlockedAsync(request.Achievement, cancellationToken)).Guide.VideoPath;

    /// <summary>The words and the video pass through here, so neither leaves the server for a badge that is not earned.</summary>
    private async Task<(Achievement Achievement, FoldGuide Guide)> UnlockedAsync(string key, CancellationToken ct)
    {
        if (_currentUser.UserId is not { } userId) throw new UnauthorizedAccessException("User must be authenticated");

        var id = await _keys.IdAsync<Achievement>(key, ct);
        var achievement = await _context.Achievements.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id, ct)
            ?? throw new EntityNotFoundException("Achievement", key);
        if (ShippedBadge.Key(achievement.IconUrl) is not { } badge || _guides.Find(badge) is not { } guide)
            throw new EntityNotFoundException($"{achievement.Name} has no fold guide.");
        if (!await _context.UserAchievements.AnyAsync(earned => earned.UserId == userId && earned.AchievementId == id, ct))
            throw new ForbiddenAccessException(Locked);

        return (achievement, guide);
    }
}
