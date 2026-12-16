"use client";

import { useEffect, useState } from "react";
import { clientApi } from "@/lib/api.client";
import {
  foodItem,
  recipeItem,
  type FoodResult,
  type PickerItem,
  type RecipeResult,
} from "../logging";

export type SearchResult = {
  query: string;
  items: PickerItem[];
  error: string | null;
};

/** How long typing pauses before the add box searches. */
export const SEARCH_DELAY_MS = 180;

/**
 * Foods and recipes that match what is typed in the add box, recipes the person can log first. An empty query
 * searches nothing. A failed half (foods or recipes) still shows the other half and says so.
 */
export function useFoodSearch(query: string, attempt = 0) {
  const term = query.trim();
  const [result, setResult] = useState<SearchResult | null>(null);

  useEffect(() => {
    if (!term) return;
    let active = true;
    const timer = window.setTimeout(async () => {
      const params = new URLSearchParams({ SearchTerm: term, PageSize: "12" });
      const [foods, recipes] = await Promise.allSettled([
        clientApi<{ items: FoodResult[] }>(`/api/Foods/search?${params}`),
        clientApi<{ items: RecipeResult[] }>(
          `/api/Recipes?${params}&IncludePublic=true`,
        ),
      ]);
      if (!active) return;
      const failed = [foods, recipes].filter(
        (response) => response.status === "rejected",
      ).length;
      setResult({
        query: term,
        items: [
          ...(recipes.status === "fulfilled"
            ? (recipes.value.items ?? []).map((recipe) => recipeItem(recipe))
            : []),
          ...(foods.status === "fulfilled"
            ? (foods.value.items ?? []).map(foodItem)
            : []),
        ],
        error:
          failed === 2
            ? "Search is not answering. Try again, or add a custom food."
            : failed === 1
              ? "Some results could not load."
              : null,
      });
    }, SEARCH_DELAY_MS);
    return () => {
      active = false;
      window.clearTimeout(timer);
    };
  }, [term, attempt]);

  const current = term && result?.query === term ? result : null;
  return { result: current, loading: !!term && !current };
}
