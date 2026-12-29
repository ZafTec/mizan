using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Mizan.Application.Ai;
using Mizan.Application.Interfaces;
using Mizan.Domain.Entities;

namespace Mizan.Application.Common;

/// <summary>The queued removal of uploaded photos, by storage key.</summary>
public sealed record PhotoRemoval(IReadOnlyList<string> Keys);

/// <summary>
/// Removes photos people uploaded, once nothing shows them. The removal is an outbox job saved with the change that
/// dropped the photo. The job asks <see cref="InUseAsync"/> when it runs, so a photo another row still shows stays.
/// </summary>
public sealed class StoredPhotos
{
    /// <summary>The folders people upload to. The others hold material an administrator made for everyone.</summary>
    private static readonly string[] PersonalFolders = ["avatars/", "recipes/", "meals/"];

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly IMizanDbContext _context;
    private readonly IStorageService _storage;
    private readonly IOutbox _outbox;

    public StoredPhotos(IMizanDbContext context, IStorageService storage, IOutbox outbox)
    {
        _context = context;
        _storage = storage;
        _outbox = outbox;
    }

    /// <summary>Stages the removal of the photos at <paramref name="urls"/>, which the caller saves. Other sites' pictures are passed over.</summary>
    public async Task StageRemovalAsync(IEnumerable<string?> urls, CancellationToken cancellationToken)
    {
        var keys = new List<string?>();
        foreach (var url in urls) keys.Add(await _storage.TryGetKeyAsync(url, cancellationToken));
        await StageAsync(keys, cancellationToken);
    }

    /// <summary>Stages the removal of every photo of <paramref name="user"/>, before their rows go.</summary>
    internal async Task StageAccountRemovalAsync(User user, CancellationToken cancellationToken)
    {
        var urls = new List<string?> { user.Image };
        urls.AddRange(await _context.SocialProfiles.Where(p => p.UserId == user.Id).Select(p => p.AvatarUrl).ToListAsync(cancellationToken));
        urls.AddRange(await _context.Recipes.Where(r => r.UserId == user.Id && r.ImageUrl != null).Select(r => r.ImageUrl).ToListAsync(cancellationToken));
        urls.AddRange(await _context.AiChatMessages.Where(m => m.Thread!.UserId == user.Id && m.ImageUrl != null).Select(m => m.ImageUrl).ToListAsync(cancellationToken));

        var keys = await _context.PhotoUploads.Where(p => p.UserId == user.Id && p.StorageKey != null).Select(p => p.StorageKey).ToListAsync(cancellationToken);
        foreach (var url in urls) keys.Add(await _storage.TryGetKeyAsync(url, cancellationToken));

        // An analysis photo is known only by its scheduled removal, which this one replaces.
        var expiries = await _context.OutboxJobs
            .Where(j => j.Type == OutboxJobTypes.AnalysisPhotoExpiry
                && (j.Status == OutboxJobStatus.Pending || j.Status == OutboxJobStatus.Failed || j.Status == OutboxJobStatus.DeadLettered))
            .Select(j => new { j.Id, j.Payload })
            .ToListAsync(cancellationToken);
        var replaced = new List<Guid>();
        foreach (var job in expiries)
        {
            var expiry = JsonSerializer.Deserialize<AnalysisPhotoExpiry>(job.Payload, Json);
            if (expiry?.UserId != user.Id) continue;
            keys.Add(expiry.Key);
            replaced.Add(job.Id);
        }
        _context.OutboxJobs.RemoveRange(await _context.OutboxJobs.Where(j => replaced.Contains(j.Id)).ToListAsync(cancellationToken));

        await StageAsync(keys, cancellationToken);
    }

    /// <summary>True while a person's row, or something an administrator published, shows the photo.</summary>
    public async Task<bool> InUseAsync(string key, CancellationToken cancellationToken) =>
        await _context.Users.AnyAsync(u => u.Image!.Contains(key), cancellationToken)
        || await _context.SocialProfiles.AnyAsync(p => p.AvatarUrl!.Contains(key), cancellationToken)
        || await _context.Recipes.AnyAsync(r => r.ImageUrl!.Contains(key), cancellationToken)
        || await _context.AiChatMessages.AnyAsync(m => m.ImageUrl!.Contains(key), cancellationToken)
        || await _context.Exercises.AnyAsync(e => e.ImageUrl!.Contains(key) || e.VideoUrl!.Contains(key), cancellationToken)
        || await _context.NotificationSchedules.AnyAsync(s => s.Message.ImageUrl!.Contains(key), cancellationToken);

    private async Task StageAsync(IEnumerable<string?> keys, CancellationToken cancellationToken)
    {
        var personal = keys.OfType<string>()
            .Where(k => PersonalFolders.Any(f => k.StartsWith(f, StringComparison.Ordinal)))
            .Distinct()
            .ToList();
        if (personal.Count == 0) return;
        await _outbox.EnqueueAsync(OutboxJobTypes.PhotoRemoval, new PhotoRemoval(personal), cancellationToken: cancellationToken);
    }
}
