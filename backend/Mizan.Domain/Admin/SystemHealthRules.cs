using System.Globalization;

namespace Mizan.Domain.Admin;

public enum SystemHealthStatus
{
    Ok,
    Degraded,
    Down,

    /// <summary>Nothing is set up to check. Shown as such, never as a green tile.</summary>
    NotConfigured,
}

public sealed record HealthVerdict(SystemHealthStatus Status, string Detail);

/// <summary>
/// What each measurement on the system health page means. The probes collect
/// numbers; these rules decide the colour, so the thresholds live in one place
/// and a test can read them as a table.
/// </summary>
public static class SystemHealthRules
{
    /// <summary>A round trip slower than this is worth a look even though it worked.</summary>
    public static readonly TimeSpan SlowRoundTrip = TimeSpan.FromSeconds(1);

    /// <summary>Pending work older than this means the dispatcher is behind.</summary>
    public static readonly TimeSpan OutboxBehind = TimeSpan.FromMinutes(10);

    /// <summary>Pending work older than this means the dispatcher has stopped.</summary>
    public static readonly TimeSpan OutboxStalled = TimeSpan.FromHours(1);

    /// <summary>The share of a daily AI ceiling at which the tile turns amber.</summary>
    public const decimal AiWarnShare = 0.8m;

    /// <summary>
    /// How long after its last run a price source is late, from its five-field cron schedule: a monthly source
    /// (a day of the month) after 35 days, a weekly one after 9, any other after two. The BLS survey comes out
    /// once a month, and two days without it is not a fault (#334).
    /// </summary>
    public static TimeSpan PricesLateAfter(string? schedule)
    {
        var fields = (schedule ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (fields.Length != 5) return TimeSpan.FromDays(2);
        var daily = fields[2] == "*" || fields[2].Contains('/') || fields[2].Contains(',');
        return !daily ? TimeSpan.FromDays(35) : fields[4] != "*" ? TimeSpan.FromDays(9) : TimeSpan.FromDays(2);
    }

    public static HealthVerdict RoundTrip(bool configured, TimeSpan? elapsed, string? error)
    {
        if (!configured) return new(SystemHealthStatus.NotConfigured, "No connection is configured.");
        if (elapsed is null) return new(SystemHealthStatus.Down, error ?? "No answer.");
        var ms = $"{elapsed.Value.TotalMilliseconds.ToString("0", CultureInfo.InvariantCulture)} ms round trip";
        return elapsed.Value > SlowRoundTrip ? new(SystemHealthStatus.Degraded, $"Slow: {ms}") : new(SystemHealthStatus.Ok, ms);
    }

    public static HealthVerdict Outbox(int pending, int deadLettered, TimeSpan? oldestPending)
    {
        var detail = $"{pending} pending, {deadLettered} failed";
        if (oldestPending is { } age && pending > 0) detail += $", oldest {Age(age)}";

        if (oldestPending > OutboxStalled) return new(SystemHealthStatus.Down, detail);
        if (deadLettered > 0 || oldestPending > OutboxBehind) return new(SystemHealthStatus.Degraded, detail);
        return new(SystemHealthStatus.Ok, detail);
    }

    public static HealthVerdict Email(bool configured, int failedLastDay)
    {
        if (!configured) return new(SystemHealthStatus.NotConfigured, "No SMTP host is set.");
        var detail = failedLastDay == 1 ? "1 failed in the last 24 hours" : $"{failedLastDay} failed in the last 24 hours";
        return failedLastDay > 0 ? new(SystemHealthStatus.Degraded, detail) : new(SystemHealthStatus.Ok, detail);
    }

    public static HealthVerdict Ai(bool configured, long tokensToday, long tokenCeiling, long costMicrosToday, long costCeilingMicros)
    {
        if (!configured) return new(SystemHealthStatus.NotConfigured, "No AI provider is set.");

        var detail = string.Create(
            CultureInfo.InvariantCulture,
            $"{tokensToday:N0} of {tokenCeiling:N0} tokens, ${costMicrosToday / 1_000_000m:0.00} of ${costCeilingMicros / 1_000_000m:0.00} today");
        var share = Math.Max(Share(tokensToday, tokenCeiling), Share(costMicrosToday, costCeilingMicros));

        if (share >= 1m) return new(SystemHealthStatus.Down, $"Ceiling reached: {detail}");
        if (share >= AiWarnShare) return new(SystemHealthStatus.Degraded, detail);
        return new(SystemHealthStatus.Ok, detail);
    }

    public static HealthVerdict Reachable(bool configured, bool? reachable, string service)
    {
        if (!configured) return new(SystemHealthStatus.NotConfigured, $"No {service} address is set.");
        return reachable == true
            ? new(SystemHealthStatus.Ok, $"The {service} answered.")
            : new(SystemHealthStatus.Down, $"The {service} did not answer.");
    }

    public static HealthVerdict Configured(bool configured, string what) =>
        configured ? new(SystemHealthStatus.Ok, $"{what} is configured.") : new(SystemHealthStatus.NotConfigured, $"{what} is not configured.");

    /// <param name="feeds">The enabled sources that run on a schedule.</param>
    public static HealthVerdict Prices(bool configured, IReadOnlyList<PriceFeed> feeds, DateTime now)
    {
        if (!configured) return new(SystemHealthStatus.NotConfigured, "No prices worker is set.");
        if (feeds.Count == 0) return new(SystemHealthStatus.Degraded, "No source runs on a schedule.");
        if (feeds.FirstOrDefault(f => f.Failed) is { } failed) return new(SystemHealthStatus.Degraded, $"The last run of {failed.Name} failed.");
        if (feeds.FirstOrDefault(f => f.LastRunAt is null) is { } idle) return new(SystemHealthStatus.Degraded, $"{idle.Name} has not run yet.");
        if (feeds.FirstOrDefault(f => now - f.LastRunAt!.Value > PricesLateAfter(f.Schedule)) is { } late)
            return new(SystemHealthStatus.Degraded, $"{late.Name} last ran {Age(now - late.LastRunAt!.Value)} ago.");
        return new(SystemHealthStatus.Ok, $"Last run {Age(now - feeds.Max(f => f.LastRunAt!.Value))} ago");
    }

    private static decimal Share(long used, long ceiling) => ceiling <= 0 ? 0m : (decimal)used / ceiling;

    private static string Age(TimeSpan age) =>
        age.TotalMinutes < 1 ? "under a minute"
        : age.TotalHours < 1 ? $"{(int)age.TotalMinutes} min"
        : age.TotalDays < 2 ? $"{(int)age.TotalHours} h"
        : $"{(int)age.TotalDays} days";
}

/// <summary>A price source as its health is judged: its schedule and how its last run went.</summary>
public sealed record PriceFeed(string Name, string? Schedule, DateTime? LastRunAt, bool Failed);
