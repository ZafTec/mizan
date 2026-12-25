using System.Collections.Concurrent;
using System.Text.Json;
using Mizan.Contracts.Telegram;
using Mizan.Telegram.Backend;

namespace Mizan.Telegram.Bot;

/// <summary>Tells the worker that an update waits, so it does not have to ask the API all the time.</summary>
public sealed class UpdateSignal
{
    private readonly SemaphoreSlim _waiting = new(0, 1);

    public void Set()
    {
        try { _waiting.Release(); }
        catch (SemaphoreFullException) { /* Already set; the worker takes everything that waits. */ }
    }

    public Task<bool> WaitAsync(TimeSpan atMost, CancellationToken ct) => _waiting.WaitAsync(atMost, ct);
}

/// <summary>
/// Handles the webhook updates the API keeps (docs/TELEGRAM.md#webhook-updates). The endpoint stores an update and
/// answers Telegram; this takes them one at a time for each chat, so a restart, a crash or a failure does not lose
/// a message and two quick messages are answered in order.
/// </summary>
public sealed class UpdateQueueWorker : BackgroundService
{
    /// <summary>Chats handled at the same time. An AI turn takes a while and must not hold up the others.</summary>
    private const int Parallel = 8;

    /// <summary>How often it looks without a signal: a retry whose signal was lost still runs.</summary>
    private static readonly TimeSpan LookEvery = TimeSpan.FromSeconds(30);

    private readonly IServiceScopeFactory _scopes;
    private readonly UpdateSignal _signal;
    private readonly BotSettings _settings;
    private readonly ILogger<UpdateQueueWorker> _logger;
    private readonly ConcurrentDictionary<long, Task> _running = new();

    public UpdateQueueWorker(IServiceScopeFactory scopes, UpdateSignal signal, BotSettings settings, ILogger<UpdateQueueWorker> logger)
    {
        _scopes = scopes;
        _signal = signal;
        _settings = settings;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var released = false;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (_settings.Current is { IsConfigured: true, UseWebhook: true })
                {
                    if (!released)
                    {
                        // What the last process held when it stopped would otherwise wait out its hold.
                        await using var scope = _scopes.CreateAsyncScope();
                        await scope.ServiceProvider.GetRequiredService<MizanApiClient>().ReleaseUpdatesAsync(stoppingToken);
                        released = true;
                    }
                    await TakeAllAsync(stoppingToken);
                }
                await _signal.WaitAsync(LookEvery, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogWarning("Reading the waiting updates failed: {Error}", ex.Message);
                try { await Task.Delay(TimeSpan.FromSeconds(5), stoppingToken); }
                catch (OperationCanceledException) { break; }
            }
        }

        // The turns under way finish while the host stops; what does not is handled after the restart.
        await Task.WhenAll(_running.Values);
    }

    /// <summary>Starts every update that can run now. Public so a test can drive it.</summary>
    public async Task TakeAllAsync(CancellationToken ct)
    {
        while (_running.Count < Parallel)
        {
            await using var scope = _scopes.CreateAsyncScope();
            if (await scope.ServiceProvider.GetRequiredService<MizanApiClient>().ClaimUpdateAsync(ct) is not { } claimed) return;

            var started = new TaskCompletionSource();
            _running[claimed.UpdateId] = RunAsync(claimed, started.Task);
            started.SetResult();
        }
    }

    /// <summary>Waits for the updates under way. For tests.</summary>
    public Task IdleAsync() => Task.WhenAll(_running.Values);

    private async Task RunAsync(ClaimedTelegramUpdate claimed, Task started)
    {
        await started.ConfigureAwait(ConfigureAwaitOptions.ForceYielding);
        var succeeded = false;
        try
        {
            await using var scope = _scopes.CreateAsyncScope();
            var handler = scope.ServiceProvider.GetRequiredService<UpdateHandler>();
            var update = JsonSerializer.Deserialize<Update>(claimed.Payload) ?? new Update();
            succeeded = claimed.GaveUp
                ? await handler.ApologiseAsync(update, CancellationToken.None)
                : await handler.TryHandleAsync(update, claimed.LastAttempt, CancellationToken.None);
            await scope.ServiceProvider.GetRequiredService<MizanApiClient>()
                .FinishUpdateAsync(claimed.UpdateId, succeeded, CancellationToken.None);
        }
        catch (Exception ex)
        {
            // The API still holds the update and gives it out again when the hold ends.
            _logger.LogError("Update {UpdateId} could not be finished: {Error}", claimed.UpdateId, ex.Message);
        }
        finally
        {
            _running.TryRemove(claimed.UpdateId, out _);
            _signal.Set();
        }

        if (!succeeded && !claimed.LastAttempt) _ = LookAgainAsync();
    }

    /// <summary>The API holds a failed update for a few seconds; this looks again once they are over.</summary>
    private async Task LookAgainAsync()
    {
        await Task.Delay(TimeSpan.FromSeconds(11));
        _signal.Set();
    }
}
