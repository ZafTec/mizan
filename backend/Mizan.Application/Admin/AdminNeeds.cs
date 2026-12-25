using System.Globalization;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Mizan.Application.Exceptions;
using Mizan.Application.Interfaces;
using Mizan.Application.Prices;
using Mizan.Contracts.Admin;
using Mizan.Contracts.Prices;
using Mizan.Domain.Entities;
using Mizan.Domain.Pricing;

namespace Mizan.Application.Admin;

/// <summary>
/// GET /api/admin/needs: what waits for an administrator, each with the page and the action that fixes it (#334).
/// The console's front page and a connected app read the same list. What is broken comes first, then what
/// waits, then what is not set up.
/// </summary>
public record GetAdminNeedsQuery : IRequest<AdminNeedsDto>;

public class GetAdminNeedsQueryHandler : IRequestHandler<GetAdminNeedsQuery, AdminNeedsDto>
{
    private const string Broken = "broken";
    private const string Waiting = "waiting";
    private const string Setup = "setup";

    private readonly IMizanDbContext _context;
    private readonly IMediator _mediator;

    public GetAdminNeedsQueryHandler(IMizanDbContext context, IMediator mediator)
    {
        _context = context;
        _mediator = mediator;
    }

    public async Task<AdminNeedsDto> Handle(GetAdminNeedsQuery request, CancellationToken cancellationToken)
    {
        var needs = new List<AdminNeedDto>();
        needs.AddRange(await QueuesAsync(cancellationToken));
        needs.AddRange(await PricesAsync(cancellationToken));
        needs.AddRange(await ServicesAsync(cancellationToken));
        var dismissed = await _context.AdminNeedDismissals.AsNoTracking()
            .ToDictionaryAsync(d => d.NeedKey, d => d.FailedAt, cancellationToken);
        needs.RemoveAll(n => n.FailedAt is { } failed && dismissed.TryGetValue(n.Key, out var seen) && failed <= seen);
        var order = new[] { Broken, Waiting, Setup };
        return new AdminNeedsDto(
            needs.OrderBy(n => Array.IndexOf(order, n.Level)).ThenBy(n => n.Since ?? DateTime.MaxValue).ToList(), DateTime.UtcNow);
    }

    private async Task<List<AdminNeedDto>> QueuesAsync(CancellationToken ct)
    {
        var needs = new List<AdminNeedDto>();
        var waiting = (await _mediator.Send(new GetAdminOverviewQuery(), ct)).Attention;
        var deadJob = waiting.DeadJobs == 0 ? null : await _context.OutboxJobs.AsNoTracking()
            .Where(j => j.Status == OutboxJobStatus.DeadLettered)
            .OrderByDescending(j => j.CompletedAt ?? j.CreatedAt)
            .Select(j => new { At = j.CompletedAt ?? j.CreatedAt, j.LastError })
            .FirstOrDefaultAsync(ct);
        if (waiting.DeadJobs > 0)
            needs.Add(new AdminNeedDto
            {
                Key = "jobs",
                Area = "system",
                Level = Broken,
                Count = waiting.DeadJobs,
                Since = waiting.OldestDeadJobAt,
                Title = "Background jobs gave up",
                Detail = "They used every attempt. Retry or delete each." + Latest(deadJob?.LastError),
                FailedAt = deadJob?.At,
                Link = "/admin/jobs?status=DeadLettered",
                LinkText = "Retry jobs",
                Action = Act("admin_list_jobs", ("status", "DeadLettered")),
            });
        var dayAgo = DateTime.UtcNow.AddDays(-1);
        var failedMail = waiting.FailedEmails == 0 ? null : await _context.EmailMessages.AsNoTracking()
            .Where(m => m.Status == EmailMessageStatus.Failed && m.CreatedAt >= dayAgo)
            .OrderByDescending(m => m.CreatedAt)
            .Select(m => new { At = m.CreatedAt, m.LastError })
            .FirstOrDefaultAsync(ct);
        if (waiting.FailedEmails > 0)
            needs.Add(new AdminNeedDto
            {
                Key = "mail",
                Area = "system",
                Level = Broken,
                Count = waiting.FailedEmails,
                Title = "Emails did not send",
                Detail = "In the last 24 hours." + Latest(failedMail?.LastError),
                FailedAt = failedMail?.At,
                Link = "/admin/mail?status=Failed",
                LinkText = "Retry emails",
                Action = Act("admin_list_mail", ("status", "Failed")),
            });
        if (waiting.NewContactMessages > 0)
            needs.Add(new AdminNeedDto
            {
                Key = "contact",
                Area = "people",
                Level = Waiting,
                Count = waiting.NewContactMessages,
                Since = waiting.OldestContactMessageAt,
                Title = "Contact messages to answer",
                Detail = "People wrote and nobody has answered yet.",
                Link = "/admin/contact?status=New",
                LinkText = "Answer",
                Action = Act("admin_list_contact", ("status", "New")),
            });
        if (waiting.OpenContentReports > 0)
            needs.Add(new AdminNeedDto
            {
                Key = "content_reports",
                Area = "people",
                Level = Waiting,
                Count = waiting.OpenContentReports,
                Title = "Reported posts and comments",
                Detail = "Hide each one or dismiss the report.",
                Link = "/admin/moderation",
                LinkText = "Review reports",
                Action = Act("admin_list_content_reports"),
            });
        if (waiting.OpenPriceReports > 0)
            needs.Add(new AdminNeedDto
            {
                Key = "price_reports",
                Area = "food",
                Level = Waiting,
                Count = waiting.OpenPriceReports,
                Title = "Price reports to review",
                Detail = "People say a price is wrong. Accepting one makes it the price.",
                Link = "/admin/prices?view=reports",
                LinkText = "Review reports",
                Action = Act("admin_list_price_reports"),
            });
        return needs;
    }

