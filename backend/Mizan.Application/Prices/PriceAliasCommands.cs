using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Hybrid;
using Mizan.Application.Common;
using Mizan.Application.Exceptions;
using Mizan.Application.Interfaces;
using Mizan.Contracts.Prices;
using Mizan.Domain.Entities;
using Mizan.Domain.Pricing;

namespace Mizan.Application.Prices;

/// <summary>
/// The product names sources have shown, newest sightings first. <c>Status</c> is waiting (no food yet, or a food
/// but no known amount, and not ignored), matched, auto (matched by Mizan), ignored, or null for all.
/// </summary>
public record GetPriceAliasesQuery(Guid? SourceId = null, string? Status = null, string? Search = null, int Page = 1, int PageSize = 50)
    : IRequest<PagedResult<PriceSourceAliasDto>>;

public class GetPriceAliasesQueryValidator : AbstractValidator<GetPriceAliasesQuery>
{
    public GetPriceAliasesQueryValidator()
    {
        RuleFor(x => x.Status).Must(s => PriceAliasReads.Statuses.Contains(s)).When(x => x.Status is not null)
            .WithMessage($"status is {string.Join(", ", PriceAliasReads.Statuses)}.");
    }
}

/// <summary>What the review queue and the foods without a price share when they read products.</summary>
public static class PriceAliasReads
{
    public const string Waiting = "waiting";
    public static readonly string?[] Statuses = [Waiting, "matched", "auto", "ignored"];

    /// <summary>
    /// Products a person still has to look at. A product with a food waits too while nobody knows how much one listing
    /// holds: it is matched, and still stores no price.
    /// </summary>
    public static IQueryable<PriceSourceAlias> WhereWaiting(this IQueryable<PriceSourceAlias> query, IMizanDbContext context) =>
        query.Where(a => !a.Ignored && (a.FoodId == null
            || (a.Quantity == null && a.LastSeenQuantity == null && a.LastSeenPrice != null
                && !context.FoodPrices.Any(p => p.SourceId == a.SourceId && p.FoodId == a.FoodId))));

    public static IQueryable<PriceSourceAliasDto> SelectDto(this IQueryable<PriceSourceAlias> query, IMizanDbContext context) =>
        query.Select(a => new PriceSourceAliasDto
        {
            Id = a.Id,
            SourceId = a.SourceId,
            SourceName = a.Source.Name,
            RegionCode = a.Source.RegionCode,
            Currency = a.Source.Region.Currency,
            ProductName = a.ProductName,
            ProductKey = a.ProductKey,
            FoodId = a.FoodId,
            FoodName = a.Food != null ? a.Food.Name : null,
            Quantity = a.Quantity,
            Unit = a.Unit,
            Ignored = a.Ignored,
            AutoMatchedAt = a.AutoMatchedAt,
            Status = a.Ignored ? "ignored" : a.FoodId == null ? "waiting" : a.AutoMatchedAt != null ? "auto" : "matched",
            PriceSaved = a.FoodId != null && context.FoodPrices.Any(p => p.SourceId == a.SourceId && p.FoodId == a.FoodId),
            LastSeenPrice = a.LastSeenPrice,
            LastSeenQuantity = a.LastSeenQuantity,
            LastSeenUnit = a.LastSeenUnit,
            LastSeenAt = a.LastSeenAt,
            LastSeenUrl = a.LastSeenUrl,
            CreatedAt = a.CreatedAt,
            UpdatedAt = a.UpdatedAt,
        });

    /// <summary>Adds the suggested food, size and candidates to the products that wait.</summary>
    public static async Task<List<PriceSourceAliasDto>> WithSuggestionsAsync(
        this PriceAliasSuggester suggester, List<PriceSourceAliasDto> items, CancellationToken cancellationToken)
    {
        var waiting = items.Where(a => !a.Ignored && !a.PriceSaved).Select(a => (a.Id, a.ProductName)).ToList();
        if (waiting.Count == 0) return items;
        var suggestions = await suggester.SuggestAsync(waiting, cancellationToken);
        return items.Select(a => suggestions.TryGetValue(a.Id, out var s)
            ? a with
            {
                SuggestedFoodId = a.FoodId is null ? s.FoodId : null,
                SuggestedFoodName = a.FoodId is null ? s.FoodName : null,
                SuggestedQuantity = a.Quantity is null ? a.LastSeenQuantity ?? s.Quantity : null,
                SuggestedUnit = a.Quantity is null ? a.LastSeenUnit ?? s.Unit : null,
                Candidates = a.FoodId is null ? s.Candidates.Select(f => new PriceMatchCandidateDto(f.Id, f.Name)).ToList() : [],
            }
            : a).ToList();
    }
}

