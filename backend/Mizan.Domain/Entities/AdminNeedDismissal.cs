namespace Mizan.Domain.Entities;

/// <summary>
/// A failure an administrator has seen and set aside. It stays hidden on /admin until the same thing fails again,
/// which gives it a later <c>FailedAt</c>.
/// </summary>
public class AdminNeedDismissal
{
    /// <summary>The need's key, for example price_run:{sourceId}.</summary>
    public string NeedKey { get; set; } = string.Empty;

    /// <summary>When the dismissed failure happened.</summary>
    public DateTime FailedAt { get; set; }
    public Guid DismissedByUserId { get; set; }
    public DateTime DismissedAt { get; set; }
}
