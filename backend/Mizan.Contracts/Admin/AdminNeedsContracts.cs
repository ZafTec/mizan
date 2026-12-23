namespace Mizan.Contracts.Admin;

/// <summary>
/// The fix a connected app can run for a need: an admin action by id with the arguments it takes. Null when only a
/// person can fix it, for example a setting that holds a secret.
/// </summary>
public record AdminNeedActionDto(string Id, IReadOnlyDictionary<string, string> Arguments);

/// <summary>
/// One thing that waits for an administrator. <c>Area</c> is people, food, money or system. <c>Level</c> is broken
/// (something failed), waiting (someone or something waits) or setup (a part is not set up). <c>Link</c> is the page that
/// fixes it and <c>LinkText</c> names the act.
/// </summary>
public record AdminNeedDto
{
    /// <summary>Stable for the same need, for example price_run:{sourceId}.</summary>
    public string Key { get; init; } = string.Empty;
    public string Area { get; init; } = "system";
    public string Level { get; init; } = "waiting";
    public string Title { get; init; } = string.Empty;
    public string Detail { get; init; } = string.Empty;

    /// <summary>How many wait, when it is more than one thing.</summary>
    public int? Count { get; init; }

    /// <summary>When the oldest began to wait, when that is known.</summary>
    public DateTime? Since { get; init; }
    public string Link { get; init; } = string.Empty;
    public string LinkText { get; init; } = string.Empty;
    public AdminNeedActionDto? Action { get; init; }

    /// <summary>When the failure happened. Set only for a failure that can be dismissed until it happens again.</summary>
    public DateTime? FailedAt { get; init; }

    /// <summary>The price source that failed, when the need is about one.</summary>
    public Guid? SourceId { get; init; }

    /// <summary>The source failed because robots.txt forbids it, which an administrator may override.</summary>
    public bool RobotsBlocked { get; init; }
}

/// <summary>Body of POST /api/admin/needs/dismiss.</summary>
public record DismissAdminNeedRequest(string NeedKey);

/// <summary>GET /api/admin/needs: everything that waits for an administrator, what is broken first.</summary>
public record AdminNeedsDto(IReadOnlyList<AdminNeedDto> Items, DateTime MeasuredAt);
