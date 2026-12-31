using MediatR;
using Microsoft.EntityFrameworkCore;
using Mizan.Application.Interfaces;
using Mizan.Application.Features;
using Mizan.Domain;
using Mizan.Domain.Features;

namespace Mizan.Application.Queries;

internal static class SocialNames
{
    /// <summary>For a person with neither a social profile nor a name. Never the e-mail address: other people read this.</summary>
    public const string Unnamed = "Mizan member";
}

public record SocialProfileDto(Guid UserId, string DisplayName, string? Bio, string? AvatarUrl, bool DefaultPublishWorkouts, string? ShareToken);
public record GetMySocialProfileQuery : IRequest<SocialProfileDto?>;
public sealed class GetMySocialProfileQueryHandler : IRequestHandler<GetMySocialProfileQuery, SocialProfileDto?>
{
    private readonly IMizanDbContext _context; private readonly ICurrentUserService _currentUser;
    public GetMySocialProfileQueryHandler(IMizanDbContext context, ICurrentUserService currentUser) { _context = context; _currentUser = currentUser; }
    public Task<SocialProfileDto?> Handle(GetMySocialProfileQuery request, CancellationToken ct)
    {
        var id = _currentUser.UserId ?? throw new UnauthorizedAccessException();
        return _context.SocialProfiles.Where(p => p.UserId == id).Select(p => new SocialProfileDto(p.UserId, p.DisplayName, p.Bio, p.AvatarUrl, p.DefaultPublishWorkouts, p.ShareToken)).FirstOrDefaultAsync(ct);
    }
}

public record GetSharedSocialProfileQuery(string Token) : IRequest<SocialProfileDto?>;
public sealed class GetSharedSocialProfileQueryHandler : IRequestHandler<GetSharedSocialProfileQuery, SocialProfileDto?>
{
    private readonly IMizanDbContext _context; public GetSharedSocialProfileQueryHandler(IMizanDbContext context) => _context = context;
    public Task<SocialProfileDto?> Handle(GetSharedSocialProfileQuery request, CancellationToken ct) => _context.SocialProfiles.Where(p => p.ShareToken == request.Token)
        .Select(p => new SocialProfileDto(p.UserId, p.DisplayName, null, p.AvatarUrl, false, null)).FirstOrDefaultAsync(ct);
}

public record FollowDto(Guid Id, Guid UserId, string DisplayName, string? AvatarUrl, string Status, DateTime CreatedAt, DateTime? RespondedAt);
public record GetFollowsQuery(string Direction = "in", string? Status = null) : IRequest<IReadOnlyList<FollowDto>>;
public sealed class GetFollowsQueryHandler : IRequestHandler<GetFollowsQuery, IReadOnlyList<FollowDto>>
{
    private readonly IMizanDbContext _context; private readonly ICurrentUserService _currentUser;
    public GetFollowsQueryHandler(IMizanDbContext context, ICurrentUserService currentUser) { _context = context; _currentUser = currentUser; }
    public async Task<IReadOnlyList<FollowDto>> Handle(GetFollowsQuery request, CancellationToken ct)
    {
        var id = _currentUser.UserId ?? throw new UnauthorizedAccessException();
        var incoming = !string.Equals(request.Direction, "out", StringComparison.OrdinalIgnoreCase);
        var query = _context.Follows.Where(f => incoming ? f.FolloweeUserId == id : f.FollowerUserId == id);
        if (!string.IsNullOrWhiteSpace(request.Status)) query = query.Where(f => f.Status == request.Status);
        return await query.OrderByDescending(f => f.CreatedAt).Select(f => new FollowDto(f.Id,
            incoming ? f.FollowerUserId : f.FolloweeUserId,
            incoming
                ? _context.SocialProfiles.Where(p => p.UserId == f.FollowerUserId).Select(p => p.DisplayName).FirstOrDefault() ?? f.Follower.Name ?? SocialNames.Unnamed
                : _context.SocialProfiles.Where(p => p.UserId == f.FolloweeUserId).Select(p => p.DisplayName).FirstOrDefault() ?? f.Followee.Name ?? SocialNames.Unnamed,
            incoming
                ? _context.SocialProfiles.Where(p => p.UserId == f.FollowerUserId).Select(p => p.AvatarUrl).FirstOrDefault() ?? f.Follower.Image
                : _context.SocialProfiles.Where(p => p.UserId == f.FolloweeUserId).Select(p => p.AvatarUrl).FirstOrDefault() ?? f.Followee.Image,
            f.Status, f.CreatedAt, f.RespondedAt)).ToListAsync(ct);
    }
}

public record WorkoutFeedExerciseDto(string Name, string? MuscleGroup, int Sets, decimal TopWeightKg, int TopReps);
public record WorkoutFeedSummaryDto(Guid Id, string Name, DateOnly Date, int? DurationMinutes, decimal TotalVolumeKg, IReadOnlyList<WorkoutFeedExerciseDto> Exercises);
public record FeedReactionDto(Guid Id, Guid UserId, string Emoji);
public record FeedCommentDto(Guid Id, Guid UserId, string DisplayName, string Body, DateTime CreatedAt);
public record FeedItemDto(Guid Id, Guid UserId, string DisplayName, string? AvatarUrl, string Type, string? Caption, DateTime CreatedAt,
    WorkoutFeedSummaryDto? Workout, IReadOnlyList<FeedReactionDto> Reactions, IReadOnlyList<FeedCommentDto> Comments);
