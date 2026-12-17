using Mizan.Domain;

namespace Mizan.Application.Interfaces;

/// <summary>
/// Turns the key a page address carries into a record's id (#279). Pages name records by slug; an id still
/// works, so an old link opens the same record and the page can move to its slug address. Finding the id grants
/// nothing: the query that loads the record checks who may see it, as it does for an id.
/// </summary>
public interface IRecordKeys
{
    /// <summary>The id for <paramref name="key"/>, an id or a slug. Throws <c>EntityNotFoundException</c> for an unknown slug.</summary>
    Task<Guid> IdAsync<T>(string key, CancellationToken cancellationToken = default) where T : class, ISlugged;

    /// <summary>The id for <paramref name="key"/>, or null when no record has that slug.</summary>
    Task<Guid?> FindIdAsync<T>(string key, CancellationToken cancellationToken = default) where T : class, ISlugged;
}
