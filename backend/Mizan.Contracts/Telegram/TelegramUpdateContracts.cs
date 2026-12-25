namespace Mizan.Contracts.Telegram;

/// <summary>Body of POST /api/Telegram/updates: one webhook update, stored before the bot answers Telegram.</summary>
/// <param name="Payload">The update as Telegram sent it.</param>
public sealed record StoreTelegramUpdateRequest(long UpdateId, long ChatId, string Payload);

/// <summary>What POST /api/Telegram/updates/claim answers: the next update to handle, held for this caller.</summary>
/// <param name="LastAttempt">No attempt follows this one, so a failure is told to the person.</param>
/// <param name="GaveUp">Every attempt ended with the bot stopping. The update is not handled again, only answered.</param>
public sealed record ClaimedTelegramUpdate(long UpdateId, long ChatId, string Payload, bool LastAttempt, bool GaveUp);

/// <summary>Body of POST /api/Telegram/updates/{updateId}/finish.</summary>
public sealed record FinishTelegramUpdateRequest(bool Succeeded);
