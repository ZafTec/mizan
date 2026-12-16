"use client";

import {
  useEffect,
  useId,
  useRef,
  useState,
  type FormEvent,
  type KeyboardEvent,
} from "react";
import { Plus } from "lucide-react";
import { clientApi } from "@/lib/api.client";
import {
  recipesThatFit,
  type MealLogSuggestion,
  type RecipeFitResult,
} from "@/lib/api/meals";
import {
  foodItem,
  recipeItem,
  type FoodResult,
  type PickerItem,
  type RecipeResult,
} from "../logging";

export type SheetTab = "quick" | "recipes" | "foods";
const TABS: { id: SheetTab; label: string }[] = [
  { id: "quick", label: "Quick" },
  { id: "recipes", label: "Recipes" },
  { id: "foods", label: "Foods" },
];

export type ManualFood = {
  name: string;
  calories: number;
  proteinGrams: number;
  carbsGrams: number;
  fatGrams: number;
};

type ListRow = {
  key: string;
  name: string;
  detail: string;
  badge?: string;
  onAdd: () => void;
};

function RowList({
  title,
  rows,
  disabled,
}: {
  title: string;
  rows: ListRow[];
  disabled?: boolean;
}) {
  if (!rows.length) return null;
  return (
    <div role="group" aria-label={title}>
      <h3 className="mb-1 text-xs font-semibold tracking-wide text-muted-foreground uppercase">
        {title}
      </h3>
      <ul className="divide-y divide-border border-y border-border">
        {rows.map((row) => (
          <li key={row.key}>
            <button
              type="button"
              disabled={disabled}
              onClick={row.onAdd}
              aria-label={`Add ${row.name}`}
              className="flex min-h-14 w-full items-center gap-3 px-1 py-2 text-left transition-colors hover:bg-muted disabled:opacity-50"
            >
              <span className="min-w-0 flex-1">
                <span className="block truncate text-sm font-medium">
                  {row.name}
                </span>
                <span className="mt-0.5 block truncate text-xs text-muted-foreground tabular-nums">
                  {row.detail}
                </span>
              </span>
              {row.badge && (
                <span className="shrink-0 rounded-sm border border-border px-1.5 py-0.5 text-[11px] text-muted-foreground">
                  {row.badge}
                </span>
              )}
              <Plus
                aria-hidden="true"
                size={18}
                strokeWidth={1.7}
                className="shrink-0 text-brand-700 dark:text-brand-300"
              />
            </button>
          </li>
        ))}
      </ul>
    </div>
  );
}

const kcal = (value: number | null | undefined) =>
  value == null ? null : `${Math.round(value).toLocaleString()} kcal`;
const protein = (value: number | null | undefined) =>
  value == null ? null : `${Math.round(value)} g protein`;
const join = (...parts: (string | null | undefined)[]) =>
  parts.filter(Boolean).join(" · ");

export function suggestionAmount(suggestion: MealLogSuggestion): string {
  return suggestion.grams != null
    ? `${Math.round(suggestion.grams * 10) / 10} g`
    : `${suggestion.servings ?? 1} ${suggestion.servings === 1 ? "serving" : "servings"}`;
}

/**
 * Where food is found when the add box is empty (#245): the person's usual items for this slot, their recipes
 * (the ones that fit what is left of the day first) and foods, with a custom food at the end of Foods.
 */
