using MediatR;
using Microsoft.EntityFrameworkCore;
using Mizan.Application.Ai;
using Mizan.Application.Exceptions;
using Mizan.Application.Interfaces;
using Mizan.Contracts.Media;
using Mizan.Domain.Entities;
using Mizan.Domain.Identity;
using Mizan.Domain.Media;

namespace Mizan.Application.Media;

/// <summary>
/// Gives the signed-in person a one-time address for one photo (docs/MCP.md#images), so a connected app sends the file
/// itself and its model never writes the bytes out.
/// </summary>
public sealed record StartPhotoUploadCommand : IRequest<PhotoUploadDto>;

/// <summary>
/// The photo arriving at its address. The token in the address is the only proof the sender has, so everything about it is
/// checked before a byte of the body is read, and a wrong, spent or expired one is answered the same way.
/// </summary>
public sealed record ReceivePhotoUploadCommand(string Token, Stream Content, long? DeclaredLength = null) : IRequest<PhotoReceivedDto>, IRedactedAudit
{
    public object AuditDetails => new { Source = "photo_upload" };
}

/// <summary>A photo the person uploaded, read back.</summary>
public sealed record UploadedPhoto(byte[] Bytes, string ContentType, string Url);

/// <summary>Reads an uploaded photo by its photoId, for the person who asked for its address only.</summary>
public sealed class UploadedPhotos
{
    private readonly IMizanDbContext _context;
    private readonly IStorageService _storage;

    public UploadedPhotos(IMizanDbContext context, IStorageService storage)
    {
        _context = context;
        _storage = storage;
    }

    public async Task<UploadedPhoto> ReadAsync(Guid userId, Guid photoId, CancellationToken cancellationToken)
    {
        // Another person's id reads the same as one that does not exist.
        var upload = await _context.PhotoUploads.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == photoId && p.UserId == userId, cancellationToken)
            ?? throw Missing();
        if (upload.StorageKey is null)
            throw new DomainValidationException("No photo has arrived for that photoId. Send the file to its upload address first, or ask for a new address when it has expired.");

        // Gone once the person deleted it or its 30 days are up.
        var bytes = await _storage.ReadAsync(upload.StorageKey, cancellationToken) ?? throw Missing();
        var contentType = ImageFormat.Detect(bytes.AsSpan(0, Math.Min(ImageFormat.HeaderBytes, bytes.Length))) ?? throw Missing();
        return new UploadedPhoto(bytes, contentType, await _storage.GetUrlAsync(upload.StorageKey, cancellationToken));
    }

    private static EntityNotFoundException Missing() => new("That photo was not found. Ask for a new upload address and send it again.");
}

public sealed class PhotoUploadHandlers :
    IRequestHandler<StartPhotoUploadCommand, PhotoUploadDto>,
    IRequestHandler<ReceivePhotoUploadCommand, PhotoReceivedDto>
{
    private readonly IMizanDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly AnalysisPhotos _photos;
    private readonly IAppUrls _urls;

    public PhotoUploadHandlers(IMizanDbContext context, ICurrentUserService currentUser, AnalysisPhotos photos, IAppUrls urls)
    {
        _context = context;
        _currentUser = currentUser;
        _photos = photos;
        _urls = urls;
    }

    public async Task<PhotoUploadDto> Handle(StartPhotoUploadCommand request, CancellationToken cancellationToken)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException();
        var now = DateTime.UtcNow;

        // The person's own leftovers go here: an address nobody used, and a photo whose 30 days are over.
        var photosEnd = now.AddDays(-AnalysisPhotos.RetentionDays);
        await _context.PhotoUploads
            .Where(p => p.UserId == userId && ((p.UploadedAt == null && p.ExpiresAt < now) || p.CreatedAt < photosEnd))
            .ExecuteDeleteAsync(cancellationToken);

        var waiting = await _context.PhotoUploads.Where(p => p.UserId == userId && p.UploadedAt == null)
            .Select(p => (DateTime?)p.ExpiresAt).OrderBy(e => e).ToListAsync(cancellationToken);
        if (waiting.Count >= PhotoUpload.MaxWaiting)
            throw new RateLimitedException(
                $"{waiting.Count} upload addresses are still waiting for a photo. Use one of those, or ask again in a few minutes.", waiting[0]!.Value - now);

        var token = SecureToken.Generate();
        var upload = new PhotoUpload
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            TokenHash = SecureToken.Hash(token),
            CreatedAt = now,
            ExpiresAt = now + PhotoUpload.Lifetime,
        };
        _context.PhotoUploads.Add(upload);
        await _context.SaveChangesAsync(cancellationToken);
        return new PhotoUploadDto(upload.Id, _urls.PhotoUpload(token), upload.ExpiresAt, PhotoLimits.MaxBytes);
    }

    public async Task<PhotoReceivedDto> Handle(ReceivePhotoUploadCommand request, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var hash = SecureToken.Hash(request.Token);
        var upload = await _context.PhotoUploads.FirstOrDefaultAsync(p => p.TokenHash == hash, cancellationToken);
        if (upload is null || upload.UploadedAt is not null || upload.ExpiresAt <= now) throw NotOpen();

        if (request.DeclaredLength > PhotoLimits.MaxBytes) throw new DomainValidationException(PhotoLimits.Problem);

        // A file that is refused leaves the address open, so the right one can still be sent.
        var bytes = await ReadAsync(request.Content, cancellationToken);
        if (bytes.Length == 0) throw new DomainValidationException("No photo was sent. Send the file's bytes as the body of the request.");
        var contentType = ImageFormat.Detect(bytes.AsSpan(0, Math.Min(ImageFormat.HeaderBytes, bytes.Length)))
            ?? throw new DomainValidationException("That is not a JPEG, PNG, WebP or GIF image. Send the original file's bytes as the body of the request, not as a form or base64.");

        // One photo only, also when two requests arrive together.
        var claimed = await _context.PhotoUploads.Where(p => p.Id == upload.Id && p.UploadedAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(p => p.UploadedAt, now), cancellationToken);
        if (claimed == 0) throw NotOpen();

        try
        {
            var stored = await _photos.KeepAsync(upload.UserId, bytes, contentType, ImageFormat.Extension(contentType), "meal", cancellationToken);
            upload.UploadedAt = now;
            upload.StorageKey = stored.Key;
            await _context.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            // Not kept, so the address is open again for another try.
            await _context.PhotoUploads.Where(p => p.Id == upload.Id && p.StorageKey == null)
                .ExecuteUpdateAsync(set => set.SetProperty(p => p.UploadedAt, (DateTime?)null), CancellationToken.None);
            throw;
        }

        return new PhotoReceivedDto(upload.Id, contentType, bytes.Length);
    }

    /// <summary>The body, stopped at the limit whatever length the sender claimed.</summary>
    private static async Task<byte[]> ReadAsync(Stream content, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await content.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > PhotoLimits.MaxBytes) throw new DomainValidationException(PhotoLimits.Problem);
            buffer.Write(chunk, 0, read);
        }
        return buffer.ToArray();
    }

    private static EntityNotFoundException NotOpen() =>
        new("This upload address is not valid, was already used or has expired. Ask for a new one.");
}
