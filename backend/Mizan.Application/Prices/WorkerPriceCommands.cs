using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Mizan.Application.Exceptions;
using Mizan.Application.Interfaces;
using Mizan.Contracts.Prices;
using Mizan.Domain.Entities;
using Mizan.Domain.Pricing;

namespace Mizan.Application.Prices;

/// <summary>GET /api/internal/prices/sources: the enabled sources, as the prices worker reads them.</summary>
public record GetWorkerPriceSourcesQuery : IRequest<List<PriceSourceDto>>;

public class GetWorkerPriceSourcesQueryHandler : IRequestHandler<GetWorkerPriceSourcesQuery, List<PriceSourceDto>>
{
    private readonly IMizanDbContext _context;

    public GetWorkerPriceSourcesQueryHandler(IMizanDbContext context) => _context = context;

    public async Task<List<PriceSourceDto>> Handle(GetWorkerPriceSourcesQuery request, CancellationToken cancellationToken)
    {
        var rows = await _context.PriceSources.AsNoTracking()
            .Where(s => s.Enabled && s.Region.Enabled)
            .OrderBy(s => s.Name)
            .Select(s => new { s.Id, s.Name, s.Kind, s.Url, s.ScraperKey, s.RegionCode, s.Region.Currency, s.Schedule, s.LastRunAt, s.IgnoreRobots })
            .ToListAsync(cancellationToken);
        return rows
            .Select(s => new PriceSourceDto(s.Id, s.Name, s.Kind.ToString(), s.Url, s.ScraperKey, s.RegionCode, s.Currency, s.Schedule, s.LastRunAt, s.IgnoreRobots))
            .ToList();
    }
}

/// <summary>
/// POST /api/internal/prices/observations. Each observation is matched to its
/// source's alias by product key, else by product name. A product that is plainly one food is matched by
/// itself (<see cref="PriceMatcher"/>). A matched product with a known quantity stores an Observed price; an
/// ignored one is skipped; any other product waits in the review queue.
/// </summary>
public record RecordPriceObservationsCommand(Guid SourceId, IReadOnlyList<PriceObservation> Observations)
    : IRequest<PriceObservationReceipt>, IRedactedAudit
{
    /// <summary>A batch is up to a hundred rows of shop data; the log keeps how many, not what.</summary>
    object IRedactedAudit.AuditDetails => new { SourceId, Count = Observations?.Count ?? 0 };
}

public class RecordPriceObservationsCommandValidator : AbstractValidator<RecordPriceObservationsCommand>
{
    public const int MaxBatch = 100;

    public RecordPriceObservationsCommandValidator()
    {
        RuleFor(x => x.SourceId).NotEmpty();
        RuleFor(x => x.Observations).NotNull();
        RuleFor(x => x.Observations.Count).LessThanOrEqualTo(MaxBatch).When(x => x.Observations is not null)
            .WithMessage($"Send at most {MaxBatch} observations per batch.");
        RuleForEach(x => x.Observations).ChildRules(o =>
        {
            o.RuleFor(x => x.ProductName).NotEmpty().MaximumLength(255);
            o.RuleFor(x => x.ProductKey).MaximumLength(512);
            o.RuleFor(x => x.Price).GreaterThanOrEqualTo(0);
            o.RuleFor(x => x.Currency).NotEmpty().MaximumLength(3);
            o.RuleFor(x => x.Url).MaximumLength(1024);
        });
    }
}

public class RecordPriceObservationsCommandHandler : IRequestHandler<RecordPriceObservationsCommand, PriceObservationReceipt>
{
    private readonly IMizanDbContext _context;
    private readonly PriceMatcher _matcher;
    private readonly IServiceSettings _settings;
    private readonly HybridCache _cache;

    public RecordPriceObservationsCommandHandler(IMizanDbContext context, PriceMatcher matcher, IServiceSettings settings, HybridCache cache)
    {
        _context = context;
        _matcher = matcher;
        _settings = settings;
        _cache = cache;
    }

