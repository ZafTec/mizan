namespace Mizan.Contracts.Prices;

/// <summary>A market with its own prices. GET /api/Prices/regions lists the enabled ones; administrators see all under /api/admin/prices/regions.</summary>
public record PriceRegionDto(string Code, string Name, string Currency, bool Enabled);

/// <summary>Body of POST /api/admin/prices/regions.</summary>
public record CreatePriceRegionRequest(string Code, string Name, string Currency, bool Enabled = true);

/// <summary>Body of PUT /api/admin/prices/regions/{code}.</summary>
public record UpdatePriceRegionRequest(string Name, string Currency, bool Enabled);

/// <summary>A source as the administrator sees it: its configuration plus the last run and how many of its products are mapped.</summary>
public record PriceSourceAdminDto
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Kind { get; init; } = "Manual";
    public string? Url { get; init; }
    public string? ScraperKey { get; init; }
    public string RegionCode { get; init; } = string.Empty;
    public string Currency { get; init; } = string.Empty;
    public bool Enabled { get; init; }
    public bool IgnoreRobots { get; init; }
    public string? Schedule { get; init; }
    public DateTime? LastRunAt { get; init; }
    public string? LastStatus { get; init; }
    public string? LastError { get; init; }
    public int LastObservations { get; init; }

    /// <summary>Of the last run's products: how many stored a price, wait for a match, or were ignored. Null when the run did not say.</summary>
    public int? LastStored { get; init; }
    public int? LastQueued { get; init; }
    public int? LastIgnored { get; init; }

    /// <summary>One sentence on how the last run went, for example "Read 40 products: 23 prices saved, 17 to match."</summary>
    public string? LastRunSummary { get; init; }
    public int AliasCount { get; init; }

    /// <summary>Products the worker saw that nobody has mapped to a food or ignored yet.</summary>
    public int UnresolvedCount { get; init; }
    public int PriceCount { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime UpdatedAt { get; init; }
}

/// <summary>Body of POST and PUT /api/admin/prices/sources. <c>Kind</c> is Manual, Scraper or Report.</summary>
public record SavePriceSourceRequest(
    string Name,
    string Kind,
    string RegionCode,
    string? Url = null,
    string? ScraperKey = null,
    string? Schedule = null,
    bool Enabled = true,
    /// <summary>Null keeps what the source has; a new source starts by honouring robots.txt.</summary>
    bool? IgnoreRobots = null);

public record PriceSourceCreatedResult(Guid Id);

/// <summary>What POST /api/admin/prices/sources/{id}/run got back from the worker. The run's result arrives later as an ordinary run record.</summary>
public record PriceSourceRunStartedDto(Guid SourceId, string Status);

/// <summary>
/// What a change to a product's match did to its price. <c>Price</c> is saved, needs_size (say how much one listing
/// holds), no_price_seen (the source showed none yet), other_currency or not_matched.
/// </summary>
public record PriceMatchResultDto(Guid AliasId, string Price);

/// <summary>What POST /api/admin/prices/aliases/accept-clear did: products matched without a person, and prices they stored.</summary>
public record AcceptClearPriceMatchesResult(int Matched, int PricesSaved, int StillWaiting);

/// <summary>A food a product could be.</summary>
public record PriceMatchCandidateDto(Guid FoodId, string FoodName);

/// <summary>A product name as a source writes it and the food it maps to. <c>Status</c> is waiting, matched, auto (matched by Mizan) or ignored.</summary>
public record PriceSourceAliasDto
{
    public Guid Id { get; init; }
    public Guid SourceId { get; init; }
    public string SourceName { get; init; } = string.Empty;
    public string RegionCode { get; init; } = string.Empty;
    public string Currency { get; init; } = string.Empty;
    public string ProductName { get; init; } = string.Empty;
    public string? ProductKey { get; init; }
    public Guid? FoodId { get; init; }
    public string? FoodName { get; init; }
    public decimal? Quantity { get; init; }
    public string? Unit { get; init; }
    public bool Ignored { get; init; }
    public string Status { get; init; } = "waiting";

    /// <summary>When Mizan matched the product by itself; null when a person did.</summary>
    public DateTime? AutoMatchedAt { get; init; }

    /// <summary>Whether a price from this product is stored for the food it maps to.</summary>
    public bool PriceSaved { get; init; }
    public decimal? LastSeenPrice { get; init; }

