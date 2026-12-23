namespace Mizan.Application.Interfaces;

/// <summary>The prices worker as the API sees it: ready, unreachable or not_configured, with a sentence that says what to do.</summary>
public sealed record PricesWorkerStatus(string State, string Detail, IReadOnlyList<string> Scrapers)
{
    public const string Ready = "ready";
    public const string Unreachable = "unreachable";
    public const string NotConfigured = "not_configured";
}

/// <summary>
/// The prices worker's <c>POST /run/{sourceId}</c>, for the administrator's
/// Run now action. The worker answers at once; the run's result reaches the
/// API later as an ordinary run record.
/// </summary>
public interface IPricesWorkerClient
{
    /// <summary>False when <c>Prices:WorkerUrl</c> is not set.</summary>
    bool IsConfigured { get; }

    /// <summary>Whether the worker answers and which scrapers it has. Never throws for a worker that is down.</summary>
    Task<PricesWorkerStatus> StatusAsync(CancellationToken cancellationToken);

    /// <summary>Asks the worker to run the source now and returns the status it reported, for example <c>started</c>.</summary>
    Task<string> RunAsync(Guid sourceId, CancellationToken cancellationToken);
}
