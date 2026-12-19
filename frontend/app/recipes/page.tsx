import Link from "next/link";
import DirectionalTransition, {
  NAV_FORWARD,
  SharedTitle,
} from "@/components/motion/DirectionalTransition";
import IntentLink from "@/components/motion/IntentLink";
import { ChevronRight, Search } from "lucide-react";
import { Select } from "@/components/ui/select";
import { getUserOptionalServer } from "@/helper/session";
import { serverApi } from "@/lib/api.server";
import type { RecipeDto } from "@/data/recipe";
import { LogEntryButton } from "@/components/logging/LogEntryButton";
import Pagination from "@/components/Pagination";
import { slugOf } from "@/lib/slug";

export const metadata = {
  title: "Recipes · Mizan",
  description: "Saved meals, ready to log again.",
};

/** The sorts the API offers (#242), as the page names them. */
const SORTS = [
  { value: "", label: "Pinned and recent" },
  { value: "protein", label: "Most protein" },
  { value: "proteinCalorieRatio", label: "Most protein per calorie" },
  { value: "calories", label: "Fewest calories" },
  { value: "carbs", label: "Fewest carbs" },
  { value: "fat", label: "Least fat" },
  { value: "totalTime", label: "Quickest" },
  { value: "frequent", label: "Most logged" },
  { value: "createdAt", label: "Newest" },
  { value: "updatedAt", label: "Recently edited" },
  { value: "title", label: "Name" },
] as const;

/** Each filter: the page's own parameter, the API's, and the field's words. */
const FILTERS = [
  {
    name: "minProtein",
    api: "MinProtein",
    label: "Protein at least",
    unit: "g",
  },
  {
    name: "maxCalories",
    api: "MaxCalories",
    label: "Calories at most",
    unit: "kcal",
  },
  {
    name: "minCalories",
    api: "MinCalories",
    label: "Calories at least",
    unit: "kcal",
  },
  { name: "maxCarbs", api: "MaxCarbs", label: "Carbs at most", unit: "g" },
  { name: "maxFat", api: "MaxFat", label: "Fat at most", unit: "g" },
  {
    name: "minProteinShare",
    api: "MinProteinCalorieRatio",
    label: "Protein share at least",
    unit: "% kcal",
  },
  {
    name: "maxMinutes",
    api: "MaxTotalMinutes",
    label: "Time at most",
    unit: "min",
  },
] as const;

/** Day filters (#243): the first and last day added or edited, both included. */
const DATE_FILTERS = [
  { name: "addedFrom", api: "AddedFrom", label: "Added from" },
  { name: "addedTo", api: "AddedTo", label: "Added to" },
  { name: "editedFrom", api: "EditedFrom", label: "Edited from" },
  { name: "editedTo", api: "EditedTo", label: "Edited to" },
] as const;

type FilterName =
  (typeof FILTERS)[number]["name"] | (typeof DATE_FILTERS)[number]["name"];
type RecipeSearchParams = Partial<Record<FilterName, string>> & {
  search?: string;
  page?: string;
  pinned?: string;
  sort?: string;
};

/** A day typed into a date filter, as YYYY-MM-DD, or null. */
function dayValue(raw: string | undefined): string | null {
  return raw && /^\d{4}-\d{2}-\d{2}$/.test(raw) ? raw : null;
}

/** A non-negative number typed into a filter, or null. */
function filterValue(raw: string | undefined): string | null {
  if (!raw?.trim()) return null;
  const value = Number(raw);
  return Number.isFinite(value) && value >= 0 ? String(value) : null;
}

function totalMinutes(recipe: RecipeDto): number | null {
  if (recipe.prepTimeMinutes == null && recipe.cookTimeMinutes == null)
    return null;
  return (recipe.prepTimeMinutes ?? 0) + (recipe.cookTimeMinutes ?? 0);
}