public record SocialFeedResult(IReadOnlyList<FeedItemDto> Items, int TotalCount, int Page, int PageSize);
[RequiresFeature(FeatureFlags.SocialFeed)]
public record GetSocialFeedQuery(int Page = 1, int PageSize = 20) : IRequest<SocialFeedResult>;
public sealed class GetSocialFeedQueryHandler : IRequestHandler<GetSocialFeedQuery, SocialFeedResult>
{
    private readonly IMizanDbContext _context; private readonly ICurrentUserService _currentUser;
    public GetSocialFeedQueryHandler(IMizanDbContext context, ICurrentUserService currentUser) { _context = context; _currentUser = currentUser; }
    public async Task<SocialFeedResult> Handle(GetSocialFeedQuery request, CancellationToken ct)
    {
        var id = _currentUser.UserId ?? throw new UnauthorizedAccessException();
        var hasProfile = await _context.SocialProfiles.AnyAsync(profile => profile.UserId == id, ct);
        var page = Math.Max(1, request.Page);
        var size = Math.Clamp(request.PageSize, 1, 100);
        if (!hasProfile) return new SocialFeedResult([], 0, page, size);

        var allowedUserIds = _context.Follows
            .Where(follow => follow.FollowerUserId == id && follow.Status == "Accepted")
            .Select(follow => follow.FolloweeUserId);
        var feedQuery = _context.FeedItems.AsNoTracking()
            .Where(item => item.UserId == id || allowedUserIds.Contains(item.UserId));
        var total = await feedQuery.CountAsync(ct);
        var pageRows = await feedQuery
            .OrderByDescending(item => item.CreatedAt)
            .Skip((page - 1) * size)
            .Take(size)
            .Select(item => new
            {
                item.Id,
                item.UserId,
                DisplayName = _context.SocialProfiles.Where(p => p.UserId == item.UserId).Select(p => p.DisplayName).FirstOrDefault() ?? item.User.Name ?? SocialNames.Unnamed,
                AvatarUrl = _context.SocialProfiles.Where(p => p.UserId == item.UserId).Select(p => p.AvatarUrl).FirstOrDefault() ?? item.User.Image,
                item.Type,
                item.Caption,
                item.CreatedAt,
                item.WorkoutId,
                WorkoutName = item.Workout == null ? null : item.Workout.Name,
                WorkoutDate = item.Workout == null ? (DateOnly?)null : item.Workout.WorkoutDate,
                WorkoutDurationMinutes = item.Workout == null ? null : item.Workout.DurationMinutes,
                TotalVolumeKg = item.Workout == null
                    ? 0
                    : item.Workout.Exercises.SelectMany(exercise => exercise.Sets)
                        .Where(set => set.Completed && set.Kind != SetKind.WarmUp)
                        .Sum(set => (set.WeightKg ?? 0) * (set.Reps ?? 0))
            })
            .ToListAsync(ct);

        var itemIds = pageRows.Select(item => item.Id).ToArray();
        var workoutIds = pageRows.Where(item => item.WorkoutId.HasValue).Select(item => item.WorkoutId!.Value).ToArray();
        var exerciseRows = await _context.WorkoutExercises.AsNoTracking()
            .Where(exercise => workoutIds.Contains(exercise.WorkoutId))
            .OrderBy(exercise => exercise.SortOrder)
            .Select(exercise => new
            {
                exercise.WorkoutId,
                Summary = new WorkoutFeedExerciseDto(
                    exercise.Exercise.Name,
                    exercise.Exercise.MuscleGroup,
                    exercise.Sets.Count(set => set.Completed && set.Kind != SetKind.WarmUp),
                    exercise.Sets.Any(set => set.Completed && set.Kind != SetKind.WarmUp) ? exercise.Sets.Where(set => set.Completed && set.Kind != SetKind.WarmUp).Max(set => set.WeightKg ?? 0) : 0,
                    exercise.Sets.Any(set => set.Completed && set.Kind != SetKind.WarmUp) ? exercise.Sets.Where(set => set.Completed && set.Kind != SetKind.WarmUp).Max(set => set.Reps ?? 0) : 0)
            })
            .ToListAsync(ct);
        var exercisesByWorkout = exerciseRows
            .GroupBy(row => row.WorkoutId)
            .ToDictionary(group => group.Key, group => (IReadOnlyList<WorkoutFeedExerciseDto>)group.Select(row => row.Summary).ToList());
        var reactionsByItem = (await _context.FeedReactions.AsNoTracking()
            .Where(reaction => itemIds.Contains(reaction.FeedItemId))
            .Select(reaction => new { reaction.FeedItemId, Dto = new FeedReactionDto(reaction.Id, reaction.UserId, reaction.Emoji) })
            .ToListAsync(ct))
            .GroupBy(row => row.FeedItemId)
            .ToDictionary(group => group.Key, group => (IReadOnlyList<FeedReactionDto>)group.Select(row => row.Dto).ToList());
        var commentsByItem = (await _context.FeedComments.AsNoTracking()
            .Where(comment => itemIds.Contains(comment.FeedItemId) && comment.DeletedAt == null)
            .OrderBy(comment => comment.CreatedAt)
            .Select(comment => new
            {
                comment.FeedItemId,
                Dto = new FeedCommentDto(
                    comment.Id,
                    comment.UserId,
                    _context.SocialProfiles.Where(p => p.UserId == comment.UserId).Select(p => p.DisplayName).FirstOrDefault() ?? comment.User.Name ?? SocialNames.Unnamed,
                    comment.Body,
                    comment.CreatedAt)
            })
            .ToListAsync(ct))
            .GroupBy(row => row.FeedItemId)
            .ToDictionary(group => group.Key, group => (IReadOnlyList<FeedCommentDto>)group.Select(row => row.Dto).ToList());

        var items = pageRows.Select(item => new FeedItemDto(
            item.Id,
            item.UserId,
            item.DisplayName,
            item.AvatarUrl,
            item.Type,
            item.Caption,
            item.CreatedAt,
            item.WorkoutId.HasValue && item.WorkoutDate.HasValue
                ? new WorkoutFeedSummaryDto(
                    item.WorkoutId.Value,
                    item.WorkoutName ?? "Workout",
                    item.WorkoutDate.Value,
                    item.WorkoutDurationMinutes,
                    item.TotalVolumeKg,
                    exercisesByWorkout.GetValueOrDefault(item.WorkoutId.Value) ?? [])
                : null,
            reactionsByItem.GetValueOrDefault(item.Id) ?? [],
            commentsByItem.GetValueOrDefault(item.Id) ?? [])).ToList();
        return new SocialFeedResult(items, total, page, size);
    }
}

