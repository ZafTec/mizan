using System.Globalization;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Mizan.Application.Interfaces;
using Mizan.Contracts.Nutrition;
using Mizan.Domain;

namespace Mizan.Application.Queries;

/// <summary>The seven days that end on <paramref name="To"/>, the person's today by default.</summary>
/// <param name="IncludeTraining">False when the caller may read nutrition only.</param>
/// <param name="IncludeBody">False when the caller may not read body measurements.</param>
public sealed record GetWeekReportQuery(DateOnly? To = null, bool IncludeTraining = true, bool IncludeBody = true) : IRequest<WeekReportDto>;

public sealed class GetWeekReportQueryHandler : IRequestHandler<GetWeekReportQuery, WeekReportDto>
{
    /// <summary>A weight older than this before the week says nothing about the week's change.</summary>
    private const int EarlierWeightDays = 28;

    private readonly IMizanDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly IUserClock _clock;
    private readonly ISender _sender;

    public GetWeekReportQueryHandler(IMizanDbContext context, ICurrentUserService currentUser, IUserClock clock, ISender sender)
    {
        _context = context;
        _currentUser = currentUser;
        _clock = clock;
        _sender = sender;
    }

    public async Task<WeekReportDto> Handle(GetWeekReportQuery request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException("User must be authenticated");
        var today = await _clock.TodayAsync(userId, cancellationToken);
        var to = request.To is { } asked && asked < today ? asked : today;
        var from = to.AddDays(-6);

        var logged = (await _sender.Send(new GetDailyNutritionRangeQuery { Days = 7, EndDate = to }, cancellationToken))
            .Days.ToDictionary(day => day.Date);
        var goal = await _sender.Send(new GetUserGoalQuery(), cancellationToken);
        var days = Enumerable.Range(0, 7).Select(from.AddDays)
            .Select(date => logged.TryGetValue(date, out var day)
                ? new WeekReportDay(date, day.Calories, day.Protein, date == today)
                : new WeekReportDay(date, null, null, date == today))
            .ToList();

        var full = days.Where(day => day.Calories.HasValue && !day.IsToday).ToList();
        var averaged = full.Count > 0 ? full : days.Where(day => day.Calories.HasValue).ToList();

        var report = new WeekReportDto
        {
            From = from,
            To = to,
            Days = days,
            TargetCalories = goal?.TargetCalories is > 0 ? goal.TargetCalories : null,
            TargetProteinGrams = goal?.TargetProteinGrams is > 0 ? goal.TargetProteinGrams : null,
            LoggedDays = days.Count(day => day.Calories.HasValue),
            AverageCalories = averaged.Count > 0 ? Math.Round(averaged.Average(day => day.Calories!.Value)) : null,
            AverageProteinGrams = averaged.Count > 0 ? Math.Round(averaged.Average(day => day.ProteinGrams!.Value)) : null,
            AverageLeavesOutToday = full.Count > 0 && days.Any(day => day is { IsToday: true, Calories: not null }),
            Training = request.IncludeTraining ? await TrainingAsync(userId, from, to, cancellationToken) : null,
            Weight = request.IncludeBody ? await WeightAsync(userId, from, to, cancellationToken) : null,
        };
        return report with { Summary = InWords(report) };
    }

    private async Task<WeekReportTraining> TrainingAsync(Guid userId, DateOnly from, DateOnly to, CancellationToken ct)
    {
        var workouts = _context.Workouts.AsNoTracking().Where(w => w.UserId == userId && w.WorkoutDate >= from && w.WorkoutDate <= to);
        return new WeekReportTraining(
            await workouts.CountAsync(ct),
            await workouts.SelectMany(w => w.Exercises).SelectMany(e => e.Sets).CountAsync(set => set.Completed && set.Kind != SetKind.WarmUp, ct));
    }

