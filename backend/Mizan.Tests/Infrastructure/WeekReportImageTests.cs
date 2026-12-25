using FluentAssertions;
using Mizan.Contracts.Nutrition;
using Mizan.Infrastructure.Reports;
using SkiaSharp;
using Xunit;

namespace Mizan.Tests.Infrastructure;

public class WeekReportImageTests
{
    private static readonly DateOnly To = new(2026, 12, 25);

    private static WeekReportDto Week(decimal?[] calories, decimal? target = 2200, WeekReportTraining? training = null, WeekReportWeight? weight = null) => new()
    {
        From = To.AddDays(-6),
        To = To,
        Days = calories.Select((kcal, i) => new WeekReportDay(To.AddDays(i - 6), kcal, kcal / 15, i == 6)).ToList(),
        TargetCalories = target,
        TargetProteinGrams = target / 15,
        LoggedDays = calories.Count(kcal => kcal.HasValue),
        AverageCalories = calories.Any(kcal => kcal.HasValue) ? 2050 : null,
        AverageProteinGrams = calories.Any(kcal => kcal.HasValue) ? 131 : null,
        AverageLeavesOutToday = calories[6].HasValue,
        Training = training,
        Weight = weight,
    };

    public static TheoryData<string, WeekReportDto> Weeks => new()
    {
        { "full", Week([2150, 1980, 2310, 2050, null, 1890, 940], training: new(3, 45), weight: new(80.4m, To, -0.6m, To.AddDays(-9))) },
        { "empty", Week([null, null, null, null, null, null, null], training: new(0, 0)) },
        { "no-target", Week([12_400, 1, 0, 2050, 2100, 1890, null], target: null, weight: new(102.35m, To, null, null)) },
    };

    /// <summary>
    /// Every kind of week draws, with its own font on a machine that has none, and the tallest bar and its number
    /// stay under the heading.
    /// </summary>
    [Theory]
    [MemberData(nameof(Weeks))]
    public void AnyWeekDrawsInsideItsFrame(string name, WeekReportDto week)
    {
        var png = new WeekReportImage().Draw(week);
        if (Environment.GetEnvironmentVariable("WEEK_REPORT_OUT") is { } folder) File.WriteAllBytes(Path.Combine(folder, $"week-{name}.png"), png);

        using var bitmap = SKBitmap.Decode(png);
        (bitmap.Width, bitmap.Height).Should().Be((1080, 1200));
        var paper = bitmap.GetPixel(2, 2);
        for (var x = 0; x < bitmap.Width; x++) bitmap.GetPixel(x, 305).Should().Be(paper, "nothing reaches the heading's line");
        for (var y = 0; y < bitmap.Height; y++) bitmap.GetPixel(bitmap.Width - 20, y).Should().Be(paper, "nothing runs off the right edge");
    }
}
