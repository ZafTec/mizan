import { clientApi } from "@/lib/api.client";
import type { components, paths } from "@/types/api.generated";

/**
 * Browser calls for prices: the food price and its report, the viewer's
 * region, and the administrator's regions, sources, review matches, price
 * book and reports. Every type comes from the generated OpenAPI document.
 * Every write carries an Idempotency-Key, like mealPlans.ts
 * (docs/PLANNING.md#api-step-3-as-built). Nothing here does price arithmetic.
 */
type Schemas = components["schemas"];

export type FoodPriceQuote = Schemas["FoodPriceQuoteDto"];
export type PriceRegion = Schemas["PriceRegionDto"];
export type PriceSourceAdmin = Schemas["PriceSourceAdminDto"];
export type PriceSourceAlias = Schemas["PriceSourceAliasDto"];
export type PriceAliasPage = Schemas["PriceSourceAliasDtoPagedResult"];
export type PriceOverview = Schemas["PriceOverviewDto"];
export type PriceRegionOverview = Schemas["PriceRegionOverviewDto"];
export type UnpricedFood = Schemas["UnpricedFoodDto"];
export type UnpricedFoodPage = Schemas["UnpricedFoodDtoPagedResult"];
export type FoodPriceRow = Schemas["FoodPriceDto"];
export type FoodPricePage = Schemas["FoodPriceDtoPagedResult"];
export type PriceMatchResult = Schemas["PriceMatchResultDto"];
export type AcceptClearPriceMatchesResult =
  Schemas["AcceptClearPriceMatchesResult"];
export type PriceReport = Schemas["PriceReportDto"];
export type PriceReportPage = Schemas["PriceReportDtoPagedResult"];
export type PriceSourceRunStarted = Schemas["PriceSourceRunStartedDto"];
export type SeedStaplePricesResult = Schemas["SeedStaplePricesResult"];
export type ImportStarterFoodsResult = Schemas["ImportStarterFoodsResult"];
export type CreatePriceReportRequest = Schemas["CreatePriceReportRequest"];
export type CreateManualPriceRequest = Schemas["CreateManualPriceRequest"];
export type CreatePriceRegionRequest = Schemas["CreatePriceRegionRequest"];
export type UpdatePriceRegionRequest = Schemas["UpdatePriceRegionRequest"];
export type SavePriceSourceRequest = Schemas["SavePriceSourceRequest"];
export type UpdatePriceAliasRequest = Schemas["UpdatePriceAliasRequest"];
export type PriceAliasQuery = NonNullable<
  paths["/api/admin/prices/aliases"]["get"]["parameters"]["query"]
>;
export type UnpricedFoodQuery = NonNullable<
  paths["/api/admin/prices/unpriced"]["get"]["parameters"]["query"]
>;
export type FoodPriceQuery = NonNullable<
  paths["/api/admin/prices/prices"]["get"]["parameters"]["query"]
>;
export type PriceReportStatus = "Open" | "Accepted" | "Rejected" | "all";

export const SOURCE_KINDS = ["Manual", "Scraper", "Report"] as const;
export const PRICE_VIEWS = [
  "missing",
  "match",
  "book",
  "sources",
  "reports",
] as const;
export type PriceView = (typeof PRICE_VIEWS)[number];
export const MATCH_STATUSES = [
  "waiting",
  "auto",
  "matched",
  "ignored",
] as const;
export type MatchStatus = (typeof MATCH_STATUSES)[number];
export const REPORT_STATUSES = ["Open", "Accepted", "Rejected"] as const;

function idempotent(): Record<string, string> {
  return { "Idempotency-Key": crypto.randomUUID() };
}

export const getFoodPrice = (foodId: string) =>
  clientApi<FoodPriceQuote>(`/api/Foods/${foodId}/price`);

/** Records the price the person was shown and notifies every administrator. */
export const reportFoodPrice = (
  foodId: string,
  body: CreatePriceReportRequest,
) =>
  clientApi<Schemas["PriceReportCreatedResult"]>(
    `/api/Foods/${foodId}/price-reports`,
    { method: "POST", body, headers: idempotent() },
  );

/** The enabled regions a person can choose. */
export const listPriceRegions = () =>
  clientApi<PriceRegion[]>("/api/Prices/regions");

/** The viewer's profile; `priceRegionCode` is their region. */
export { getMyProfile, type UserProfile } from "@/lib/api/users";

