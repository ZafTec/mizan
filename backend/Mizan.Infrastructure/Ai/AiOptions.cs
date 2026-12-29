using Mizan.Application.Ai;
using Mizan.Domain.Usage;

namespace Mizan.Infrastructure.Ai;

/// <summary>
/// The AI provider and its limits, bound from <c>Ai</c>. Most of it can be overridden in the admin
/// area; read it through <c>IRuntimeOptions&lt;AiOptions&gt;</c> (docs/ADMIN.md#runtime-settings).
/// </summary>
public class AiOptions
{
    public const string SectionName = "Ai";

    /// <summary>OpenAI-compatible endpoint, e.g. https://api.example/v1. Empty disables the assistant.</summary>
    public string BaseUrl { get; set; } = string.Empty;

    public string ApiKey { get; set; } = string.Empty;
    public string Model { get; set; } = "gpt-5.6-luna";
    /// <summary>
    /// The Anchor agent that answers instead of <see cref="Model"/>. The endpoint is then Anchor's
    /// address and the key an Anchor application key (docs/AI.md#an-anchor-agent). Empty calls the model.
    /// </summary>
    public string AgentId { get; set; } = string.Empty;

    public int MaxOutputTokens { get; set; } = 1024;
    public int TimeoutSeconds { get; set; } = 60;

    /// <summary>
    /// Reasoning-tier deployments (o1/o3-class, some GPT-5-reasoning
    /// deployments) fix temperature at 1 and reject any other value outright.
    /// Set to false for those; every call site keeps asking for its own
    /// temperature; the provider just stops forwarding it.
    /// </summary>
    public bool SupportsTemperature { get; set; } = true;

    /// <summary>
    /// Optional provider reasoning effort. GPT-5.6 tool calls on Chat Completions
    /// require "none"; leave unset for providers that do not accept this field.
    /// </summary>
    public string? ReasoningEffort { get; set; }

    /// <summary>
    /// Where a request with a photo goes, when it is not <see cref="BaseUrl"/>: a gateway may not
    /// accept images (docs/AI.md#photos). Each empty field falls back to the one above.
    /// </summary>
    public AiVisionOptions Vision { get; set; } = new();

    /// <summary>How long the current conversation may be quiet before a chat app starts a new one (docs/AI.md#app-context).</summary>
    public int ConversationGapHours { get; set; } = 3;

    /// <summary>Per-day allowances by tier. Free gets enough to see the value.</summary>
    public AiTierLimits Free { get; set; } = new() { DailyRequests = 5, DailyTokens = 20_000 };

    public AiTierLimits Pro { get; set; } = new() { DailyRequests = 200, DailyTokens = 500_000 };

    /// <summary>
    /// The eval budget line. An admin proving a draft is not doing it on their
    /// personal allowance, but it is still a line inside the global ceiling -
    /// a runaway suite stops in the same place a runaway user does.
    /// </summary>
    public AiTierLimits Eval { get; set; } = new() { DailyRequests = 400, DailyTokens = 400_000 };

    /// <summary>
    /// Setting a new user up. One turn can be several provider calls, so this
    /// is generous by design: onboarding is the surface the assistant justifies
    /// itself on, and it must not be the surface that exhausts a free
    /// allowance before the user has seen anything.
    /// </summary>
    public AiTierLimits Onboarding { get; set; } = new() { DailyRequests = 60, DailyTokens = 60_000 };

    /// <summary>
    /// A coach reading their clients. Sized for a roster rather than one
    /// person's day, and billed to the coach so no client is rate-limited by
    /// work they did not do.
    /// </summary>
    public AiTierLimits Trainer { get; set; } = new() { DailyRequests = 300, DailyTokens = 600_000 };

    /// <summary>
    /// Generating a meal plan, by tier. One request is one draft for one budget ceiling. Its own
    /// line, so a plan does not spend the day's chat and a day of chat does not block the plan.
    /// </summary>
    public AiTierLimits PlanningFree { get; set; } = new() { DailyRequests = 1, DailyTokens = 30_000 };

    public AiTierLimits PlanningPro { get; set; } = new() { DailyRequests = 20, DailyTokens = 400_000 };

    /// <summary>
    /// Photo and text food estimates, by tier. Free gets enough to log a couple of meals a day;
    /// a photo reserves more tokens than a sentence, so the token cap leaves room for three photos.
    /// </summary>
    public AiTierLimits EstimatesFree { get; set; } = new() { DailyRequests = 3, DailyTokens = 30_000 };

    public AiTierLimits EstimatesPro { get; set; } = new() { DailyRequests = 100, DailyTokens = 400_000 };

    /// <summary>Naming conversations after their first answer. Mizan starts these calls, so they are not the person's to run out of.</summary>
    public AiTierLimits ChatNames { get; set; } = new() { DailyRequests = 50, DailyTokens = 50_000 };

    /// <summary>
    /// The circuit breaker on the whole provider bill. Not optional: a loop or
    /// an abusive account stops here rather than at the invoice.
    /// </summary>
    public long GlobalDailyTokens { get; set; } = 5_000_000;

    public long GlobalDailyCostMicros { get; set; } = 20_000_000;

    /// <summary>Provider pricing, in millionths of a currency unit per million tokens.</summary>
    public long PromptCostPerMillionMicros { get; set; } = 150_000;

    public long CompletionCostPerMillionMicros { get; set; } = 600_000;

    /// <summary>
    /// The tier allowance for a line, before any administrator override
    /// (IUsageLimits composes those on top). The tiers set no cost caps.
    /// </summary>
    /// <summary>The tier allowance for a line, before any override; <c>AiTierDefaults</c> reads it per call.</summary>
    public UsageLimitValues For(AiQuotaLine line, bool isPro)
    {
        var tier = line switch
        {
            AiQuotaLine.Eval => Eval,
            AiQuotaLine.Onboarding => Onboarding,
            AiQuotaLine.TrainerClient => Trainer,
            AiQuotaLine.Planning => isPro ? PlanningPro : PlanningFree,
            AiQuotaLine.Estimates => isPro ? EstimatesPro : EstimatesFree,
            AiQuotaLine.ChatNames => ChatNames,
            _ => isPro ? Pro : Free,
        };
        return new UsageLimitValues(tier.DailyRequests, tier.DailyTokens, null, null);
    }
}

public class AiTierLimits
{
    public int DailyRequests { get; set; }
    public int DailyTokens { get; set; }
}

/// <summary>The endpoint for requests that carry a photo. Empty fields use the main provider's.</summary>
public class AiVisionOptions
{
    public string BaseUrl { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;
    public string Model { get; set; } = string.Empty;
}
