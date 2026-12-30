using System.Text.Json;
using Mizan.Application.Common;
using Mizan.Application.Interfaces;
using Mizan.Domain.Entities;

namespace Mizan.Infrastructure.Outbox;

/// <summary>Deletes photos their owner dropped or left behind, except one something still shows (<see cref="StoredPhotos"/>).</summary>
public sealed class PhotoRemovalJobHandler : IOutboxHandler
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly IStorageService _storage;
    private readonly StoredPhotos _photos;

    public PhotoRemovalJobHandler(IStorageService storage, StoredPhotos photos)
    {
        _storage = storage;
        _photos = photos;
    }

    public string Type => OutboxJobTypes.PhotoRemoval;

    public int Concurrency => 2;

    public async Task HandleAsync(string payload, CancellationToken cancellationToken)
    {
        PhotoRemoval job;
        try { job = JsonSerializer.Deserialize<PhotoRemoval>(payload, Json) ?? throw new OutboxPermanentException("The queued photo removal was empty."); }
        catch (JsonException ex) { throw new OutboxPermanentException("The queued photo removal could not be read.", ex); }

        var left = 0;
        foreach (var key in job.Keys)
        {
            if (await _photos.InUseAsync(key, cancellationToken)) continue;
            await _storage.DeleteAsync(key, cancellationToken);
            // The store logs a refused delete and carries on; here the photo has to be gone.
            if (await _storage.ReadAsync(key, cancellationToken) is not null) left++;
        }

        if (left > 0) throw new InvalidOperationException($"{left} of {job.Keys.Count} photos are still stored.");
    }
}