export default function SheetTabs({
  tab,
  onTabChange: setTab,
  date,
  mealType,
  quick,
  quickLoaded,
  disabled,
  onAddSuggestion,
  onAddItem,
  onAddManual,
}: {
  /** The open tab; the sheet holds it, so a search in the add box returns to the same tab. */
  tab: SheetTab;
  onTabChange: (tab: SheetTab) => void;
  date: string;
  mealType: string;
  quick: MealLogSuggestion[];
  quickLoaded: boolean;
  disabled?: boolean;
  onAddSuggestion: (suggestion: MealLogSuggestion) => void;
  onAddItem: (item: PickerItem) => void;
  onAddManual: (food: ManualFood) => void;
}) {
  const id = useId();
  const tabRefs = useRef<Record<SheetTab, HTMLButtonElement | null>>({
    quick: null,
    recipes: null,
    foods: null,
  });

  function onKeyDown(event: KeyboardEvent) {
    const index = TABS.findIndex((item) => item.id === tab);
    const next =
      event.key === "ArrowRight"
        ? TABS[(index + 1) % TABS.length]
        : event.key === "ArrowLeft"
          ? TABS[(index - 1 + TABS.length) % TABS.length]
          : event.key === "Home"
            ? TABS[0]
            : event.key === "End"
              ? TABS[TABS.length - 1]
              : null;
    if (!next) return;
    event.preventDefault();
    setTab(next.id);
    tabRefs.current[next.id]?.focus();
  }

  return (
    <div className="space-y-4">
      <div
        role="tablist"
        aria-label="Find food"
        onKeyDown={onKeyDown}
        className="grid grid-cols-3 gap-1 rounded-sm bg-muted p-1"
      >
        {TABS.map((item) => (
          <button
            key={item.id}
            ref={(node) => {
              tabRefs.current[item.id] = node;
            }}
            type="button"
            role="tab"
            id={`${id}-tab-${item.id}`}
            aria-selected={tab === item.id}
            aria-controls={`${id}-panel-${item.id}`}
            tabIndex={tab === item.id ? 0 : -1}
            onClick={() => setTab(item.id)}
            className={`min-h-11 rounded-sm text-sm font-medium transition-colors ${
              tab === item.id
                ? "bg-background text-foreground"
                : "text-muted-foreground hover:text-foreground"
            }`}
          >
            {item.label}
          </button>
        ))}
      </div>
      <div
        role="tabpanel"
        id={`${id}-panel-${tab}`}
        aria-labelledby={`${id}-tab-${tab}`}
        tabIndex={0}
        className="space-y-5 outline-none"
      >
        {tab === "quick" && (
          <QuickPanel
            quick={quick}
            loaded={quickLoaded}
            mealType={mealType}
            disabled={disabled}
            onAdd={onAddSuggestion}
          />
        )}
        {tab === "recipes" && (
          <RecipesPanel date={date} disabled={disabled} onAdd={onAddItem} />
        )}
        {tab === "foods" && (
          <FoodsPanel
            disabled={disabled}
            onAdd={onAddItem}
            onAddManual={onAddManual}
          />
        )}
      </div>
    </div>
  );
}

function QuickPanel({
  quick,
  loaded,
  mealType,
  disabled,
  onAdd,
}: {
  quick: MealLogSuggestion[];
  loaded: boolean;
  mealType: string;
  disabled?: boolean;
  onAdd: (suggestion: MealLogSuggestion) => void;
}) {
  if (!loaded)
    return (
      <ul
        aria-hidden="true"
        className="divide-y divide-border border-y border-border"
      >
        {[1, 2, 3].map((row) => (
          <li key={row} className="flex h-14 items-center px-1">
            <span className="h-3 w-1/2 rounded-sm bg-muted" />
          </li>
        ))}
      </ul>
    );
  if (!quick.length)
    return (
      <p className="py-4 text-sm text-muted-foreground">
        What you usually have for {mealType.toLowerCase()} shows here once you
        have logged a few meals. Search above, or pick a recipe.
      </p>
    );
  return (
    <RowList
      title={`Your usual ${mealType.toLowerCase()}`}
      disabled={disabled}
      rows={quick.map((suggestion) => ({
        key: `${suggestion.kind}-${suggestion.foodId ?? suggestion.recipeId}`,
        name: suggestion.name,
        detail: join(
          suggestionAmount(suggestion),
          kcal(suggestion.calories),
          protein(suggestion.proteinGrams),
        ),
        onAdd: () => onAdd(suggestion),
      }))}
    />
  );
}

