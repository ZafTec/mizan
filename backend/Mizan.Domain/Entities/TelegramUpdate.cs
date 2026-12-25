namespace Mizan.Domain.Entities;

/// <summary>
/// One update Telegram sent to the bot's webhook, kept before the webhook answers so a restart or a failure does
/// not lose it (#201). The id is Telegram's own, so the same update sent twice is one row. The payload is a
/// person's message: it goes when the update is finished, and the row goes after a week.
/// </summary>
public class TelegramUpdate
{
    /// <summary>Attempts before the bot stops and tells the person.</summary>
    public const int MaxAttempts = 3;

    /// <summary>How long one attempt holds the update. Longer than the slowest turn, so a running one is never taken twice.</summary>
    public static readonly TimeSpan Lease = TimeSpan.FromMinutes(10);

    public static readonly TimeSpan KeepFor = TimeSpan.FromDays(7);

    public long UpdateId { get; set; }
    public long ChatId { get; set; }
    public string? Payload { get; set; }
    public int Attempts { get; set; }
    public DateTime ReceivedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Nobody may take the update before this time: it is being handled, or it waits for its next attempt.</summary>
    public DateTime? HeldUntil { get; set; }
    public DateTime? CompletedAt { get; set; }

    /// <summary>The wait before the next attempt after <paramref name="attempts"/> failed ones, or null when there is none.</summary>
    public static TimeSpan? RetryAfter(int attempts) =>
        attempts >= MaxAttempts ? null : TimeSpan.FromSeconds(5 * Math.Max(1, attempts));
}
