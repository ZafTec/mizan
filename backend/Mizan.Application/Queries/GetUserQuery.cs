using MediatR;
using Microsoft.EntityFrameworkCore;
using Mizan.Application.Interfaces;
using Mizan.Contracts.Users;
using Mizan.Domain.Entities;

namespace Mizan.Application.Queries;

public record GetUserQuery(Guid UserId) : IRequest<UserDto?>;

public class GetUserQueryHandler : IRequestHandler<GetUserQuery, UserDto?>
{
    private readonly IMizanDbContext _context;
    private readonly IUserClock _clock;

    public GetUserQueryHandler(IMizanDbContext context, IUserClock clock)
    {
        _context = context;
        _clock = clock;
    }

    public async Task<UserDto?> Handle(GetUserQuery request, CancellationToken cancellationToken)
    {
        // Only the active goal is shown, so the goal history is not loaded (nor multiplied by the streaks).
        var user = await _context.Users.AsNoTracking()
            .Include(u => u.Goals.Where(g => g.IsActive))
            .Include(u => u.Streaks)
            .FirstOrDefaultAsync(u => u.Id == request.UserId, cancellationToken);

        if (user == null)
        {
            return null;
        }

        var currentGoal = user.Goals.FirstOrDefault(g => g.IsActive);

        // This used to return CurrentCount raw, so a lapsed streak kept
        // showing its old length in the header indefinitely. StreakClock is
        // now the only thing that answers "how long is it".
        var stored = user.Streaks
            .OrderByDescending(s => s.LastActivityDate)
            .FirstOrDefault();

        var currentStreak = stored is null
            ? 0
            : (await _clock.EvaluateAsync(
                user.Id,
                stored.CurrentCount,
                stored.LongestCount,
                stored.LastActivityDate,
                stored.FreezesAvailable,
                cancellationToken)).CurrentCount;

        return new UserDto(
            user.Id,
            user.Email,
            user.Name,
            user.Image,
            user.CreatedAt,
            currentGoal != null ? new UserGoalSummaryDto(
                currentGoal.TargetCalories,
                currentGoal.TargetProteinGrams,
                currentGoal.TargetCarbsGrams,
                currentGoal.TargetFatGrams
            ) : null,
            currentStreak,
            user.PriceRegionCode ?? Domain.Pricing.PriceRegionDefaults.Code,
            user.NotifyByTelegram,
            user.TimeZoneId
        );
    }
}
