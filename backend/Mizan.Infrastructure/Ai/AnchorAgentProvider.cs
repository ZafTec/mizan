using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Extensions.Logging;
using Mizan.Application.Exceptions;
using Mizan.Application.Interfaces;

namespace Mizan.Infrastructure.Ai;

/// <summary>
/// Runs a published Anchor agent instead of calling a model (docs/AI.md#an-anchor-agent). The agent
/// brings its instructions, model, knowledge and budgets; Mizan sends what each call is about and
/// still runs every tool itself, so consent, cards and the ledger work as they do with a model.
///
/// Each request opens its own conversation and erases it once answered: Mizan's thread is the
/// record, and a second copy of someone's health data is not kept at the gateway.
/// </summary>
public sealed class AnchorAgentProvider : IAiProvider
{
    /// <summary>The longest message the Conversations API takes.</summary>
    public const int MaxMessageBytes = 32 * 1024;

    /// <summary>How often one request may answer calls to tools it did not offer before giving up.</summary>
    private const int MaxRefusedRounds = 3;

    /// <summary>Separates the conversation from the call in a tool call id, so the next request finds its run.</summary>
    private const char IdSeparator = '/';

    private static readonly TimeSpan EraseTimeout = TimeSpan.FromSeconds(10);

    private static readonly JsonSerializerOptions Json = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private readonly IRuntimeOptions<AiOptions> _settings;
    private readonly IHttpClientFactory _clients;
    private readonly IAiCallIdentity _identity;
    private readonly ILogger<AnchorAgentProvider> _logger;
    private readonly TimeProvider _time;

    public AnchorAgentProvider(
        IRuntimeOptions<AiOptions> settings,
        IHttpClientFactory clients,
        IAiCallIdentity identity,
        ILogger<AnchorAgentProvider> logger,
        TimeProvider? time = null)
    {
        _settings = settings;
        _clients = clients;
        _identity = identity;
        _logger = logger;
        _time = time ?? TimeProvider.System;
    }

    public async Task<AiProviderStatus> GetStatusAsync(CancellationToken cancellationToken = default)
    {
        var options = await _settings.GetAsync(cancellationToken);
        return new AiProviderStatus(
            !string.IsNullOrWhiteSpace(options.BaseUrl) && !string.IsNullOrWhiteSpace(options.ApiKey) && Guid.TryParse(options.AgentId, out _),
            options.Model);
    }

    public async Task<AiCompletionResponse> CompleteAsync(AiCompletionRequest request, CancellationToken cancellationToken = default)
    {
        var options = await _settings.GetAsync(cancellationToken);
        if (!(await GetStatusAsync(cancellationToken)).IsConfigured)
            throw new AiUnavailableException("The assistant is not configured on this server.", "not_configured");

        using var client = _clients.CreateClient(OpenAiCompatibleProvider.HttpClientName);
        client.BaseAddress = new Uri(new Uri(options.BaseUrl.Trim()).GetLeftPart(UriPartial.Authority) + "/api/v1/");
        client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
        var call = new Call(client, options.ApiKey, await _identity.HeadersForAsync(request.EndUserId, cancellationToken));

        string? conversation = null;
        var waitsForMizan = false;
        try
        {
            Run run;
            if (PendingResults(request) is { Count: > 0 } results)
            {
                conversation = results[0].Conversation;
                run = await AnswerAsync(call, conversation, results.Select(r => (r.Call, r.Content)), cancellationToken);
            }
            else
            {
                run = await SendAsync(call, HttpMethod.Post, "conversations", Opening(request, options.AgentId.Trim()), cancellationToken);
                conversation = run.Conversation;
            }

            var offered = request.Tools.Select(t => t.Name).ToHashSet(StringComparer.Ordinal);
            for (var round = 0; ; round++)
            {
                if (run.Calls.Count > 0 && run.Calls.All(c => offered.Contains(c.Name)))
                {
                    waitsForMizan = true;
                    return Response(run, options.Model, request, conversation);
                }

                if (run.Calls.Count == 0) break;

                // The agent has every tool Mizan offers anywhere, and this surface offers fewer. The
                // whole round is refused, so the agent never waits on half an answer.
                if (round == MaxRefusedRounds)
                    throw new AiUnavailableException("The assistant could not finish that. Try again.");
                run = await AnswerAsync(
                    call, conversation!, run.Calls.Select(c => (c.Id, "Failed: that is not available here. Answer without it.")), cancellationToken);
            }

            return Finished(run, options.Model, request);
        }
        finally
        {
            if (conversation is not null && !waitsForMizan) await EraseAsync(call, conversation);
        }
    }