public class GetPriceAliasesQueryHandler : IRequestHandler<GetPriceAliasesQuery, PagedResult<PriceSourceAliasDto>>
{
    private readonly IMizanDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly PriceAliasSuggester _suggester;

    public GetPriceAliasesQueryHandler(IMizanDbContext context, ICurrentUserService currentUser, PriceAliasSuggester suggester)
    {
        _context = context;
        _currentUser = currentUser;
        _suggester = suggester;
    }

    public async Task<PagedResult<PriceSourceAliasDto>> Handle(GetPriceAliasesQuery request, CancellationToken cancellationToken)
    {
        PriceAdmin.Require(_currentUser);
        var page = Math.Max(1, request.Page);
        var pageSize = Math.Clamp(request.PageSize, 1, 200);

        var query = _context.PriceSourceAliases.AsNoTracking()
            .Where(a => request.SourceId == null || a.SourceId == request.SourceId);
        query = request.Status switch
        {
            PriceAliasReads.Waiting => query.WhereWaiting(_context),
            "matched" => query.Where(a => a.FoodId != null && !a.Ignored),
            "auto" => query.Where(a => a.AutoMatchedAt != null && !a.Ignored),
            "ignored" => query.Where(a => a.Ignored),
            _ => query,
        };
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            var term = request.Search.Trim().ToLowerInvariant();
            query = query.Where(a => a.ProductName.ToLower().Contains(term));
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(a => a.LastSeenAt).ThenBy(a => a.ProductName)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .SelectDto(_context)
            .ToListAsync(cancellationToken);
        items = await _suggester.WithSuggestionsAsync(items, cancellationToken);

        return new PagedResult<PriceSourceAliasDto> { Items = items, TotalCount = total, Page = page, PageSize = pageSize };
    }
}

/// <summary>
/// Maps a product to a catalogue food with the quantity one listing holds, or marks it ignored. The price last
/// seen is stored at once, and prices the product stored under another match or size are removed (#329).
/// </summary>
public record UpdatePriceAliasCommand(Guid Id, Guid? FoodId, decimal? Quantity, string? Unit, bool Ignored) : IRequest<PriceMatchResultDto>;

public class UpdatePriceAliasCommandValidator : AbstractValidator<UpdatePriceAliasCommand>
{
    public UpdatePriceAliasCommandValidator()
    {
        RuleFor(x => x.Quantity).GreaterThan(0).When(x => x.Quantity.HasValue);
        RuleFor(x => x.Unit).Must(PriceUnits.IsValid).When(x => x.Unit is not null)
            .WithMessage("The unit is g, kg, ml, l, piece, lb, oz, gal, fl oz or dozen.");
        RuleFor(x => x).Must(x => x.Quantity.HasValue == (x.Unit is not null))
            .WithMessage("Give the quantity and the unit together, or neither.");
        RuleFor(x => x).Must(x => !(x.Ignored && x.FoodId.HasValue))
            .WithMessage("An ignored product cannot also map to a food.");
    }
}

public class UpdatePriceAliasCommandHandler : IRequestHandler<UpdatePriceAliasCommand, PriceMatchResultDto>
{
    private readonly IMizanDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly PriceMatcher _matcher;
    private readonly HybridCache _cache;

    public UpdatePriceAliasCommandHandler(IMizanDbContext context, ICurrentUserService currentUser, PriceMatcher matcher, HybridCache cache)
    {
        _context = context;
        _currentUser = currentUser;
        _matcher = matcher;
        _cache = cache;
    }

    public async Task<PriceMatchResultDto> Handle(UpdatePriceAliasCommand request, CancellationToken cancellationToken)
    {
        PriceAdmin.Require(_currentUser);
        var alias = await _context.PriceSourceAliases.Include(a => a.Source.Region).FirstOrDefaultAsync(a => a.Id == request.Id, cancellationToken)
            ?? throw new EntityNotFoundException("PriceSourceAlias", request.Id);
        if (request.FoodId is { } foodId && !await _context.Foods.AnyAsync(f => f.Id == foodId && f.UserId == null, cancellationToken))
            throw new DomainValidationException("Map the product to a food in the shared catalogue.");

        var previousFoodId = alias.FoodId;
        alias.FoodId = request.FoodId;
        alias.Quantity = request.Quantity;
        alias.Unit = request.Unit is null ? null : PriceUnits.Normalize(request.Unit);
        alias.Ignored = request.Ignored;
        // A person has decided: the match is theirs, and clearing one keeps Mizan from making it again.
        alias.AutoMatchedAt = null;
        alias.NeedsHand = request.FoodId is null;
        alias.UpdatedAt = DateTime.UtcNow;

        await _matcher.RemoveWrongAsync(alias, previousFoodId, cancellationToken);
        var outcome = (await _matcher.StoreAsync([alias], cancellationToken))[alias.Id];
        await _context.SaveChangesAsync(cancellationToken);
        await PriceBookReader.InvalidateAsync(_cache, cancellationToken);
        return new PriceMatchResultDto(alias.Id, outcome);
    }
}

