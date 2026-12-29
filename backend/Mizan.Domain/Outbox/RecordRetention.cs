namespace Mizan.Domain.Outbox;

/// <summary>
/// How long the records that outlive an account are kept. The privacy policy (zaftech.co/privacy) and the page
/// /delete-account promise these periods, so change them together.
/// </summary>
public static class RecordRetention
{
    public const int ContactMonths = 24;
    public const int EmailLogMonths = 12;

    public static DateTime ContactCutoff(DateTime now) => now.AddMonths(-ContactMonths);
    public static DateTime EmailLogCutoff(DateTime now) => now.AddMonths(-EmailLogMonths);
}
