using MediatR;
using Mizan.Application.Exceptions;
using Mizan.Application.Interfaces;
using Mizan.Application.Media;
using Mizan.Contracts.Media;
using Mizan.Domain.Media;

namespace Mizan.Application.Commands;

/// <summary>
/// Stores an image, given as its bytes, as a public https address the API downloads, or as the photoId of a photo
/// the person sent to its one-time address (<see cref="StartPhotoUploadCommand"/>), and returns its key and address (docs/ARCHITECTURE.md#storage-caching-and-jobs). The bytes decide the type.
/// Exercise media and achievement badges are for administrators; models have their own door.
/// </summary>
public sealed record UploadImageCommand(StorageFolder Folder, string? FileName = null, byte[]? Bytes = null, string? ImageUrl = null, Guid? PhotoId = null)
    : IRequest<UploadedImageResult>, IRedactedAudit
{
    public object AuditDetails => new { Folder, Source = PhotoId is not null ? "photo" : Bytes is null ? "url" : "upload", Size = Bytes?.Length };
}

public sealed class UploadImageCommandHandler : IRequestHandler<UploadImageCommand, UploadedImageResult>
{
    private readonly IStorageService _storage;
    private readonly IRemoteImageFetcher _images;
    private readonly UploadedPhotos _uploads;
    private readonly ICurrentUserService _currentUser;

    public UploadImageCommandHandler(IStorageService storage, IRemoteImageFetcher images, UploadedPhotos uploads, ICurrentUserService currentUser)
    {
        _uploads = uploads;
        _storage = storage;
        _images = images;
        _currentUser = currentUser;
    }

    public async Task<UploadedImageResult> Handle(UploadImageCommand request, CancellationToken cancellationToken)
    {
        var hasUrl = !string.IsNullOrWhiteSpace(request.ImageUrl);
        if (!hasUrl && request.PhotoId is null && (request.Bytes is null || request.Bytes.Length == 0))
        {
            throw new DomainValidationException("No file was uploaded.");
        }

        if ((hasUrl ? 1 : 0) + (request.Bytes is null ? 0 : 1) + (request.PhotoId is null ? 0 : 1) > 1)
        {
            throw new DomainValidationException("Give the image one way only: as a photoId, as an address or as its bytes.");
        }

        var curated = request.Folder is StorageFolder.Exercises or StorageFolder.Achievements;
        if (request.Folder == StorageFolder.Models || (curated && !_currentUser.IsInRole("admin")))
        {
            throw new DomainValidationException("That folder is not open to uploads.");
        }

        byte[] bytes;
        string contentType;
        string fileName;
        if (request.PhotoId is { } photoId)
        {
            var photo = await _uploads.ReadAsync(_currentUser.UserId ?? throw new UnauthorizedAccessException(), photoId, cancellationToken);
            bytes = photo.Bytes;
            contentType = photo.ContentType;
            fileName = $"upload{ImageFormat.Extension(photo.ContentType)}";
        }
        else if (hasUrl)
        {
            var image = await _images.FetchAsync(request.ImageUrl!.Trim(), cancellationToken);
            bytes = image.Bytes;
            contentType = image.ContentType;
            fileName = $"upload{ImageFormat.Extension(image.ContentType)}";
        }
        else
        {
            bytes = request.Bytes!;
            if (bytes.Length > PhotoLimits.MaxBytes) throw new DomainValidationException(PhotoLimits.Problem);
            contentType = ImageFormat.Detect(bytes.AsSpan(0, Math.Min(ImageFormat.HeaderBytes, bytes.Length)))
                ?? throw new DomainValidationException("That file is not a JPEG, PNG, WebP or GIF image.");
            fileName = string.IsNullOrWhiteSpace(request.FileName) ? $"upload{ImageFormat.Extension(contentType)}" : request.FileName;
        }

        await using var content = new MemoryStream(bytes);
        var stored = await _storage.UploadAsync(new StorageUpload(request.Folder, fileName, contentType, content, bytes.Length), cancellationToken);
        return new UploadedImageResult(stored.Key, stored.Url);
    }
}
