import Form from "next/form";
import Link from "next/link";
import DirectionalTransition, {
  NAV_FORWARD,
  SharedTitle,
} from "@/components/motion/DirectionalTransition";
import IntentLink from "@/components/motion/IntentLink";
import { ChevronRight, Search } from "lucide-react";
import { getUserOptionalServer } from "@/helper/session";
import { serverApi } from "@/lib/api.server";
import type { RecipeDto } from "@/data/recipe";
import Pagination from "@/components/Pagination";
import { slugOf } from "@/lib/slug";
import RecipeSort from "./RecipeSort";
import { dayValue, filterValue } from "./filters";
import { EmptyState } from "@/components/ui/states";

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
  // What the field shows: the number the list used, else what was typed.
  const shown = (name: FilterName) =>
    active.find((filter) => filter.name === name)?.value ?? params[name] ?? "";
  const numberField = (filter: (typeof FILTERS)[number]) => (
    <label key={filter.name} className="text-sm">
      {filter.label} ({filter.unit})
      <input
        name={filter.name}
        type="text"
        inputMode="decimal"
        autoComplete="off"
        defaultValue={shown(filter.name)}
        className="input mt-1 w-full tabular-nums"
      />
    </label>
  );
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
          {user ? (
            // The one filled action; on a phone it spans the width under the title.
            <Link
              href="/recipes/add"
              className="btn-primary max-sm:flex! max-sm:w-full"
            >
              New recipe
            </Link>
          ) : (
            <Link
              href="/register"
              className="btn-primary max-sm:flex! max-sm:w-full"
            >
              Create an account
            </Link>
          )}
        </header>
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
        <Form
          action="/recipes"
          scroll={false}
          className="mb-8"
          data-testid="recipe-search"
        >
          {/* One row on a desktop: search, sort and the filters toggle (#327). */}
          <div className="flex flex-col gap-3 md:flex-row md:items-center">
            <div className="directory-search mb-0! md:max-w-none md:flex-1">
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
              <button type="submit" className="text-link min-w-11">
                Search
              </button>
            </div>
            <RecipeSort
              defaultValue={sort ?? ""}
              options={SORTS.map((option) => ({
                value: option.value,
                label: option.label,
              }))}
            />
          </div>
          {pinned && <input type="hidden" name="pinned" value="true" />}
          {/* Hick: the many narrowing fields wait behind one disclosure. */}
          <details className="group mt-3" open={active.length > 0}>
            <summary className="inline-flex min-h-11 list-none items-center gap-1.5 py-3 text-sm text-muted-foreground hover:text-foreground [&::-webkit-details-marker]:hidden">
              <ChevronRight
                size={15}
                strokeWidth={1.7}
                aria-hidden="true"
                className="transition-transform duration-fast group-open:rotate-90"
              />
              {active.length > 0
                ? `Filters · ${active.length} active`
                : "Filters"}
            </summary>
            <div className="mt-2 max-w-[520px] space-y-6">
              <fieldset className="grid grid-cols-2 gap-3">
                <legend className="mb-2 text-sm font-medium">
                  Per serving
                </legend>
                {FILTERS.filter((filter) => filter.name !== "maxMinutes").map(
                  numberField,
                )}
              </fieldset>
              <fieldset className="grid grid-cols-2 gap-3">
                <legend className="mb-2 text-sm font-medium">
                  Time and dates
                </legend>
                {FILTERS.filter((filter) => filter.name === "maxMinutes").map(
                  numberField,
                )}
                <span aria-hidden="true" />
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
              </fieldset>
              <p className="text-xs text-muted-foreground">
                Protein share is the part of the calories that comes from
                protein. Time is prep plus cook.
              </p>
              <div className="flex gap-4">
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
        </Form>
        {result.items.length ? (
          <ul className="border-t border-foreground">
            {result.items.map((recipe) => (
              <li key={recipe.id} className="border-b border-border">
                <IntentLink
                  href={`/recipes/${slugOf(recipe)}`}
                  transitionTypes={NAV_FORWARD}
                  className="flex min-h-14 items-center gap-4 px-1 py-5"
                >
                  <div className="min-w-0 flex-1">
                    <SharedTitle name={`recipe-title-${recipe.id}`}>
                      <h2 className="text-base!">{recipe.title}</h2>
                    </SharedTitle>
                    <p
                      className="mt-2 text-sm text-muted-foreground"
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
                  </div>
                  <ChevronRight
                    size={17}
                    strokeWidth={1.7}
                    aria-hidden="true"
                    className="shrink-0 text-muted-foreground"
                  />
                </IntentLink>
              </li>
            ))}
          </ul>
        ) : (
          <EmptyState
            level={2}
            title={
              narrowed
                ? "No recipes match your search"
                : pinned
                  ? "Your pinned recipes will appear here"
                  : "Your recipe collection starts with a meal"
            }
            action={
              narrowed && (
                <Link
                  href={pinned ? "/recipes?pinned=true" : "/recipes"}
                  className="btn-secondary"
                >
                  Clear search
                </Link>
              )
            }
          >
            {narrowed
              ? "Try another name, loosen a filter, or clear them all."
              : "Write one from ingredients with New recipe, or save any multi-item meal from Today."}
          </EmptyState>
        )}
        <Pagination
          currentPage={page}
          totalPages={result.totalPages}
          baseUrl={`/recipes${paging.size ? `?${paging}` : ""}`}
        />
        {result.items.length > 0 && user && (
          <p className="text-sm text-muted-foreground mt-6">
            Any multi-item meal on{" "}
            <Link href="/today" className="text-link">
              Today
            </Link>{" "}
            can be saved as a recipe too.
          </p>
        )}
      </div>
    </DirectionalTransition>
  );
}