/// <summary>Takes a product's match back: its prices go, and it waits for a person, who alone matches it again.</summary>
public record UndoPriceMatchCommand(Guid Id) : IRequest;

public class UndoPriceMatchCommandHandler : IRequestHandler<UndoPriceMatchCommand>
{
    private readonly IMediator _mediator;

    public UndoPriceMatchCommandHandler(IMediator mediator) => _mediator = mediator;

    public async Task Handle(UndoPriceMatchCommand request, CancellationToken cancellationToken) =>
        await _mediator.Send(new UpdatePriceAliasCommand(request.Id, null, null, null, Ignored: false), cancellationToken);
}

/// <summary>
/// Matches every waiting product that is plainly one food (<see cref="ProductMatch"/>) and stores its price. An
/// administrator asks for it, so it runs also when matching by itself is off.
/// </summary>
public record AcceptClearPriceMatchesCommand : IRequest<AcceptClearPriceMatchesResult>;

public class AcceptClearPriceMatchesCommandHandler : IRequestHandler<AcceptClearPriceMatchesCommand, AcceptClearPriceMatchesResult>
{
    private readonly ICurrentUserService _currentUser;
    private readonly PriceMatchBackfill _backfill;

    public AcceptClearPriceMatchesCommandHandler(ICurrentUserService currentUser, PriceMatchBackfill backfill)
    {
        _currentUser = currentUser;
        _backfill = backfill;
    }

    public async Task<AcceptClearPriceMatchesResult> Handle(AcceptClearPriceMatchesCommand request, CancellationToken cancellationToken)
    {
        PriceAdmin.Require(_currentUser);
        return await _backfill.RunAsync(matchClear: true, cancellationToken);
    }
}

/// <summary>
/// Stores the prices of matches that have none, which is every match accepted before 4.2, and matches the clear
/// products that wait. Runs after the migrations on each deploy and when an administrator asks; safe to repeat.
/// </summary>
public sealed class PriceMatchBackfill
{
    private const int Batch = 500;

    private readonly IMizanDbContext _context;
    private readonly PriceMatcher _matcher;
    private readonly HybridCache _cache;

    public PriceMatchBackfill(IMizanDbContext context, PriceMatcher matcher, HybridCache cache)
    {
        _context = context;
        _matcher = matcher;
        _cache = cache;
    }

    public async Task<AcceptClearPriceMatchesResult> RunAsync(bool matchClear, CancellationToken cancellationToken)
    {
        int matched = 0, saved = 0;
        var withPrice = _context.PriceSourceAliases.Include(a => a.Source.Region)
            .Where(a => !a.Ignored && a.LastSeenPrice != null && a.LastSeenAt != null);

        var unsaved = await withPrice
            .Where(a => a.FoodId != null && !_context.FoodPrices.Any(p => p.SourceId == a.SourceId && p.FoodId == a.FoodId))
            .ToListAsync(cancellationToken);
        saved += (await _matcher.StoreAsync(unsaved, cancellationToken)).Values.Count(o => o == MatchedPrice.Saved);
        await _context.SaveChangesAsync(cancellationToken);

        if (matchClear)
        {
            var ids = await withPrice.Where(a => a.FoodId == null && !a.NeedsHand).OrderBy(a => a.Id).Select(a => a.Id).ToListAsync(cancellationToken);
            foreach (var chunk in ids.Chunk(Batch))
            {
                var waiting = await withPrice.Where(a => chunk.Contains(a.Id)).ToListAsync(cancellationToken);
                var clear = await _matcher.MatchClearAsync(waiting, cancellationToken);
                matched += clear.Count;
                saved += (await _matcher.StoreAsync(clear, cancellationToken)).Values.Count(o => o == MatchedPrice.Saved);
                await _context.SaveChangesAsync(cancellationToken);
            }
        }

        if (saved > 0) await PriceBookReader.InvalidateAsync(_cache, cancellationToken);
        var left = await _context.PriceSourceAliases.WhereWaiting(_context).CountAsync(cancellationToken);
        return new AcceptClearPriceMatchesResult(matched, saved, left);
    }
}