export default async function RecipesPage({
  searchParams,
}: {
  searchParams: Promise<RecipeSearchParams>;
}) {
  const [params, user] = await Promise.all([
    searchParams,
    getUserOptionalServer(),
  ]);
  const page = Math.max(1, Math.floor(Number(params.page) || 1));
  const pinned = params.pinned === "true";
  const sort = SORTS.some((s) => s.value === params.sort) ? params.sort : "";
  const query = new URLSearchParams({
    SearchTerm: params.search || "",
    Page: String(page),
    PageSize: "12",
    IncludePublic: "true",
    FavoritesOnly: String(pinned),
  });
  if (sort) query.set("SortBy", sort);
  if (sort === "title") query.set("SortOrder", "asc");
  if (sort === "createdAt" || sort === "updatedAt")
    query.set("SortOrder", "desc");
  const active = [
    ...FILTERS.flatMap((filter) => {
      const value = filterValue(params[filter.name]);
      return value === null ? [] : [{ ...filter, value }];
    }),
    ...DATE_FILTERS.flatMap((filter) => {
      const value = dayValue(params[filter.name]);
      return value === null ? [] : [{ ...filter, value }];
    }),
  ];
  for (const filter of active) query.set(filter.api, filter.value);
  const result = await serverApi<{
    items: RecipeDto[];
    totalPages: number;
    totalCount: number;
  }>(`/api/Recipes?${query}`, { requireAuth: pinned });
  const paging = new URLSearchParams();
  if (params.search) paging.set("search", params.search);
  if (pinned) paging.set("pinned", "true");
  if (sort) paging.set("sort", sort);
  for (const filter of active) paging.set(filter.name, filter.value);
  const narrowed = Boolean(params.search) || active.length > 0;
  return (
    <DirectionalTransition>
      <div className="log-page" data-testid="recipe-list">
        <header className="log-page-header">
          <div>
            <h1>Recipes</h1>
            <p className="text-muted-foreground mt-2">
              Meals worth making again.
            </p>
          </div>
          {user && (
            <Link href="/recipes/add" className="btn-primary">
              New recipe
            </Link>
          )}
        </header>
        <form action="/recipes" className="mb-8" data-testid="recipe-search">
          <div className="directory-search mb-3!">
            <Search size={18} aria-hidden="true" />
            <label htmlFor="recipe-search" className="sr-only">
              Search recipes
            </label>
            <input
              id="recipe-search"
              name="search"
              defaultValue={params.search}
              placeholder="Search by name or ingredient…"
              type="search"
            />
            <button type="submit" className="text-link">
              Search
            </button>
          </div>
          {pinned && <input type="hidden" name="pinned" value="true" />}
          <details open={active.length > 0 || Boolean(sort)}>
            <summary className="cursor-pointer text-sm text-muted-foreground">
              Sort and filter
              {active.length > 0 && ` · ${active.length} on`}
            </summary>
            <div className="mt-3 grid max-w-[520px] grid-cols-2 gap-3">
              <div className="col-span-2 text-sm">
                <label htmlFor="recipe-sort" className="block mb-1">
                  Sort by
                </label>
                <Select
                  id="recipe-sort"
                  name="sort"
                  defaultValue={sort}
                  options={SORTS.map((option) => ({
                    value: option.value,
                    label: option.label,
                  }))}
                />
              </div>
              {FILTERS.map((filter) => (
                <label key={filter.name} className="text-sm">
                  {filter.label} ({filter.unit})
                  <input
                    name={filter.name}
                    type="number"
                    min={0}
                    step="any"
                    inputMode="decimal"
                    defaultValue={params[filter.name] ?? ""}
                    className="input mt-1 w-full"
                  />
                </label>
              ))}
              {DATE_FILTERS.map((filter) => (
                <label key={filter.name} className="text-sm">
                  {filter.label}
                  <input
                    name={filter.name}
                    type="date"
                    defaultValue={params[filter.name] ?? ""}
                    className="input mt-1 w-full"
                  />
                </label>
              ))}
              <p className="col-span-2 text-xs text-muted-foreground">
                Amounts are per serving. Protein share is the part of the
                calories that comes from protein. Time is prep plus cook.
              </p>
              <div className="col-span-2 flex gap-4">
                <button type="submit" className="btn-secondary min-h-11">
                  Apply
                </button>
                {narrowed && (
                  <Link
                    href={pinned ? "/recipes?pinned=true" : "/recipes"}
                    className="text-link self-center"
                  >
                    Clear all
                  </Link>
                )}
              </div>
            </div>
          </details>
        </form>
        {user && (
          <nav aria-label="Recipe filter" className="period-tabs">
            <Link href="/recipes" aria-current={!pinned ? "page" : undefined}>
              All recipes
            </Link>
            <Link
              href="/recipes?pinned=true"
              aria-current={pinned ? "page" : undefined}
            >
              Pinned
            </Link>
          </nav>
        )}
        {result.items.length ? (
          <div className="border-t border-foreground">
            {result.items.map((recipe) => (
              <article
                className="flex items-center gap-6 border-b border-border px-1 py-6"
                key={recipe.id}
              >
                <IntentLink
                  href={`/recipes/${slugOf(recipe)}`}
                  transitionTypes={NAV_FORWARD}
                  className="min-w-0 flex-1"
                >
                  <SharedTitle name={`recipe-title-${recipe.id}`}>
                    <h2 className="text-base!">{recipe.title}</h2>
                  </SharedTitle>
                  <p
                    className="text-muted-foreground text-sm mt-2"
                    data-testid="recipe-facts"
                  >
                    {[
                      recipe.nutrition?.caloriesPerServing != null
                        ? `${Math.round(recipe.nutrition.caloriesPerServing)} kcal · ${Math.round(recipe.nutrition.proteinGrams ?? 0)} g protein · ${Math.round(recipe.nutrition.carbsGrams ?? 0)} g carbs · ${Math.round(recipe.nutrition.fatGrams ?? 0)} g fat per serving`
                        : "View ingredients and nutrition",
                      recipe.nutrition?.proteinCalorieRatio
                        ? `${Math.round(recipe.nutrition.proteinCalorieRatio)}% of calories from protein`
                        : null,
                      totalMinutes(recipe) != null
                        ? `${totalMinutes(recipe)} min`
                        : null,
                    ]
                      .filter(Boolean)
                      .join(" · ")}
                  </p>
                </IntentLink>
                <IntentLink
                  href={`/recipes/${slugOf(recipe)}`}
                  transitionTypes={NAV_FORWARD}
                  className="icon-button"
                  aria-label={`View ${recipe.title}`}
                >
                  <ChevronRight size={17} aria-hidden="true" />
                </IntentLink>
              </article>
            ))}
          </div>
        ) : (
          <div className="log-empty">
            <h2>
              {narrowed
                ? "No recipes match your search"
                : pinned
                  ? "Your pinned recipes will appear here"
                  : "Your recipe collection starts with a meal"}
            </h2>
            <p className="text-muted-foreground mt-3 max-w-lg text-sm">
              {narrowed
                ? "Try another name, loosen a filter, or clear them all."
                : "Create one from ingredients, or save any multi-item meal from Today."}
            </p>
            <Link
              href={narrowed ? "/recipes" : user ? "/recipes/add" : "/register"}
              className="btn-secondary mt-5"
            >
              {narrowed
                ? "Clear search"
                : user
                  ? "New recipe"
                  : "Create an account"}
            </Link>
          </div>
        )}
        <Pagination
          currentPage={page}
          totalPages={result.totalPages}
          baseUrl={`/recipes${paging.size ? `?${paging}` : ""}`}
        />
        {result.items.length > 0 && user && (
          <p className="text-sm text-muted-foreground mt-6">
            You can also save any multi-item meal from{" "}
            <Link href="/today" className="text-link">
              Today
            </Link>{" "}
            or{" "}
            <Link href="/recipes/add" className="text-link">
              write a new recipe
            </Link>
            .
          </p>
        )}
      </div>
    </DirectionalTransition>
  );
}