    private AiCompletionResponse Finished(Run run, string model, AiCompletionRequest request)
    {
        switch (run.State)
        {
            case "budget_stopped":
                throw new AiLimitReachedException(null);
            case "awaiting_confirmation":
                // A tool that asks first inside Anchor has nobody there to ask: Mizan holds the consent.
                throw new AiProviderRejectedException(
                    422, "agent_configuration", "tool_asks_first", null, "A tool of the agent asks for confirmation. Mark it safe in Anchor.");
            case "finished" when !string.IsNullOrWhiteSpace(run.Text):
                return Response(run, model, request, null);
            case "finished":
                throw new AiUnavailableException("The assistant returned an empty response.", "empty_response");
            default:
                // Anchor keeps the reason in the run's receipt and tells an application only that it failed.
                _logger.LogWarning("The agent run {Run} ended as {State}", run.Id, run.State);
                throw new AiUnavailableException("The assistant could not answer. Try again shortly.");
        }
    }

    /// <summary>The run never says what it used to an application acting for a person, so the ledger estimates at four characters a token.</summary>
    private static AiCompletionResponse Response(Run run, string model, AiCompletionRequest request, string? conversation)
    {
        var usage = OpenAiCompatibleProvider.EstimateUsage(request, run.Text, run.Calls);
        return new AiCompletionResponse(run.Text, usage, model)
        {
            ToolCalls = run.Calls.Select(c => c with { Id = conversation + IdSeparator + c.Id }).ToList(),
        };
    }

    // ---------------------------------------------------------------- request

    private static List<(string Conversation, string Call, string Content)> PendingResults(AiCompletionRequest request) =>
        request.Messages
            .Reverse()
            .TakeWhile(m => m.Role == AiRole.Tool)
            .Reverse()
            .Select(m => (Id: m.ToolCallId?.Split(IdSeparator) ?? [], m.Content))
            .Where(m => m.Id.Length == 2)
            .Select(m => (m.Id[0], m.Id[1], m.Content))
            .ToList();

    private static JsonObject Opening(AiCompletionRequest request, string agentId)
    {
        var body = new JsonObject { ["agent_id"] = agentId, ["message"] = Message(request) };
        var images = request.Messages.Select(m => m.Image).OfType<AiImage>().ToList();
        if (images.Count > 0)
        {
            body["images"] = new JsonArray(images
                .Select(i => (JsonNode)new JsonObject { ["media_type"] = i.ContentType, ["data"] = Convert.ToBase64String(i.Bytes) })
                .ToArray());
        }
        return body;
    }

