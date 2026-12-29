using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Mizan.Domain.Outbox;
using Mizan.Infrastructure.Data;

namespace Mizan.Infrastructure.Outbox;

/// <summary>
/// Once a day, deletes contact messages and email log rows older than <see cref="RecordRetention"/> allows.
/// Off with the dispatcher (<c>Outbox:Enabled=false</c>), which is how tests drive it.
/// </summary>
public sealed class RecordRetentionService : BackgroundService
{
    public static readonly TimeSpan Interval = TimeSpan.FromHours(24);

    private readonly IServiceScopeFactory _scopes;
    private readonly bool _enabled;
    private readonly ILogger<RecordRetentionService> _logger;

    public RecordRetentionService(IServiceScopeFactory scopes, IConfiguration configuration, ILogger<RecordRetentionService> logger)
    {
        _scopes = scopes;
        _enabled = OutboxOptions.IsEnabled(configuration);
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_enabled) return;

        await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);
        using var timer = new PeriodicTimer(Interval);
        do
        {
            try
            {
                await RunOnceAsync(DateTime.UtcNow, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception ex)
            {
                // The next pass deletes whatever this one left.
                _logger.LogError(ex, "Deleting records past their retention failed");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    /// <summary>One pass. Public so a test can drive it without a timer.</summary>
    public async Task<(int Contact, int Emails)> RunOnceAsync(DateTime now, CancellationToken cancellationToken)
    {
        using var scope = _scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<MizanDbContext>();
        var contactCutoff = RecordRetention.ContactCutoff(now);
        var emailCutoff = RecordRetention.EmailLogCutoff(now);

        var contact = await db.ContactSubmissions.Where(c => c.CreatedAt < contactCutoff).ExecuteDeleteAsync(cancellationToken);
        var emails = await db.EmailMessages.Where(m => m.CreatedAt < emailCutoff).ExecuteDeleteAsync(cancellationToken);
        if (contact + emails > 0)
            _logger.LogInformation("Deleted {Contact} contact messages and {Emails} email log rows past retention", contact, emails);
        return (contact, emails);
    }
}
