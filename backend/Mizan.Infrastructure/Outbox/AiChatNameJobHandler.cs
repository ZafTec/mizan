using System.Text.Json;
using Mizan.Application.Ai;
using Mizan.Application.Interfaces;
using Mizan.Domain.Entities;

namespace Mizan.Infrastructure.Outbox;

/// <summary>Names one conversation after its first answer. The rules live in <see cref="AiChatNaming"/>.</summary>
public sealed class AiChatNameJobHandler : IOutboxHandler
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly AiChatNaming _naming;

    public AiChatNameJobHandler(AiChatNaming naming) => _naming = naming;

    public string Type => OutboxJobTypes.AiChatName;

    public int Concurrency => 4;

    public async Task HandleAsync(string payload, CancellationToken cancellationToken)
    {
        AiChatNameJob job;
        try { job = JsonSerializer.Deserialize<AiChatNameJob>(payload, Json) ?? throw new OutboxPermanentException("The queued conversation name was empty."); }
        catch (JsonException ex) { throw new OutboxPermanentException("The queued conversation name could not be read.", ex); }

        await _naming.NameAsync(job, cancellationToken);
    }
}