    public async Task<PriceObservationReceipt> Handle(RecordPriceObservationsCommand request, CancellationToken cancellationToken)
    {
        var source = await _context.PriceSources.Include(s => s.Region)
            .FirstOrDefaultAsync(s => s.Id == request.SourceId, cancellationToken)
            ?? throw new EntityNotFoundException("PriceSource", request.SourceId);

        var names = request.Observations.Select(o => o.ProductName.Trim()).Distinct().ToList();
        var keys = request.Observations.Where(o => !string.IsNullOrWhiteSpace(o.ProductKey)).Select(o => o.ProductKey!.Trim()).Distinct().ToList();
        var aliases = await _context.PriceSourceAliases
            .Where(a => a.SourceId == source.Id && (names.Contains(a.ProductName) || (a.ProductKey != null && keys.Contains(a.ProductKey))))
            .ToListAsync(cancellationToken);

        var now = DateTime.UtcNow;
        var seen = new List<PriceSourceAlias>();
        foreach (var observation in request.Observations)
        {
            var name = observation.ProductName.Trim();
            var key = string.IsNullOrWhiteSpace(observation.ProductKey) ? null : observation.ProductKey.Trim();
            var alias = (key is null ? null : aliases.FirstOrDefault(a => a.ProductKey == key))
                ?? aliases.FirstOrDefault(a => a.ProductName == name);

            if (alias is null)
            {
                alias = new PriceSourceAlias
                {
                    Id = Guid.NewGuid(),
                    SourceId = source.Id,
                    Source = source,
                    ProductName = name,
                    ProductKey = key,
                    CreatedAt = now,
                };
                _context.PriceSourceAliases.Add(alias);
                aliases.Add(alias);
            }

            alias.ProductKey ??= key;
            alias.LastSeenPrice = observation.Price;
            alias.LastSeenAt = DateTime.SpecifyKind(observation.ObservedAt, DateTimeKind.Utc);
            alias.LastSeenUrl = observation.Url;
            alias.LastSeenCurrency = observation.Currency.ToUpperInvariant();
            var stated = observation.Quantity is > 0 && PriceUnits.IsValid(observation.Unit);
            alias.LastSeenQuantity = stated ? observation.Quantity : null;
            alias.LastSeenUnit = stated ? PriceUnits.Normalize(observation.Unit!) : null;
            alias.LastSeenPack = observation.Pack;
            alias.UpdatedAt = now;
            if (!seen.Contains(alias)) seen.Add(alias);
        }

        if (await _settings.GetPriceAutoMatchAsync(cancellationToken)) await _matcher.MatchClearAsync(seen, cancellationToken);
        var outcomes = await _matcher.StoreAsync(seen, cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);

        var stored = outcomes.Values.Count(o => o == MatchedPrice.Saved);
        var ignored = seen.Count(a => a.Ignored || outcomes[a.Id] == MatchedPrice.OtherCurrency || !PriceMatcher.InRegionCurrency(a));
        var queued = seen.Count - stored - ignored;
        if (stored > 0) await PriceBookReader.InvalidateAsync(_cache, cancellationToken);
        return new PriceObservationReceipt(stored, queued, ignored);
    }
}

/// <summary>POST /api/internal/prices/sources/{id}/runs: how the worker's last run of a source ended.</summary>
public record RecordPriceSourceRunCommand(
    Guid SourceId, string Status, string? Error, int Observations, DateTime FinishedAt,
    int? Stored = null, int? Queued = null, int? Ignored = null) : IRequest;

public class RecordPriceSourceRunCommandValidator : AbstractValidator<RecordPriceSourceRunCommand>
{
    public RecordPriceSourceRunCommandValidator()
    {
        RuleFor(x => x.SourceId).NotEmpty();
        RuleFor(x => x.Status).Must(s => s is PriceRunStatus.Succeeded or PriceRunStatus.Failed or PriceRunStatus.Skipped)
            .WithMessage("Status is succeeded, failed or skipped.");
        RuleFor(x => x.Observations).GreaterThanOrEqualTo(0);
    }
}

public class RecordPriceSourceRunCommandHandler : IRequestHandler<RecordPriceSourceRunCommand>
{
    private const int MaxError = 2000;
    private readonly IMizanDbContext _context;

    public RecordPriceSourceRunCommandHandler(IMizanDbContext context) => _context = context;

    public async Task Handle(RecordPriceSourceRunCommand request, CancellationToken cancellationToken)
    {
        var source = await _context.PriceSources.FirstOrDefaultAsync(s => s.Id == request.SourceId, cancellationToken)
            ?? throw new EntityNotFoundException("PriceSource", request.SourceId);

        source.LastRunAt = DateTime.SpecifyKind(request.FinishedAt, DateTimeKind.Utc);
        source.LastStatus = request.Status;
        source.LastError = request.Error is { Length: > MaxError } text ? text[..MaxError] : request.Error;
        source.LastObservations = request.Observations;
        source.LastStored = request.Stored;
        source.LastQueued = request.Queued;
        source.LastIgnored = request.Ignored;
        source.UpdatedAt = DateTime.UtcNow;
        await _context.SaveChangesAsync(cancellationToken);
    }
}