function RecipesPanel({
  date,
  disabled,
  onAdd,
}: {
  date: string;
  disabled?: boolean;
  onAdd: (item: PickerItem) => void;
}) {
  const [fit, setFit] = useState<RecipeFitResult | null>(null);
  const [lists, setLists] = useState<{
    favorites: RecipeResult[];
    frequent: RecipeResult[];
    all: RecipeResult[];
  } | null>(null);
  const [failed, setFailed] = useState(false);
  const [attempt, setAttempt] = useState(0);

  useEffect(() => {
    let active = true;
    Promise.allSettled([
      recipesThatFit(date, 3),
      clientApi<{ items: RecipeResult[] }>(
        "/api/Recipes?FavoritesOnly=true&PageSize=20",
      ),
      clientApi<{ items: RecipeResult[] }>(
        "/api/Recipes?SortBy=frequent&PageSize=10",
      ),
      clientApi<{ items: RecipeResult[] }>("/api/Recipes?PageSize=30"),
    ]).then(([ranked, favorites, frequent, all]) => {
      if (!active) return;
      setFit(ranked.status === "fulfilled" ? ranked.value : null);
      const items = (
        result: PromiseSettledResult<{ items: RecipeResult[] }>,
      ) => (result.status === "fulfilled" ? (result.value.items ?? []) : []);
      setLists({
        favorites: items(favorites),
        frequent: items(frequent),
        all: items(all),
      });
      setFailed(
        [favorites, frequent, all].every(
          (result) => result.status === "rejected",
        ),
      );
    });
    return () => {
      active = false;
    };
  }, [date, attempt]);

  if (failed)
    return (
      <div
        role="alert"
        className="flex items-start justify-between gap-3 text-sm text-burnt-peach-700 dark:text-burnt-peach-300"
      >
        <p>Recipes could not load.</p>
        <button
          type="button"
          className="min-h-11 shrink-0 underline underline-offset-4"
          onClick={() => {
            setFailed(false);
            setLists(null);
            setAttempt((value) => value + 1);
          }}
        >
          Try again
        </button>
      </div>
    );
  if (!lists)
    return (
      <ul
        aria-hidden="true"
        className="divide-y divide-border border-y border-border"
      >
        {[1, 2, 3].map((row) => (
          <li key={row} className="flex h-14 items-center px-1">
            <span className="h-3 w-1/2 rounded-sm bg-muted" />
          </li>
        ))}
      </ul>
    );

  const shown = new Set<string>();
  const take = (recipes: RecipeResult[]) =>
    recipes.filter((recipe) => !shown.has(recipe.id) && shown.add(recipe.id));
  const fitting = (fit?.recipes ?? []).filter(
    (item) => !shown.has(item.recipeId) && shown.add(item.recipeId),
  );
  const favorites = take(lists.favorites);
  const frequent = take(lists.frequent);
  const all = take(lists.all);
  const row = (recipe: RecipeResult): ListRow => ({
    key: recipe.id,
    name: recipe.title,
    detail: join(
      recipe.nutrition?.caloriesPerServing == null
        ? "Nutrition unknown"
        : `${kcal(recipe.nutrition.caloriesPerServing)} / serving`,
      protein(recipe.nutrition?.proteinGrams),
    ),
    onAdd: () => onAdd(recipeItem(recipe)),
  });

  if (!fitting.length && !favorites.length && !frequent.length && !all.length)
    return (
      <p className="py-4 text-sm text-muted-foreground">
        You have no recipes yet. Save a meal as a recipe to find it here.
      </p>
    );

  return (
    <>
      <RowList
        title="Fits what is left"
        disabled={disabled}
        rows={fitting.map((item) => ({
          key: item.recipeId,
          name: item.title,
          detail: join(
            `${kcal(item.calories)} / serving`,
            protein(item.protein),
            item.caloriesLeftAfter == null
              ? null
              : item.caloriesLeftAfter < 0
                ? `${Math.round(-item.caloriesLeftAfter)} kcal over`
                : `leaves ${Math.round(item.caloriesLeftAfter)} kcal`,
          ),
          badge: item.overTarget ? "Over a limit" : "Fits",
          onAdd: () =>
            onAdd(
              recipeItem({
                id: item.recipeId,
                title: item.title,
                nutrition: {
                  caloriesPerServing: item.calories,
                  proteinGrams: item.protein,
                  carbsGrams: item.carbs,
                  fatGrams: item.fat,
                },
              }),
            ),
        }))}
      />
      <RowList
        title="Favorites"
        disabled={disabled}
        rows={favorites.map(row)}
      />
      <RowList
        title="Often logged"
        disabled={disabled}
        rows={frequent.map(row)}
      />
      <RowList title="All recipes" disabled={disabled} rows={all.map(row)} />
    </>
  );
}