    /// <summary>How much the listing says one holds, when it says so.</summary>
    public decimal? LastSeenQuantity { get; init; }
    public string? LastSeenUnit { get; init; }
    public DateTime? LastSeenAt { get; init; }
    public string? LastSeenUrl { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime UpdatedAt { get; init; }

    /// <summary>For a product waiting for review: the shared food its name matches, when one does.</summary>
    public Guid? SuggestedFoodId { get; init; }
    public string? SuggestedFoodName { get; init; }

    /// <summary>For a product with no quantity yet: the package size read from its name, when there is one.</summary>
    public decimal? SuggestedQuantity { get; init; }
    public string? SuggestedUnit { get; init; }

    /// <summary>For a product waiting for review: up to three foods it could be, the suggested one first.</summary>
    public List<PriceMatchCandidateDto> Candidates { get; init; } = [];
}

/// <summary>Body of POST /api/admin/prices/aliases/accept-suggestions: up to 200 alias ids.</summary>
public record AcceptPriceAliasSuggestionsRequest(List<Guid> AliasIds);

/// <summary>One product mapped from its suggestion. <c>Price</c> is saved, or why it is not yet (<see cref="PriceMatchResultDto"/>).</summary>
public record AcceptedPriceAliasDto(Guid AliasId, Guid FoodId, string FoodName, decimal? Quantity, string? Unit, string Price);

/// <summary>One product left as it was. <c>Reason</c> is not_found, already_reviewed or no_suggestion.</summary>
public record SkippedPriceAliasDto(Guid AliasId, string Reason);

/// <summary>Response of POST /api/admin/prices/aliases/accept-suggestions.</summary>
public record AcceptPriceAliasSuggestionsResult(List<AcceptedPriceAliasDto> Accepted, List<SkippedPriceAliasDto> Skipped);

/// <summary>
/// Body of PUT /api/admin/prices/aliases/{id}. Every field is written as sent;
/// a null food clears the mapping. Quantity and unit may stay null when the
/// source's listings state them.
/// </summary>
public record UpdatePriceAliasRequest(Guid? FoodId, decimal? Quantity, string? Unit, bool Ignored = false);

/// <summary>One stored price row, as the history and the admin screens show it.</summary>
public record FoodPriceDto
{
    public Guid Id { get; init; }
    public Guid FoodId { get; init; }

    public string FoodSlug { get; init; } = string.Empty;
    public string? FoodName { get; init; }
    public string RegionCode { get; init; } = string.Empty;
    public string Currency { get; init; } = string.Empty;
    public Guid? SourceId { get; init; }
    public string? SourceName { get; init; }
    public decimal Price { get; init; }
    public decimal Quantity { get; init; }
    public string Unit { get; init; } = string.Empty;

    /// <summary>The price is for a whole pack, so a shopping list buys whole ones.</summary>
    public bool IsPack { get; init; }
    public decimal? PricePerKg { get; init; }

    /// <summary>Whether this is the price people see for the food now.</summary>
    public bool InForce { get; init; }

    /// <summary>Seen, reported or paid so long ago that any newer price replaces it.</summary>
    public bool OutOfDate { get; init; }
    public string Confidence { get; init; } = "Observed";
    public DateTime ObservedAt { get; init; }
    public string? SourceUrl { get; init; }
    public Guid? ReportedByUserId { get; init; }
    public DateTime CreatedAt { get; init; }
}

/// <summary>
/// Body of POST /api/admin/prices/prices. <c>Confidence</c> is Estimated (the
/// default) or Observed. The price is filed under the region's Manual source,
/// which is created the first time.
/// </summary>
public record CreateManualPriceRequest(
    Guid FoodId,
    string RegionCode,
    decimal Price,
    decimal Quantity,
    string Unit,
    string? Confidence = null,
    DateTime? ObservedAt = null);

public record FoodPriceCreatedResult(Guid Id);

/// <summary>
/// GET /api/admin/prices/overview: whether prices are set up and what waits. <c>Worker</c> is ready, unreachable or
/// not_configured; only ready can run a source now.
/// </summary>
public record PriceOverviewDto
{
    public string Worker { get; init; } = "not_configured";
    public string WorkerDetail { get; init; } = string.Empty;