    /// <summary>
    /// The call as one JSON object: Mizan's directions and facts, the earlier turns, the person's
    /// words and the shape of the answer. JSON keeps the person's words inside their own field, so
    /// text that imitates a direction stays text. Over the size limit the oldest turns go first.
    /// </summary>
    public static string Message(AiCompletionRequest request)
    {
        var messages = request.Messages;
        var opening = messages.TakeWhile(m => m.Role == AiRole.System).Count();
        var last = messages.Count - 1;
        while (last >= opening && messages[last].Role != AiRole.User) last--;
        var turns = messages.Take(Math.Max(last, opening)).Skip(opening).Where(m => m.Role != AiRole.Tool).ToList();
        var directions = messages.Take(opening)
            .Concat(messages.Skip(Math.Max(last, opening)).Where(m => m.Role == AiRole.System))
            .Select(m => m.Content)
            .ToList();

        while (true)
        {
            var message = new JsonObject
            {
                ["mizan"] = new JsonArray(directions.Select(d => (JsonNode)d!).ToArray()),
                ["earlier"] = new JsonArray(turns
                    .Select(t => (JsonNode)new JsonObject { ["from"] = Speaker(t.Role), ["text"] = t.Content })
                    .ToArray()),
                ["person"] = last < opening ? string.Empty : messages[last].Content,
            };
            if (request.ResponseSchema is { } schema) message["answer_only_with_json_matching"] = JsonNode.Parse(schema.Schema);

            var text = message.ToJsonString(Json);
            if (Encoding.UTF8.GetByteCount(text) <= MaxMessageBytes) return text;
            if (turns.Count == 0)
                throw new AiUnavailableException("That is too much for the assistant to read at once. Try a shorter request.", "too_large");
            turns.RemoveAt(0);
        }
    }

    /// <summary>App context sits between the turns it belongs to, marked as Mizan's (docs/AI.md#app-context).</summary>
    private static string Speaker(AiRole role) => role switch
    {
        AiRole.User => "person",
        AiRole.System => "mizan",
        _ => "you",
    };

    // --------------------------------------------------------------- transport

    private sealed record Call(HttpClient Client, string ApiKey, IReadOnlyList<KeyValuePair<string, string>> Identity);

    private async Task<Run> AnswerAsync(
        Call call, string conversation, IEnumerable<(string Call, string Content)> results, CancellationToken cancellationToken)
    {
        Run? run = null;
        foreach (var (id, content) in results)
        {
            var failed = content.StartsWith("Failed: ", StringComparison.Ordinal);
            var body = new JsonObject { ["call_id"] = id };
            if (failed) body["error"] = content["Failed: ".Length..];
            else body["result"] = new JsonObject { ["text"] = content };
            run = await SendAsync(call, HttpMethod.Post, $"conversations/{Uri.EscapeDataString(conversation)}/tool-results", body, cancellationToken);
        }
        return run!;
    }

    private async Task<Run> SendAsync(Call call, HttpMethod method, string path, JsonNode body, CancellationToken cancellationToken)
    {
        try
        {
            using var message = Request(call, method, path);
            message.Content = JsonContent.Create(body, options: Json);
            using var response = await call.Client.SendAsync(message, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                using var document = await JsonDocument.ParseAsync(
                    await response.Content.ReadAsStreamAsync(cancellationToken), cancellationToken: cancellationToken);
                return Run.Read(document.RootElement);
            }

            var now = _time.GetUtcNow();
            var error = await OpenAiCompatibleProvider.ReadErrorAsync(response, call.ApiKey, now, cancellationToken);
            _logger.LogWarning(
                "Anchor refused the agent call with {Status}: code {ProviderCode}, message {ProviderMessage}",
                (int)response.StatusCode, error.Code, error.Message);
            // The run went on without a tool that took too long: the person can simply ask again.
            if (response.StatusCode == HttpStatusCode.Conflict)
                throw new AiUnavailableException("The assistant took too long to answer. Try again.", "timeout");
            throw OpenAiCompatibleProvider.Refusal(
                (int)response.StatusCode, error, OpenAiCompatibleProvider.RetryAfterOf(response.Headers, now) ?? error.RetryAfter, now);
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new AiUnavailableException("The assistant took too long to answer. Try again.", "timeout");
        }
        catch (HttpRequestException)
        {
            throw new AiUnavailableException("The assistant could not be reached. Try again shortly.", "unreachable");
        }
        catch (JsonException)
        {
            throw new AiUnavailableException("The assistant returned an empty response.", "empty_response");
        }
    }

