using Mizan.Application.Exceptions;
using Mizan.Application.Interfaces;
using Mizan.Application.Queries;
using Mizan.Domain.Ai;
using Mizan.Domain.Users;

namespace Mizan.Application.Services;

/// <inheritdoc cref="IResourceAccess"/>
public sealed class ResourceAccess : IResourceAccess
{
    private readonly ICurrentUserService _currentUser;
    private readonly IHouseholdAccess _households;
    private readonly IDataAccessPolicy _dataAccess;

    public ResourceAccess(ICurrentUserService currentUser, IHouseholdAccess households, IDataAccessPolicy dataAccess)
    {
        _currentUser = currentUser;
        _households = households;
        _dataAccess = dataAccess;
    }

    public Guid UserId => _currentUser.UserId ?? throw new UnauthorizedAccessException("Sign in first.");

    public bool IsAdmin => HasRole(AccountRoles.Admin);

    public bool HasRole(string role) => _currentUser.IsInRole(role);

    public bool Owns(Guid? ownerId) => ownerId is { } owner && _currentUser.UserId == owner;

    public void EnsureOwner(Guid? ownerId, string refusal)
    {
        if (!Owns(ownerId)) throw new ForbiddenAccessException(refusal);
    }

    public void EnsureOwnerOrAdmin(Guid? ownerId, string refusal)
    {
        if (!IsAdmin && !Owns(ownerId)) throw new ForbiddenAccessException(refusal);
    }

    public void EnsureRole(string role, string refusal)
    {
        if (!HasRole(role)) throw new ForbiddenAccessException(refusal);
    }

    public async Task EnsureHouseholdAsync(Guid? householdId, string refusal, CancellationToken cancellationToken)
    {
        if (householdId is { } id && !await _households.CanAccessAsync(id, cancellationToken))
            throw new ForbiddenAccessException(refusal);
    }

    public async Task EnsureRecordAsync(Guid ownerId, Guid? householdId, string refusal, CancellationToken cancellationToken)
    {
        if (!await _households.CanAccessRecordAsync(ownerId, householdId, cancellationToken))
            throw new ForbiddenAccessException(refusal);
    }

    public Task EnsureCoachReadsAsync(Guid trainerId, Guid clientId, DataAxis axis, string notShared, CancellationToken cancellationToken) =>
        ClientReadAccess.EnsureAsync(_dataAccess, _currentUser, trainerId, clientId, axis, notShared, cancellationToken);
}
