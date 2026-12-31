using MediatR;
using Mizan.Application.Interfaces;
using Mizan.Contracts.Nutrition;
using Mizan.Domain.Nutrition;

namespace Mizan.Application.Queries;

/// <summary>The person's check-in for a day, today by default.</summary>
public record GetDailyHabitsQuery(DateOnly? Date = null) : IRequest<DailyHabitsDto>;

public class GetDailyHabitsQueryHandler : IRequestHandler<GetDailyHabitsQuery, DailyHabitsDto>
{
    private readonly ICurrentUserService _currentUser;
    private readonly IUserClock _clock;
    private readonly ISender _sender;

    public GetDailyHabitsQueryHandler(ICurrentUserService currentUser, IUserClock clock, ISender sender)
    {
        _currentUser = currentUser;
        _clock = clock;
        _sender = sender;
    }

    public async Task<DailyHabitsDto> Handle(GetDailyHabitsQuery request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException("User must be authenticated");
        var date = request.Date ?? await _clock.TodayAsync(userId, cancellationToken);
        var day = await _sender.Send(new GetDailyNutritionQuery { Date = date }, cancellationToken);
        var goal = await _sender.Send(new GetUserGoalQuery(), cancellationToken);
        var habits = DailyHabits.Of(
            day.MealBreakdown.Select(meal => meal.MealType),
            day.TotalCalories, goal?.TargetCalories, day.TotalProtein, goal?.TargetProteinGrams);
        return new DailyHabitsDto(
            date,
            habits.Count(habit => habit.Done),
            [.. habits.Select(habit => new DailyHabitDto(habit.Key, habit.Done, habit.Amount, habit.Target))]);
    }
}