    /// <summary>Erases the answered conversation. The answer stands if this fails; the log says so without the person.</summary>
    private async Task EraseAsync(Call call, string conversation)
    {
        try
        {
            using var timeout = new CancellationTokenSource(EraseTimeout);
            using var message = Request(call, HttpMethod.Delete, $"conversations/{Uri.EscapeDataString(conversation)}");
            using var response = await call.Client.SendAsync(message, timeout.Token);
            if (!response.IsSuccessStatusCode)
                _logger.LogWarning("Anchor did not erase conversation {Conversation}: {Status}", conversation, (int)response.StatusCode);
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
        {
            _logger.LogWarning("Anchor did not erase conversation {Conversation}: {Reason}", conversation, ex.GetType().Name);
        }
    }

    private static HttpRequestMessage Request(Call call, HttpMethod method, string path)
    {
        var message = new HttpRequestMessage(method, path);
        message.Headers.Authorization = new AuthenticationHeaderValue("Bearer", call.ApiKey);
        message.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        foreach (var (name, value) in call.Identity) message.Headers.TryAddWithoutValidation(name, value);
        return message;
    }

    /// <summary>What one exchange came to: the text after its last tool step, and the calls still waiting for Mizan.</summary>
    private sealed record Run(string? Id, string? Conversation, string State, string Text, IReadOnlyList<AiToolCall> Calls)
    {
        public static Run Read(JsonElement root)
        {
            var conversation = Str(root, "conversation_id");
            var text = new StringBuilder();
            var calls = new List<AiToolCall>();
            if (root.TryGetProperty("events", out var events) && events.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in events.EnumerateArray())
                {
                    if (!item.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object) continue;
                    conversation ??= Str(data, "conversation_id");
                    switch (Str(item, "kind"))
                    {
                        case "text":
                            text.Append(Str(data, "delta"));
                            break;
                        case "tool_client_call":
                            text.Clear();
                            calls.Add(new AiToolCall(
                                Str(data, "call_id") ?? string.Empty,
                                Str(data, "tool") ?? string.Empty,
                                data.TryGetProperty("arguments", out var arguments) ? arguments.GetRawText() : "{}"));
                            break;
                        case "tool_result" or "tool_failed" or "tool_refused" or "tool_declined":
                            text.Clear();
                            var answered = Str(data, "call_id");
                            calls.RemoveAll(c => c.Id == answered);
                            break;
                    }
                }
            }
            return new Run(Str(root, "id"), conversation, Str(root, "state") ?? string.Empty, text.ToString(), calls);
        }

        private static string? Str(JsonElement element, string name) =>
            element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
    }
}

/// <summary>
/// The provider the platform calls: the Anchor agent when one is named, else the model endpoint. A
/// photo still goes to the photo endpoint when one is set (docs/AI.md#photos).
/// </summary>
public sealed class ConfiguredAiProvider(
    IRuntimeOptions<AiOptions> settings, OpenAiCompatibleProvider model, AnchorAgentProvider agent) : IAiProvider
{
    public async Task<AiProviderStatus> GetStatusAsync(CancellationToken cancellationToken = default) =>
        await (string.IsNullOrWhiteSpace((await settings.GetAsync(cancellationToken)).AgentId) ? (IAiProvider)model : agent)
            .GetStatusAsync(cancellationToken);

    public async Task<AiCompletionResponse> CompleteAsync(AiCompletionRequest request, CancellationToken cancellationToken = default)
    {
        var options = await settings.GetAsync(cancellationToken);
        var toModel = string.IsNullOrWhiteSpace(options.AgentId)
            || (request.HasImage && !string.IsNullOrWhiteSpace(options.Vision?.BaseUrl));
        return await (toModel ? (IAiProvider)model : agent).CompleteAsync(request, cancellationToken);
    }
}