function FoodsPanel({
  disabled,
  onAdd,
  onAddManual,
}: {
  disabled?: boolean;
  onAdd: (item: PickerItem) => void;
  onAddManual: (food: ManualFood) => void;
}) {
  const id = useId();
  const [foods, setFoods] = useState<FoodResult[] | null>(null);
  const [failed, setFailed] = useState(false);
  const [manualOpen, setManualOpen] = useState(false);

  useEffect(() => {
    let active = true;
    clientApi<{ items: FoodResult[] }>("/api/Foods/search?PageSize=20")
      .then((result) => {
        if (active) setFoods(result.items ?? []);
      })
      .catch(() => {
        if (active) {
          setFoods([]);
          setFailed(true);
        }
      });
    return () => {
      active = false;
    };
  }, []);

  function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    const form = new FormData(event.currentTarget);
    onAddManual({
      name: String(form.get("name")).trim(),
      calories: Number(form.get("calories")),
      proteinGrams: Number(form.get("proteinGrams")),
      carbsGrams: Number(form.get("carbsGrams")),
      fatGrams: Number(form.get("fatGrams")),
    });
    setManualOpen(false);
  }

  return (
    <>
      {failed && (
        <p
          role="alert"
          className="text-sm text-burnt-peach-700 dark:text-burnt-peach-300"
        >
          Foods could not load. Search above, or add a custom food.
        </p>
      )}
      {foods === null ? (
        <ul
          aria-hidden="true"
          className="divide-y divide-border border-y border-border"
        >
          {[1, 2, 3].map((row) => (
            <li key={row} className="flex h-14 items-center px-1">
              <span className="h-3 w-1/2 rounded-sm bg-muted" />
            </li>
          ))}
        </ul>
      ) : (
        <RowList
          title="Foods"
          disabled={disabled}
          rows={foods.map((food) => {
            const item = foodItem(food);
            return {
              key: food.id,
              name: food.name,
              detail: join(
                food.brand,
                `${item.servingSize} g`,
                `${kcal(food.caloriesPer100g)} per 100 g`,
              ),
              onAdd: () => onAdd(item),
            };
          })}
        />
      )}
      <div>
        <button
          type="button"
          disabled={disabled}
          aria-expanded={manualOpen}
          aria-controls={`${id}-manual`}
          onClick={() => setManualOpen((value) => !value)}
          className="flex min-h-11 items-center text-sm font-medium text-brand-700 underline-offset-4 hover:underline dark:text-brand-300"
        >
          {manualOpen ? "Close custom food" : "Add a custom food"}
        </button>
        {manualOpen && (
          <form
            id={`${id}-manual`}
            onSubmit={submit}
            className="mt-2 space-y-4 border-y border-border py-4"
          >
            <p className="text-sm text-muted-foreground">
              Enter the nutrition for the amount you ate.
            </p>
            <div className="space-y-1.5">
              <label
                htmlFor={`${id}-name`}
                className="block text-sm font-medium"
              >
                Food name
              </label>
              <input
                id={`${id}-name`}
                name="name"
                autoComplete="off"
                required
                maxLength={200}
                className="input min-h-11 w-full"
              />
            </div>
            <div className="grid grid-cols-2 gap-3">
              {(
                [
                  ["calories", "Calories (kcal)"],
                  ["proteinGrams", "Protein (g)"],
                  ["carbsGrams", "Carbs (g)"],
                  ["fatGrams", "Fat (g)"],
                ] as const
              ).map(([name, label]) => (
                <div key={name} className="space-y-1.5">
                  <label
                    htmlFor={`${id}-${name}`}
                    className="block text-sm font-medium"
                  >
                    {label}
                  </label>
                  <input
                    id={`${id}-${name}`}
                    name={name}
                    type="number"
                    min="0"
                    step="any"
                    inputMode="decimal"
                    required
                    className="input min-h-11 w-full"
                  />
                </div>
              ))}
            </div>
            <button type="submit" className="btn-secondary min-h-11 w-full">
              Add to meal
            </button>
          </form>
        )}
      </div>
    </>
  );
}