    private async Task<List<AdminNeedDto>> PricesAsync(CancellationToken ct)
    {
        var needs = new List<AdminNeedDto>();
        var overview = await _mediator.Send(new GetPriceOverviewQuery(), ct);
        var scrapers = await _context.PriceSources.AsNoTracking()
            .Where(s => s.Kind == PriceSourceKind.Scraper && s.Enabled && s.Region.Enabled)
            .OrderBy(s => s.Name)
            .ToListAsync(ct);

        foreach (var source in scrapers.Where(s => s.LastStatus == PriceRunStatus.Failed))
            needs.Add(new AdminNeedDto
            {
                Key = $"price_run:{source.Id}",
                Area = "food",
                Level = Broken,
                Since = source.LastRunAt,
                Title = $"{source.Name} did not run",
                Detail = PriceRunSummary.Of(source)!,
                FailedAt = source.LastRunAt,
                SourceId = source.Id,
                RobotsBlocked = !source.IgnoreRobots && source.LastError?.Contains("robots.txt forbids", StringComparison.Ordinal) == true,
                Link = "/admin/prices?view=sources",
                LinkText = "See the source",
                Action = Act("admin_run_price_source", ("id", source.Id.ToString())),
            });
        foreach (var source in scrapers.Where(s => s.LastStatus == PriceRunStatus.Succeeded && s.LastStored == 0))
            needs.Add(new AdminNeedDto
            {
                Key = $"price_empty:{source.Id}",
                Area = "food",
                Level = Broken,
                Since = source.LastRunAt,
                Title = $"{source.Name} saved no price",
                Detail = PriceRunSummary.Of(source)!,
                FailedAt = source.LastRunAt,
                SourceId = source.Id,
                Link = source.LastObservations > 0 ? "/admin/prices?view=match" : "/admin/prices?view=sources",
                LinkText = source.LastObservations > 0 ? "Match products" : "Check the source",
                Action = source.LastObservations > 0 ? Act("admin_accept_clear_price_matches") : Act("admin_run_price_source", ("id", source.Id.ToString())),
            });
        if (scrapers.Count > 0 && overview.Worker != PricesWorkerStatus.Ready)
            needs.Add(new AdminNeedDto
            {
                Key = "prices_worker",
                Area = "food",
                Level = overview.Worker == PricesWorkerStatus.Unreachable ? Broken : Setup,
                Title = "No price source can run",
                Detail = overview.WorkerDetail,
                Link = "/admin/prices?view=sources",
                LinkText = "See the sources",
            });
        if (overview.WaitingProducts > 0)
            needs.Add(new AdminNeedDto
            {
                Key = "price_products",
                Area = "food",
                Level = Waiting,
                Count = overview.WaitingProducts,
                Title = "Products to match",
                Detail = "Shops sell them and Mizan is not sure which food each is. Accepting one saves its price.",
                Link = "/admin/prices?view=match",
                LinkText = "Match products",
                Action = Act("admin_list_price_review_queue"),
            });
        var regions = overview.Regions.Where(r => r.Enabled).ToList();
        var bare = regions.Where(r => r.PricedFoods == 0).ToList();
        if (regions.Count > 0 && bare.Count == regions.Count)
            needs.Add(PricesNotSetUp("prices_setup", "Prices are not set up", "/admin/prices"));
        else
            needs.AddRange(bare.Where(r => r.People > 0).Select(r =>
                PricesNotSetUp($"prices_setup:{r.Code}", $"Prices are not set up in {r.Name}", $"/admin/prices?region={r.Code}")));
        foreach (var region in regions.Where(r => r.People > 0 && r.Unpriced > 0 && r.PricedFoods > 0))
            needs.Add(new AdminNeedDto
            {
                Key = $"unpriced:{region.Code}",
                Area = "food",
                Level = Waiting,
                Count = region.Unpriced,
                Title = $"Foods without a price in {region.Name}",
                Detail = string.Create(CultureInfo.InvariantCulture, $"Plans and lists there use {region.FoodsInUse} foods. Their cost leaves these out."),
                Link = $"/admin/prices?region={region.Code}",
                LinkText = "Add prices",
                Action = Act("admin_list_unpriced_foods", ("regionCode", region.Code)),
            });
        return needs;
    }

