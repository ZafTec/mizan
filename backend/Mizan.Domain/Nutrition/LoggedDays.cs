namespace Mizan.Domain.Nutrition;

/// <summary>How the days of a food log read against the daily targets, one by one and together.</summary>
public static class LoggedDays
{
    public const string InProgress = "InProgress";
    public const string Logged = "Logged";
    public const string OnTarget = "OnTarget";
    public const string Over = "Over";
    public const string Under = "Under";

    internal const decimal LeastOfTarget = 0.8m;
    private const decimal MostOfTarget = 1.08m;

    /// <summary>A day that is not over is never judged, and neither is one without a target.</summary>
    public static string Standing(decimal calories, decimal? target, bool isToday)
    {
        if (isToday) return InProgress;
        if (target is not > 0) return Logged;
        if (calories > target * MostOfTarget) return Over;
        return calories < target * LeastOfTarget ? Under : OnTarget;
    }

    /// <summary>The days an average is taken over: today is left out while another day was logged, because it is not over.</summary>
    public static IReadOnlyList<T> ToAverage<T>(IEnumerable<T> logged, Func<T, bool> isToday)
    {
        var all = logged.ToList();
        var full = all.Where(day => !isToday(day)).ToList();
        return full.Count > 0 ? full : all;
    }

    /// <summary>In whole units, or nothing when no day was logged.</summary>
    public static decimal? Average(IEnumerable<decimal> values)
    {
        var all = values.ToList();
        return all.Count > 0 ? Math.Round(all.Average()) : null;
    }
}