/** The API refuses a region that is missing or disabled. */
export const setPriceRegion = (priceRegionCode: string) =>
  clientApi<void>("/api/Users/me", {
    method: "PUT",
    body: { priceRegionCode } satisfies Schemas["UpdateUserRequest"],
    headers: idempotent(),
  });

// ---- Administrators ------------------------------------------------------

export const createPriceRegion = (body: CreatePriceRegionRequest) =>
  clientApi<PriceRegion>("/api/admin/prices/regions", {
    method: "POST",
    body,
    headers: idempotent(),
  });

export const updatePriceRegion = (
  code: string,
  body: UpdatePriceRegionRequest,
) =>
  clientApi<PriceRegion>(
    `/api/admin/prices/regions/${encodeURIComponent(code)}`,
    { method: "PUT", body, headers: idempotent() },
  );

export const listPriceSources = () =>
  clientApi<PriceSourceAdmin[]>("/api/admin/prices/sources");

export const createPriceSource = (body: SavePriceSourceRequest) =>
  clientApi<Schemas["PriceSourceCreatedResult"]>("/api/admin/prices/sources", {
    method: "POST",
    body,
    headers: idempotent(),
  });

export const updatePriceSource = (id: string, body: SavePriceSourceRequest) =>
  clientApi<void>(`/api/admin/prices/sources/${id}`, {
    method: "PUT",
    body,
    headers: idempotent(),
  });

export const deletePriceSource = (id: string) =>
  clientApi<void>(`/api/admin/prices/sources/${id}`, {
    method: "DELETE",
    headers: idempotent(),
  });

/**
 * Run now. 202 when the worker took the run; 409 when the API has no worker
 * URL and 502 when the worker does not answer, each with the API's message.
 */
export const runPriceSource = (id: string) =>
  clientApi<PriceSourceRunStarted>(`/api/admin/prices/sources/${id}/run`, {
    method: "POST",
    headers: idempotent(),
    expectedStatuses: [400, 409, 502],
  });

/** Matches a product to a food or ignores it; the answer says whether its price is saved. */
export const updatePriceAlias = (id: string, body: UpdatePriceAliasRequest) =>
  clientApi<PriceMatchResult>(`/api/admin/prices/aliases/${id}`, {
    method: "PUT",
    body,
    headers: idempotent(),
  });

export const createManualPrice = (body: CreateManualPriceRequest) =>
  clientApi<Schemas["FoodPriceCreatedResult"]>("/api/admin/prices/prices", {
    method: "POST",
    body,
    headers: idempotent(),
  });

/** Back to waiting, with the price the match stored taken out of the price book. */
export const undoPriceMatch = (id: string) =>
  clientApi<void>(`/api/admin/prices/aliases/${id}/undo`, {
    method: "POST",
    headers: idempotent(),
  });

/** Matches every waiting product whose name leaves no doubt. */
export const acceptClearPriceMatches = () =>
  clientApi<AcceptClearPriceMatchesResult>(
    "/api/admin/prices/aliases/accept-clear",
    { method: "POST", headers: idempotent() },
  );

export const deleteFoodPrice = (id: string) =>
  clientApi<void>(`/api/admin/prices/prices/${id}`, {
    method: "DELETE",
    headers: idempotent(),
  });

/** Adds the starter foods to the shared catalogue; safe to repeat. */
export const importStarterFoods = () =>
  clientApi<ImportStarterFoodsResult>(
    "/api/admin/prices/import-starter-foods",
    { method: "POST", headers: idempotent() },
  );

/** Writes the Addis Ababa staples as Estimated prices; answers the names it could not match. */
export const seedStaplePrices = () =>
  clientApi<SeedStaplePricesResult>("/api/admin/prices/seed-staples", {
    method: "POST",
    headers: idempotent(),
  });

export const acceptPriceReport = (id: string, note?: string) =>
  clientApi<void>(`/api/admin/prices/reports/${id}/accept`, {
    method: "POST",
    body: { note: note ?? null } satisfies Schemas["ResolvePriceReportRequest"],
    headers: idempotent(),
  });

export const rejectPriceReport = (id: string, note?: string) =>
  clientApi<void>(`/api/admin/prices/reports/${id}/reject`, {
    method: "POST",
    body: { note: note ?? null } satisfies Schemas["ResolvePriceReportRequest"],
    headers: idempotent(),
  });