    private async Task<WeekReportWeight?> WeightAsync(Guid userId, DateOnly from, DateOnly to, CancellationToken ct)
    {
        var weights = await _context.BodyMeasurements.AsNoTracking()
            .Where(m => m.UserId == userId && m.WeightKg != null && m.MeasurementDate <= to && m.MeasurementDate >= from.AddDays(-EarlierWeightDays))
            .OrderBy(m => m.MeasurementDate)
            .Select(m => new { m.MeasurementDate, Kg = m.WeightKg!.Value })
            .ToListAsync(ct);
        var latest = weights.LastOrDefault(w => w.MeasurementDate >= from);
        if (latest is null) return null;
        var before = weights.LastOrDefault(w => w.MeasurementDate < from)
            ?? weights.First(w => w.MeasurementDate >= from);
        return before.MeasurementDate == latest.MeasurementDate
            ? new WeekReportWeight(latest.Kg, latest.MeasurementDate, null, null)
            : new WeekReportWeight(latest.Kg, latest.MeasurementDate, latest.Kg - before.Kg, before.MeasurementDate);
    }

    /// <summary>The report in short sentences, for a caption, a screen reader and the assistant's model.</summary>
    private static List<string> InWords(WeekReportDto report)
    {
        var lines = new List<string>();
        if (report.LoggedDays == 0)
        {
            lines.Add("No food was logged in these 7 days.");
        }
        else
        {
            lines.Add($"Food logged on {report.LoggedDays} of 7 days.");
            lines.Add($"Average day: {Of(report.AverageCalories, report.TargetCalories, "kcal")}, {Of(report.AverageProteinGrams, report.TargetProteinGrams, "g protein")}"
                + (report.AverageLeavesOutToday ? ", today not counted." : "."));
        }
        if (report.Training is { } training)
        {
            lines.Add(training.Workouts == 0
                ? "No workouts logged."
                : $"{Count(training.Workouts, "workout")}, {Count(training.Sets, "set")} done.");
        }
        if (report.Weight is { } weight)
        {
            var change = weight.ChangeKg switch
            {
                null => string.Empty,
                0 => $", the same as on {Day(weight.Since!.Value)}",
                > 0 and var up => $", up {Kg(up)} kg since {Day(weight.Since!.Value)}",
                var down => $", down {Kg(-down.Value)} kg since {Day(weight.Since!.Value)}",
            };
            lines.Add($"Weight {Kg(weight.Kg)} kg{change}.");
        }
        return lines;
    }

    private static string Of(decimal? actual, decimal? target, string unit) =>
        target is { } value ? $"{Whole(actual)} of {Whole(value)} {unit}" : $"{Whole(actual)} {unit}";

    private static string Count(int count, string noun) => $"{Whole(count)} {noun}{(count == 1 ? string.Empty : "s")}";
    private static string Whole(decimal? value) => (value ?? 0).ToString("#,0", CultureInfo.InvariantCulture);
    private static string Kg(decimal value) => value.ToString("0.#", CultureInfo.InvariantCulture);
    private static string Day(DateOnly date) => date.ToString("d MMM", CultureInfo.InvariantCulture);
}

/// <summary>The same report as a picture, for a chat (<see cref="IWeekReportImage"/>). It is for the person, who may see all of it.</summary>
public sealed record GetWeekReportImageQuery(DateOnly? To = null) : IRequest<byte[]>;

public sealed class GetWeekReportImageQueryHandler : IRequestHandler<GetWeekReportImageQuery, byte[]>
{
    private readonly ISender _sender;
    private readonly IWeekReportImage _image;

    public GetWeekReportImageQueryHandler(ISender sender, IWeekReportImage image)
    {
        _sender = sender;
        _image = image;
    }

    public async Task<byte[]> Handle(GetWeekReportImageQuery request, CancellationToken cancellationToken) =>
        _image.Draw(await _sender.Send(new GetWeekReportQuery(request.To), cancellationToken));
}
