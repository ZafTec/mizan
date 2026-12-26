namespace Mizan.Contracts.Media;

/// <summary>
/// A one-time address for one photo, and the id that photo has afterwards. The address needs no sign-in, so it is
/// for the app that asked for it and nobody else; the id works only for the person it was made for.
/// </summary>
public sealed record PhotoUploadDto(Guid PhotoId, string UploadUrl, DateTime ExpiresAt, int MaxBytes);

/// <summary>What the address answers once the photo is stored.</summary>
public sealed record PhotoReceivedDto(Guid PhotoId, string ContentType, int Bytes);