public record ContentReportDto(Guid Id, Guid? ReporterUserId, string TargetType, Guid TargetId, string Reason, string Status, DateTime CreatedAt, DateTime? ResolvedAt, Guid? ResolvedByUserId, string? ResolutionNote);
public record ContentReportListResult(IReadOnlyList<ContentReportDto> Items, int TotalCount, int Page, int PageSize);
public record GetContentReportsQuery(string Status = "Open", int Page = 1, int PageSize = 20) : IRequest<ContentReportListResult>;
public sealed class GetContentReportsQueryHandler : IRequestHandler<GetContentReportsQuery, ContentReportListResult>
{
    private readonly IMizanDbContext _context; private readonly ICurrentUserService _currentUser;
    public GetContentReportsQueryHandler(IMizanDbContext context, ICurrentUserService currentUser) { _context = context; _currentUser = currentUser; }
    public async Task<ContentReportListResult> Handle(GetContentReportsQuery request, CancellationToken ct)
    {
        if (!_currentUser.IsInRole("admin")) throw new UnauthorizedAccessException();
        var query = _context.ContentReports.Where(r => r.Status == request.Status); var total = await query.CountAsync(ct);
        var items = await query.OrderBy(r => r.CreatedAt).Skip((Math.Max(1, request.Page) - 1) * Math.Clamp(request.PageSize, 1, 100)).Take(Math.Clamp(request.PageSize, 1, 100))
            .Select(r => new ContentReportDto(r.Id, r.ReporterUserId, r.TargetType, r.TargetId, r.Reason, r.Status, r.CreatedAt, r.ResolvedAt, r.ResolvedByUserId, r.ResolutionNote)).ToListAsync(ct);
        return new ContentReportListResult(items, total, Math.Max(1, request.Page), Math.Clamp(request.PageSize, 1, 100));
    }
}

public record SocialAnalyticsDto(int Profiles, int PendingFollows, int AcceptedFollows, int FeedItems, int OpenReports, int ActionedReports);
public record GetSocialAnalyticsQuery : IRequest<SocialAnalyticsDto>;
public sealed class GetSocialAnalyticsQueryHandler : IRequestHandler<GetSocialAnalyticsQuery, SocialAnalyticsDto>
{
    private readonly IMizanDbContext _context; private readonly ICurrentUserService _currentUser;
    public GetSocialAnalyticsQueryHandler(IMizanDbContext context, ICurrentUserService currentUser) { _context = context; _currentUser = currentUser; }
    public async Task<SocialAnalyticsDto> Handle(GetSocialAnalyticsQuery request, CancellationToken ct)
    {
        if (!_currentUser.IsInRole("admin")) throw new UnauthorizedAccessException();
        return new SocialAnalyticsDto(await _context.SocialProfiles.CountAsync(ct), await _context.Follows.CountAsync(f => f.Status == "Pending", ct),
            await _context.Follows.CountAsync(f => f.Status == "Accepted", ct), await _context.FeedItems.CountAsync(ct),
            await _context.ContentReports.CountAsync(r => r.Status == "Open", ct), await _context.ContentReports.CountAsync(r => r.Status == "Actioned", ct));
    }
}