    /// <summary>No food has a price there at all (#138), so every plan and list is without a cost.</summary>
    private static AdminNeedDto PricesNotSetUp(string key, string title, string link) => new()
    {
        Key = key,
        Area = "food",
        Level = Setup,
        Title = title,
        Detail = "Plans and shopping lists there have no cost. Import the starter foods, add the staple prices, then add a price source.",
        Link = link,
        LinkText = "Set up prices",
    };

    /// <summary>The parts of the system that are down, slow or not set up. Jobs, email failures and price runs have their own rows above.</summary>
    private async Task<List<AdminNeedDto>> ServicesAsync(CancellationToken ct)
    {
        var needs = new List<AdminNeedDto>();
        var health = await _mediator.Send(new GetSystemHealthQuery(), ct);
        foreach (var check in health.Checks)
        {
            if (check.Status == "ok" || check.Name == "prices" || !Services.TryGetValue(check.Name, out var service)) continue;
            if (check.Status == "degraded" && check.Name is "outbox" or "email") continue;
            var unset = check.Status == "notConfigured";
            needs.Add(new AdminNeedDto
            {
                Key = $"service:{check.Name}",
                Area = "system",
                Level = unset ? Setup : Broken,
                Title = unset ? $"{service.Name} is not set up" : check.Status == "down" ? $"{service.Name} is down" : $"{service.Name} needs a look",
                Detail = unset ? service.Without : check.Detail,
                Link = service.Link,
                LinkText = service.LinkText,
                Action = service.Test is { } test ? Act(test) : null,
            });
        }
        return needs;
    }

    private sealed record Service(string Name, string Without, string Link, string LinkText, string? Test = null);

    private static readonly Dictionary<string, Service> Services = new(StringComparer.Ordinal)
    {
        ["database"] = new("The database", "Nothing works without it.", "/admin/settings", "Settings"),
        ["redis"] = new("Redis", "Rate limits and the cache are kept in each process.", "/admin/settings", "Settings"),
        ["outbox"] = new("Background work", "Email and reminders wait.", "/admin/jobs", "See jobs"),
        ["email"] = new("Email", "Nobody can confirm an address or reset a password.", "/admin/settings#email", "Set up email", "admin_test_smtp"),
        ["ai"] = new("The AI provider", "The assistant and plan drafts are off. Everything else works.", "/admin/settings#ai-provider", "Set up the provider"),
        ["telegram"] = new("The Telegram bot", "People cannot use Mizan from Telegram.", "/admin/settings#telegram", "Set up the bot"),
        ["push"] = new("Push", "Reminders arrive only in the app and by email.", "/admin/settings#push", "Set up push"),
        ["storage"] = new("File storage", "Nobody can upload a photo.", "/admin/settings#storage", "Set up storage"),
    };

    private static string Latest(string? error) =>
        string.IsNullOrWhiteSpace(error) ? string.Empty : $" The latest said: {(error.Length <= 200 ? error : error[..200] + "…")}";

    private static AdminNeedActionDto Act(string id, params (string Name, string Value)[] arguments) =>
        new(id, arguments.ToDictionary(a => a.Name, a => a.Value));
}

/// <summary>Sets a failure aside until it happens again. Only a failure with a time of its own can be.</summary>
public record DismissAdminNeedCommand(string NeedKey) : IRequest, IRedactedAudit
{
    /// <summary>The key names a row of the admin list; it is not a credential.</summary>
    object IRedactedAudit.AuditDetails => new { NeedKey };
}

public class DismissAdminNeedCommandValidator : AbstractValidator<DismissAdminNeedCommand>
{
    public DismissAdminNeedCommandValidator() => RuleFor(x => x.NeedKey).NotEmpty().MaximumLength(200);
}

public class DismissAdminNeedCommandHandler : IRequestHandler<DismissAdminNeedCommand>
{
    private readonly IMizanDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly IMediator _mediator;

    public DismissAdminNeedCommandHandler(IMizanDbContext context, ICurrentUserService currentUser, IMediator mediator)
    {
        _context = context;
        _currentUser = currentUser;
        _mediator = mediator;
    }

    public async Task Handle(DismissAdminNeedCommand request, CancellationToken cancellationToken)
    {
        if (!_currentUser.IsInRole("admin")) throw new ForbiddenAccessException("Only an administrator can dismiss a failure.");
        var need = (await _mediator.Send(new GetAdminNeedsQuery(), cancellationToken)).Items.FirstOrDefault(n => n.Key == request.NeedKey)
            ?? throw new EntityNotFoundException("AdminNeed", request.NeedKey);
        if (need.FailedAt is not { } failedAt)
            throw new DomainValidationException("Only a failure can be dismissed. This one stays until it is fixed.");

        var row = await _context.AdminNeedDismissals.FirstOrDefaultAsync(d => d.NeedKey == need.Key, cancellationToken);
        if (row is null) _context.AdminNeedDismissals.Add(row = new AdminNeedDismissal { NeedKey = need.Key });
        row.FailedAt = failedAt;
        row.DismissedByUserId = _currentUser.UserId ?? throw new UnauthorizedAccessException("User must be authenticated");
        row.DismissedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);
    }
}
