namespace Mizan.Application.Ai;

/// <summary>
/// Which allowance a feature spends from.
///
/// Most things share the caller's personal tier allowance, which is what a
/// daily cap is for. Two do not, and for the same reason: they are work the
/// product wants to happen and would otherwise be paid for out of the user's
/// own budget.
///
/// Onboarding is the sharper case. A single setup turn can make several
/// provider calls as the model records what it is told, so billing it to the
/// free chat allowance means a new user's first act is emptying it - the one
/// surface where the assistant earns its cost, priced so that using it costs
/// you the rest of the day (docs/AI.md).
///
/// Every line still lands in the same ledger and still passes under the same
/// global ceiling. This decides which per-user cap applies, nothing more.
/// </summary>
public enum AiQuotaLine
{
    /// <summary>The caller's tier allowance: chat and suggestions.</summary>
    Personal = 0,

    /// <summary>An admin proving a prompt draft.</summary>
    Eval = 1,

    /// <summary>Setting a new user up.</summary>
    Onboarding = 2,

    /// <summary>
    /// A trainer reading a client. On the trainer's own line, because one coach
    /// with twenty clients must not drain twenty people's allowances and leave
    /// them rate-limited by activity that is not theirs (docs/AI.md#consent).
    /// </summary>
    TrainerClient = 3,

    /// <summary>
    /// Generating a meal plan. A plan is one large structured call the person asked for on
    /// purpose; billing it to chat would mean a Free account could plan or talk on a given day,
    /// not both. Free gets one plan a day (docs/AI.md#metering).
    /// </summary>
    Planning = 4,

    /// <summary>
    /// Photo and text food estimates. Its own line so a Free account can log a few meals by photo
    /// or description without spending its chat, and chat cannot use up the estimates. Free gets
    /// three a day (docs/AI.md#metering).
    /// </summary>
    Estimates = 5,

    /// <summary>
    /// Naming a conversation (docs/AI.md#conversation-names). Mizan does this by itself, so it never
    /// spends the messages the person has left today.
    /// </summary>
    ChatNames = 6,
}

public static class AiQuotaLines
{
    public static AiQuotaLine For(string feature) => feature switch
    {
        AiFeatures.Eval => AiQuotaLine.Eval,
        AiFeatures.Onboarding => AiQuotaLine.Onboarding,
        AiFeatures.TrainerClient => AiQuotaLine.TrainerClient,
        AiFeatures.Planning => AiQuotaLine.Planning,
        AiFeatures.FoodAnalysis => AiQuotaLine.Estimates,
        AiFeatures.ChatName => AiQuotaLine.ChatNames,
        _ => AiQuotaLine.Personal,
    };

    /// <summary>The features that spend from a line, for the usage query to group by.</summary>
    public static bool IsOnLine(string feature, AiQuotaLine line) => For(feature) == line;
}
