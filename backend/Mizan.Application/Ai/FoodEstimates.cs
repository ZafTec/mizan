using MediatR;
using Mizan.Application.Exceptions;
using Mizan.Application.Features;
using Mizan.Application.Interfaces;
using Mizan.Application.Media;
using Mizan.Application.Services;
using Mizan.Contracts.Nutrition;
using Mizan.Domain.Features;
using Mizan.Domain.Media;

namespace Mizan.Application.Ai;

/// <summary>
/// An estimate's input the API refuses with 400 and its own <see cref="ErrorCode"/>
/// (no_image, image_too_large, unsupported_image, no_description, description_too_long).
/// </summary>
public sealed class FoodEstimateInputException(string errorCode, string message) : DomainValidationException(message)
{
    public string ErrorCode { get; } = errorCode;
}

/// <summary>
/// What is in a photo of a meal, and its macros, for the person to confirm: nothing is logged.
/// It spends the estimates allowance, three a day on Free (docs/AI.md#metering). The photo comes as its bytes, as a public https
/// address the API downloads, or as the photoId of one the person uploaded (<see cref="StartPhotoUploadCommand"/>). It is kept for 30 days after the analysis
/// (docs/AI.md#logging-a-meal-from-words-or-a-photo).
/// </summary>
[RequiresFeature(FeatureFlags.AiAssistant)]
public sealed record EstimateFoodFromPhotoCommand(byte[]? Image = null, string? ImageUrl = null, Guid? PhotoId = null)
    : IRequest<FoodAnalysisResult>, IRedactedAudit
{
    public object AuditDetails => new { Source = PhotoId is not null ? "photo" : Image is null ? "url" : "upload", Bytes = Image?.Length };
}

/// <summary>The same estimate from a sentence: "two eggs, toast and a coffee". It spends the estimates allowance; nothing is logged.</summary>
[RequiresFeature(FeatureFlags.AiAssistant)]
public sealed record EstimateFoodFromTextCommand(string? Description) : IRequest<FoodAnalysisResult>
{
    public const int MaxDescriptionLength = 600;
}

public sealed class EstimateFoodHandlers :
    IRequestHandler<EstimateFoodFromPhotoCommand, FoodAnalysisResult>,
    IRequestHandler<EstimateFoodFromTextCommand, FoodAnalysisResult>
{
    private const string Unsupported = "Image must be JPEG, PNG or WebP";

    private readonly ICurrentUserService _currentUser;
    private readonly INutritionAiService _ai;
    private readonly IRemoteImageFetcher _images;
    private readonly AnalysisPhotos _photos;
    private readonly UploadedPhotos _uploads;
    private readonly FoodAnalysisCatalogue _catalogue;

    public EstimateFoodHandlers(
        ICurrentUserService currentUser,
        INutritionAiService ai,
        IRemoteImageFetcher images,
        AnalysisPhotos photos,
        UploadedPhotos uploads,
        FoodAnalysisCatalogue catalogue)
    {
        _currentUser = currentUser;
        _ai = ai;
        _images = images;
        _photos = photos;
        _uploads = uploads;
        _catalogue = catalogue;
    }

    public async Task<FoodAnalysisResult> Handle(EstimateFoodFromPhotoCommand request, CancellationToken cancellationToken)
    {
        var userId = CurrentUser();

        var hasUrl = !string.IsNullOrWhiteSpace(request.ImageUrl);
        if ((hasUrl ? 1 : 0) + (request.Image is null ? 0 : 1) + (request.PhotoId is null ? 0 : 1) > 1)
            throw new FoodEstimateInputException("no_image", "Give the photo one way only: as a photoId, as an address or as its bytes.");

        byte[] bytes;
        string? contentType;
        string? storedUrl = null;
        if (request.PhotoId is { } photoId)
        {
            // It was stored when it arrived, with its removal scheduled, so it is not stored again below.
            var photo = await _uploads.ReadAsync(userId, photoId, cancellationToken);
            bytes = photo.Bytes;
            contentType = photo.ContentType;
            storedUrl = photo.Url;
        }
        else if (hasUrl)
        {
            var image = await _images.FetchAsync(request.ImageUrl!.Trim(), cancellationToken);
            bytes = image.Bytes;
            contentType = image.ContentType;
        }
        else
        {
            bytes = request.Image ?? [];
            if (bytes.Length == 0) throw new FoodEstimateInputException("no_image", "No image provided");
            if (bytes.Length > PhotoLimits.MaxBytes)
                throw new FoodEstimateInputException("image_too_large", PhotoLimits.Problem);

            // The bytes decide, not a declared content type (docs/ARCHITECTURE.md#storage-caching-and-jobs).
            contentType = ImageFormat.Detect(bytes.AsSpan(0, Math.Min(ImageFormat.HeaderBytes, bytes.Length)));
        }

        if (contentType is null or "image/gif") throw new FoodEstimateInputException("unsupported_image", Unsupported);

        var result = await _catalogue.MatchAsync(userId, await _ai.AnalyzeFoodImageAsync(userId, bytes, contentType, cancellationToken), cancellationToken);

        // Stored after the analysis, not before: a photo the model could not read is not worth
        // keeping, and this way a storage outage costs the picture rather than the whole request.
        return result with
        {
            ImageUrl = storedUrl ?? await _photos.StoreAsync(userId, bytes, contentType, ImageFormat.Extension(contentType), cancellationToken),
        };
    }

    public async Task<FoodAnalysisResult> Handle(EstimateFoodFromTextCommand request, CancellationToken cancellationToken)
    {
        var description = request.Description?.Trim() ?? string.Empty;
        if (description.Length == 0) throw new FoodEstimateInputException("no_description", "Describe what you ate.");
        if (description.Length > EstimateFoodFromTextCommand.MaxDescriptionLength)
            throw new FoodEstimateInputException("description_too_long",
                $"Keep the description to {EstimateFoodFromTextCommand.MaxDescriptionLength} characters or fewer.");

        var userId = CurrentUser();
        return await _catalogue.MatchAsync(userId, await _ai.AnalyzeFoodTextAsync(userId, description, cancellationToken), cancellationToken);
    }

    private Guid CurrentUser() => _currentUser.UserId ?? throw new UnauthorizedAccessException();
}
