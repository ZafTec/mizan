using Mizan.Domain.Ai;

namespace Mizan.Application.Interfaces;

/// <summary>
/// The one access check handlers call before they act on a record (#211). It answers for the person
/// behind the request: owner, administrator, household member through the connection's grant, and
/// coach with what the client shares. Each <c>Ensure</c> throws <see cref="Exceptions.ForbiddenAccessException"/>
/// with the reason given, so a refusal reads the same on every surface.
/// </summary>
public interface IResourceAccess
{
    /// <summary>The person behind the request. Throws when nobody is signed in.</summary>
    Guid UserId { get; }

    /// <summary>Whether the request acts with the administrator role.</summary>
    bool IsAdmin { get; }

    /// <summary>Whether the request acts with <paramref name="role"/>, among the roles the account holds.</summary>
    bool HasRole(string role);

    /// <summary>Whether the person owns a record with this owner.</summary>
    bool Owns(Guid? ownerId);

    /// <summary>Refuses unless the person owns the record.</summary>
    void EnsureOwner(Guid? ownerId, string refusal);

    /// <summary>Refuses unless the person owns the record or acts as an administrator.</summary>
    void EnsureOwnerOrAdmin(Guid? ownerId, string refusal);

    /// <summary>Refuses unless the request acts with <paramref name="role"/>.</summary>
    void EnsureRole(string role, string refusal);

    /// <summary>Refuses a household the person is not in, or that the connection's grant leaves out. Null passes.</summary>
    Task EnsureHouseholdAsync(Guid? householdId, string refusal, CancellationToken cancellationToken);

    /// <summary>Refuses a record the person may not use: not theirs, or in a household out of reach.</summary>
    Task EnsureRecordAsync(Guid ownerId, Guid? householdId, string refusal, CancellationToken cancellationToken);

    /// <summary>
    /// Refuses a coach reading a client's area unless the client shares it, and, for a connected app or
    /// the gateway, also allowed AI to read it (docs/AI.md#consent).
    /// </summary>
    Task EnsureCoachReadsAsync(Guid trainerId, Guid clientId, DataAxis axis, string notShared, CancellationToken cancellationToken);
}