/// <summary>
/// Accepts the review queue's suggestions for the given products and stores their prices. Each suggestion is worked out
/// again here, so what is stored is what the server suggests now. A product that is mapped or
/// ignored already, or has no suggested food, is skipped with its reason.
/// </summary>
public record AcceptPriceAliasSuggestionsCommand(List<Guid> AliasIds) : IRequest<AcceptPriceAliasSuggestionsResult>;

public class AcceptPriceAliasSuggestionsCommandValidator : AbstractValidator<AcceptPriceAliasSuggestionsCommand>
{
    public const int MaxAliases = 200;

    public AcceptPriceAliasSuggestionsCommandValidator()
    {
        RuleFor(x => x.AliasIds).NotEmpty().WithMessage("Choose at least one product.");
        RuleFor(x => x.AliasIds.Count).LessThanOrEqualTo(MaxAliases).WithMessage($"Accept at most {MaxAliases} products at once.");
    }
}

public class AcceptPriceAliasSuggestionsCommandHandler : IRequestHandler<AcceptPriceAliasSuggestionsCommand, AcceptPriceAliasSuggestionsResult>
{
    private readonly IMizanDbContext _context;
    private readonly ICurrentUserService _currentUser;
    private readonly PriceAliasSuggester _suggester;
    private readonly PriceMatcher _matcher;
    private readonly HybridCache _cache;

    public AcceptPriceAliasSuggestionsCommandHandler(
        IMizanDbContext context, ICurrentUserService currentUser, PriceAliasSuggester suggester, PriceMatcher matcher, HybridCache cache)
    {
        _context = context;
        _currentUser = currentUser;
        _suggester = suggester;
        _matcher = matcher;
        _cache = cache;
    }

    public async Task<AcceptPriceAliasSuggestionsResult> Handle(AcceptPriceAliasSuggestionsCommand request, CancellationToken cancellationToken)
    {
        PriceAdmin.Require(_currentUser);
        var ids = request.AliasIds.Distinct().ToList();
        var aliases = await _context.PriceSourceAliases.Include(a => a.Source.Region)
            .Where(a => ids.Contains(a.Id)).ToDictionaryAsync(a => a.Id, cancellationToken);
        var waiting = aliases.Values.Where(a => a.FoodId == null && !a.Ignored).Select(a => (a.Id, a.ProductName)).ToList();
        var suggestions = waiting.Count == 0
            ? new Dictionary<Guid, PriceAliasSuggestion>()
            : await _suggester.SuggestAsync(waiting, cancellationToken);

        var accepted = new List<(PriceSourceAlias Alias, string FoodName)>();
        var skipped = new List<SkippedPriceAliasDto>();
        var now = DateTime.UtcNow;
        foreach (var id in ids)
        {
            if (!aliases.TryGetValue(id, out var alias)) { skipped.Add(new(id, "not_found")); continue; }
            if (alias.FoodId is not null || alias.Ignored) { skipped.Add(new(id, "already_reviewed")); continue; }
            if (!suggestions.TryGetValue(id, out var s) || s.FoodId is not { } foodId) { skipped.Add(new(id, "no_suggestion")); continue; }

            alias.FoodId = foodId;
            // A listing that states its amount goes on stating it; only a name's size is written down.
            if (alias.Quantity is null && alias.LastSeenQuantity is null && s.Quantity is { } quantity && s.Unit is { } unit)
            {
                alias.Quantity = quantity;
                alias.Unit = unit;
            }
            alias.NeedsHand = false;
            alias.UpdatedAt = now;
            accepted.Add((alias, s.FoodName!));
        }
        if (accepted.Count == 0) return new AcceptPriceAliasSuggestionsResult([], skipped);

        var outcomes = await _matcher.StoreAsync(accepted.Select(a => a.Alias).ToList(), cancellationToken);
        await _context.SaveChangesAsync(cancellationToken);
        await PriceBookReader.InvalidateAsync(_cache, cancellationToken);
        return new AcceptPriceAliasSuggestionsResult(
            accepted.Select(a => new AcceptedPriceAliasDto(
                a.Alias.Id, a.Alias.FoodId!.Value, a.FoodName,
                a.Alias.Quantity ?? a.Alias.LastSeenQuantity, a.Alias.Unit ?? a.Alias.LastSeenUnit, outcomes[a.Alias.Id])).ToList(),
            skipped);
    }
}
