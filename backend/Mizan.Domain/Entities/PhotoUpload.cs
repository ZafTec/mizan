namespace Mizan.Domain.Entities;

/// <summary>
/// One photo a connected app may send straight to the API (docs/MCP.md#images). The person's own
/// session asks for it and gets a one-time address; whoever holds the address can put one photo in
/// it before it expires, and only that person can use the photo afterwards. The address's token is
/// kept as a hash only.
/// </summary>
public class PhotoUpload
{
    /// <summary>How long the address accepts the photo.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    /// <summary>How many addresses one person may have waiting at once.</summary>
    public const int MaxWaiting = 10;

    /// <summary>The photoId the person's tools take.</summary>
    public Guid Id { get; set; }

    public Guid UserId { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }

    /// <summary>When the address was spent. A second photo is refused from then on.</summary>
    public DateTime? UploadedAt { get; set; }

    /// <summary>Where the photo is stored; null until it arrived.</summary>
    public string? StorageKey { get; set; }

    public virtual User User { get; set; } = null!;
}
