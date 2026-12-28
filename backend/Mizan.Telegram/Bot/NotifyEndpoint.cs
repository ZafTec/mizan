using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Mizan.Contracts.Telegram;

namespace Mizan.Telegram.Bot;

/// <summary>
/// <c>POST /internal/notify</c>: the API's outbox asks the bot to send a
/// notification to a linked chat, rendered by <see cref="NotificationCards"/>: a
/// picture with a caption when it has one, falling back to a text message when
/// Telegram cannot take the picture. Internal only: the reverse proxy
/// routes the webhook and the Mini App session here, not this, and the request
/// must carry the shared service key, compared in constant time. The API never
/// holds the bot token, which is why it asks rather than sends.
/// </summary>
public sealed class NotifyEndpoint
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly TelegramClient _telegram;
    private readonly TelegramBotOptions _options;
    private readonly ILogger<NotifyEndpoint> _logger;

    public NotifyEndpoint(TelegramClient telegram, IOptions<TelegramBotOptions> options, ILogger<NotifyEndpoint> logger)
    {
        _telegram = telegram;
        _options = options.Value;
        _logger = logger;
    }

    public async Task HandleAsync(HttpContext context, CancellationToken ct)
    {
        if (!_options.IsConfigured)
        {
            await WriteAsync(context, HttpStatusCode.ServiceUnavailable, new { errorCode = "not_configured", error = "The bot is not configured." }, ct);
            return;
        }

        var provided = Encoding.UTF8.GetBytes(context.Request.Headers["X-Api-Key"].ToString());
        var expected = Encoding.UTF8.GetBytes(_options.ServiceApiKey!);
        if (provided.Length != expected.Length || !CryptographicOperations.FixedTimeEquals(provided, expected))
        {
            await WriteAsync(context, HttpStatusCode.Unauthorized, new { errorCode = "unauthorized", error = "A service key is required." }, ct);
            return;
        }

        TelegramNotifyRequest? body;
        try { body = await context.Request.ReadFromJsonAsync<TelegramNotifyRequest>(Json, ct); }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException) { body = null; }

        if (body is null || body.TelegramUserId <= 0 || string.IsNullOrWhiteSpace(body.Text))
        {
            await WriteAsync(context, HttpStatusCode.BadRequest, new { errorCode = "bad_request", error = "Send { telegramUserId, text }." }, ct);
            return;
        }

        var rendered = NotificationCards.Render(body, _options);
        // A badge goes above its text as a sticker, which keeps its clear background: folding itself when that can be
        // sent, else still. When Telegram takes neither, the badge goes as the text's photo.
        var stickerSent =
            (rendered.VideoStickerUrl is { } folding && await _telegram.TrySendVideoStickerAsync(body.TelegramUserId, folding, ct))
            || (rendered.StickerUrl is { } sticker && await _telegram.TrySendStickerAsync(body.TelegramUserId, sticker, ct));
        if (stickerSent) rendered = NotificationCards.Render(body, _options, asPhoto: false);

        if (rendered.PhotoUrl is { } photo)
        {
            if (await _telegram.TrySendPhotoAsync(body.TelegramUserId, photo, rendered.Html, rendered.Keyboard, ct))
            {
                context.Response.StatusCode = (int)HttpStatusCode.NoContent;
                return;
            }

            // A picture Telegram could not fetch must not cost the person the notification.
            _logger.LogWarning("Telegram did not take a notification's picture; sending it as text");
            rendered = NotificationCards.Render(body, _options, asPhoto: false);
        }

        if (await _telegram.TrySendMessageAsync(body.TelegramUserId, rendered.Html, rendered.Keyboard, ct))
        {
            context.Response.StatusCode = (int)HttpStatusCode.NoContent;
            return;
        }

        _logger.LogWarning("Telegram did not take a notification for a linked chat");
        await WriteAsync(context, HttpStatusCode.BadGateway, new { errorCode = "telegram_unavailable", error = "Telegram did not take the message." }, ct);
    }

    private static Task WriteAsync<T>(HttpContext context, HttpStatusCode status, T body, CancellationToken ct)
    {
        context.Response.StatusCode = (int)status;
        return context.Response.WriteAsJsonAsync(body, Json, ct);
    }
}
