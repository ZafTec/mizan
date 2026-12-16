namespace Mizan.Application.Auth;

/// <summary>What every authenticated surface needs to know about the caller.</summary>
public record AuthUserDto(
    Guid Id,
    string Email,
    string? Name,
    string? Image,
    string Role,
    bool EmailVerified,
    string ThemePreference,
    bool CompactMode,
    bool ReduceAnimations,
    bool HasPassword,
    /// <summary>
    /// Null until the user has told us. Every screen that shows a day boundary
    /// needs it, so it rides the session rather than costing a request.
    /// </summary>
    string? TimeZoneId,
    /// <summary>Set when an administrator is viewing the site as this user. The app shows a banner and an exit.</summary>
    ImpersonationDto? Impersonation = null,
    /// <summary>Every role the account holds, highest first (#211). <c>Role</c> is the highest.</summary>
    IReadOnlyList<string>? Roles = null);

public record ImpersonationDto(Guid ImpersonatorId, string? ImpersonatorName, DateTime ExpiresAt);

public record SessionSummaryDto(
    Guid Id,
    DateTime CreatedAt,
    DateTime LastSeenAt,
    DateTime ExpiresAt,
    string? IpAddress,
    string? UserAgent,
    bool IsCurrent);
