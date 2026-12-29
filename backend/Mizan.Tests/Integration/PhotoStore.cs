using Mizan.Application.Interfaces;

namespace Mizan.Tests.Integration;

/// <summary>A photo store in memory. <see cref="Down"/> makes uploads fail.</summary>
internal sealed class PhotoStore : IStorageService
{
    public const string Base = "https://files.test/";

    public System.Collections.Concurrent.ConcurrentDictionary<string, byte[]> Files { get; } = new();

    public bool Down { get; set; }

    public async Task<StoredObject> UploadAsync(StorageUpload upload, CancellationToken cancellationToken = default)
    {
        if (Down) throw new InvalidOperationException("The store is down.");
        using var buffer = new MemoryStream();
        await upload.Content.CopyToAsync(buffer, cancellationToken);
        var key = $"{upload.Folder.ToString().ToLowerInvariant()}/{Guid.NewGuid():N}.jpg";
        Files[key] = buffer.ToArray();
        return new StoredObject(key, Base + key);
    }

    public Task DeleteAsync(string key, CancellationToken cancellationToken = default)
    {
        Files.TryRemove(key, out _);
        return Task.CompletedTask;
    }

    public Task<byte[]?> ReadAsync(string key, CancellationToken cancellationToken = default) =>
        Task.FromResult(Files.TryGetValue(key, out var bytes) ? bytes : null);

    public Task<string> GetUrlAsync(string key, CancellationToken cancellationToken = default) => Task.FromResult(Base + key);

    public Task<string?> TryGetKeyAsync(string? url, CancellationToken cancellationToken = default) =>
        Task.FromResult(url is not null && url.StartsWith(Base, StringComparison.Ordinal) ? url[Base.Length..] : null);
}
