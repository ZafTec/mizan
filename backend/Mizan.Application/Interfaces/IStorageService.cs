namespace Mizan.Application.Interfaces;

/// <summary>
/// Where an uploaded file goes. A closed set, because the folder becomes part
/// of the object key and must never come from the caller.
/// </summary>
public enum StorageFolder
{
    Avatars = 0,
    Recipes = 1,

    /// <summary>
    /// Photos sent to the assistant - a plate from the website or from
    /// Telegram. Kept after analysis so the entry it produced can be checked
    /// against the picture; an analysis photo is removed 30 days on, or when
    /// the person deletes it (AnalysisPhotos).
    /// </summary>
    Meals = 2,

    /// <summary>Images and clips that belong to exercises. Curated by an administrator.</summary>
    Exercises = 3,

    /// <summary>3D models (glTF binary) made for the app, such as the rigged exercise figures. Administrator only.</summary>
    Models = 4,

    /// <summary>Achievement badges. Rendered offline, uploaded by an administrator, shown at 28px in the list.</summary>
    Achievements = 5,
}

public record StorageUpload(
    StorageFolder Folder,
    string FileName,
    string ContentType,
    Stream Content,
    long Length);

/// <summary>The stored object. Key is ours; Url is what a browser can fetch.</summary>
public record StoredObject(string Key, string Url);

/// <summary>
/// Object storage behind one interface - docs/ARCHITECTURE.md#storage-caching-and-jobs. The
/// implementation speaks S3, which covers self-hosted MinIO and Cloudflare R2 with nothing but the
/// Storage runtime settings between them. Without an endpoint every upload is refused.
/// </summary>
public interface IStorageService
{
    Task<StoredObject> UploadAsync(StorageUpload upload, CancellationToken cancellationToken = default);

    /// <summary>Idempotent: deleting an absent key is not an error.</summary>
    Task DeleteAsync(string key, CancellationToken cancellationToken = default);

    /// <summary>The object's bytes, or null when there is nothing under that key. For small files (photos), read whole.</summary>
    Task<byte[]?> ReadAsync(string key, CancellationToken cancellationToken = default);

    /// <summary>
    /// A fetchable URL for a key. Permanent when a public base URL is
    /// configured, otherwise a time-limited presigned link.
    /// </summary>
    Task<string> GetUrlAsync(string key, CancellationToken cancellationToken = default);

    /// <summary>
    /// The key a stored URL refers to, or null when the URL is not ours -
    /// an OAuth avatar on googleusercontent, say. Deleting needs this.
    /// </summary>
    Task<string?> TryGetKeyAsync(string? url, CancellationToken cancellationToken = default);
}
