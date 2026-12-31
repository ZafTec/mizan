namespace Mizan.Domain;

/// <summary>What a set was for. Only the sets that <see cref="Counts"/> accepts make volume, records and set totals.</summary>
public static class SetKind
{
    public const string Working = "Working";
    public const string WarmUp = "WarmUp";
    /// <summary>Done at once after the set before it, with less weight.</summary>
    public const string Drop = "Drop";
    /// <summary>Taken until no further repetition was possible.</summary>
    public const string Failure = "Failure";

    public static readonly IReadOnlyList<string> All = [Working, WarmUp, Drop, Failure];

    /// <summary>Queries spell the same rule out, because the database cannot call this.</summary>
    public static bool Counts(bool completed, string kind) => completed && kind != WarmUp;

    /// <summary>Whether a set is one of those a template plans: warm-ups and drops come on top of them.</summary>
    public static bool IsPlanned(string kind) => kind is Working or Failure;
}

/// <summary>How hard a set was: 10 is all the person had, 8 leaves about two repetitions.</summary>
public static class Effort
{
    public const decimal Least = 1;
    public const decimal Most = 10;

    public static bool IsValid(decimal rpe) => rpe is >= Least and <= Most && rpe * 2 % 1 == 0;
}
