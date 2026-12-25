namespace Mizan.Domain.Media;

/// <summary>
/// The largest photo Mizan takes, the same on every surface: an upload, an address it downloads, a meal photo from the web, a
/// connected app or Telegram (#203). An upload that is kept is also held to the <c>Storage.MaxUploadBytes</c> setting.
/// </summary>
public static class PhotoLimits
{
    public const int Megabytes = 8;
    public const int MaxBytes = Megabytes * 1024 * 1024;

    /// <summary>A request that carries one photo as a form file: the photo and the form around it.</summary>
    public const int MaxRequestBytes = MaxBytes + 1024 * 1024;

    public static readonly string Problem = $"A photo can be {Megabytes} MB at most.";
}