    /// <summary>The scrapers the worker answered with; empty when it did not.</summary>
    public List<string> Scrapers { get; init; } = [];
    public int WaitingProducts { get; init; }
    public int AutoMatched { get; init; }
    public int OpenReports { get; init; }
    public bool HasSharedFoods { get; init; }
    public List<PriceRegionOverviewDto> Regions { get; init; } = [];

    /// <summary>Sources Mizan has a scraper for that no region reads yet, ready to add.</summary>
    public List<SavePriceSourceRequest> MissingSources { get; init; } = [];
}

/// <summary>One region's price book: how many people see it, the foods they use, and how many of those have no price or only an estimate.</summary>
public record PriceRegionOverviewDto(
    string Code, string Name, string Currency, bool Enabled, int People, int PricedFoods, int FoodsInUse, int Unpriced, int EstimateOnly, int OutOfDate);

/// <summary>
/// GET /api/admin/prices/unpriced: a shared food that plans or shopping lists in the region use, with no price or only an
/// estimate, and what would fix it: products that wait for a match, what people paid, or a price of a food like it.
/// </summary>
public record UnpricedFoodDto
{
    public Guid FoodId { get; init; }
    public string FoodSlug { get; init; } = string.Empty;
    public string FoodName { get; init; } = string.Empty;
    public string RegionCode { get; init; } = string.Empty;
    public string Currency { get; init; } = string.Empty;

    /// <summary>Plan entries that use the food, on its own or in a recipe.</summary>
    public int PlanUses { get; init; }

    /// <summary>Shopping list lines for the food.</summary>
    public int ListUses { get; init; }

    /// <summary>The estimate in force, per kilogram, when there is one.</summary>
    public decimal? EstimatePerKg { get; init; }

    /// <summary>The out-of-date price in force, per kilogram, and when it was seen.</summary>
    public decimal? OutOfDatePerKg { get; init; }
    public DateTime? OutOfDateSince { get; init; }
    public List<PriceSourceAliasDto> Products { get; init; } = [];

    /// <summary>How many people entered what they paid for the food, and the middle price per kilogram.</summary>
    public int PaidByPeople { get; init; }
    public decimal? PaidPerKg { get; init; }

    /// <summary>A food whose name differs only by its state, with a price: "Chicken breast" for "Chicken breast (raw)".</summary>
    public Guid? SimilarFoodId { get; init; }
    public string? SimilarFoodName { get; init; }
    public decimal? SimilarPerKg { get; init; }
}

/// <summary>A person's report that a shown price is wrong, with the price they saw for comparison.</summary>
public record PriceReportDto
{
    public Guid Id { get; init; }
    public Guid UserId { get; init; }
    public string? UserName { get; init; }
    public Guid FoodId { get; init; }
    /// <summary>The food's slug, for its page address (#281).</summary>
    public string FoodSlug { get; init; } = string.Empty;
    public string? FoodName { get; init; }
    public string RegionCode { get; init; } = string.Empty;
    public string Currency { get; init; } = string.Empty;
    public decimal SuggestedPrice { get; init; }
    public decimal Quantity { get; init; }
    public string Unit { get; init; } = string.Empty;
    public string? Note { get; init; }

    /// <summary>The price per kilogram the person saw when they reported, when there was one.</summary>
    public decimal? ShownPricePerKg { get; init; }

    /// <summary>The suggested price per kilogram, when its unit converts for the food.</summary>
    public decimal? SuggestedPricePerKg { get; init; }
    public string Status { get; init; } = "Open";
    public Guid? ResolvedByUserId { get; init; }
    public DateTime? ResolvedAt { get; init; }
    public string? ResolutionNote { get; init; }
    public DateTime CreatedAt { get; init; }
}

/// <summary>Body of POST /api/admin/prices/reports/{id}/accept and /reject.</summary>
public record ResolvePriceReportRequest(string? Note = null);

/// <summary>What POST /api/admin/prices/seed-staples did: prices written, staples already priced, and staples with no catalogue food of that name.</summary>
public record SeedStaplePricesResult(int Stored, int AlreadyPriced, List<string> Missing);

/// <summary>
/// Response of POST /api/admin/prices/import-starter-foods. <c>Created</c> lists the names added;
/// <c>Existing</c> counts the starter foods the catalogue already had.
/// </summary>
public record ImportStarterFoodsResult(int Created, int Existing, List<string> CreatedNames);
