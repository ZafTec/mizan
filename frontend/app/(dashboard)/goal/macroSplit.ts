"use client";

import { useEffect, useState } from "react";
import { clientApi } from "@/lib/api.client";
import type { components } from "@/types/api.generated";

type ApiSplit = components["schemas"]["MacroSplit"];

export type MacroKey = "protein" | "carbs" | "fat";
export const MACRO_ORDER: readonly MacroKey[] = ["protein", "carbs", "fat"];

export interface MacroSegment {
  key: MacroKey;
  grams: number | null;
  /** Share of the typed calories, as the API gave it, or null. */
  percent: number | null;
}

export interface MacroSplit {
  calories: number | null;
  segments: MacroSegment[];
  /** True when the three targets add up to more energy than the calories typed. */
  over: boolean;
}

type Grams = Record<MacroKey, number | null>;

/** The split as the bar draws it: the typed grams beside the API's shares. */
export function toSplit(
  calories: number | null,
  grams: Grams,
  shares: ApiSplit | null,
): MacroSplit {
  const usable = calories !== null && calories > 0 ? calories : null;
  // Without calories there is nothing to share; an answer from before is stale.
  const shown = usable === null ? null : shares;
  const percent: Record<MacroKey, number | null> = {
    protein: shown?.proteinPercent ?? null,
    carbs: shown?.carbsPercent ?? null,
    fat: shown?.fatPercent ?? null,
  };
  return {
    calories: usable,
    segments: MACRO_ORDER.map((key) => ({
      key,
      grams: grams[key],
      percent: percent[key],
    })),
    over: shown?.over ?? false,
  };
}

/**
 * The split of the calories typed, from GET /api/Goals/split. The energy
 * factors live in the backend (GoalHints), so the page does no nutrition
 * arithmetic. A short wait after the last key keeps it to one call per pause;
 * the previous shares stay on the bar until the new ones arrive.
 */
export function useMacroSplit(calories: number | null, grams: Grams) {
  const [shares, setShares] = useState<ApiSplit | null>(null);
  const { protein, carbs, fat } = grams;

  useEffect(() => {
    if (calories === null || calories <= 0) return;
    const query = new URLSearchParams({
      calories: String(Math.round(calories)),
    });
    if (protein !== null) query.set("protein", String(protein));
    if (carbs !== null) query.set("carbs", String(carbs));
    if (fat !== null) query.set("fat", String(fat));
    let current = true;
    const timer = setTimeout(() => {
      clientApi<ApiSplit>(`/api/Goals/split?${query}`)
        .then((result) => current && setShares(result))
        .catch(() => current && setShares(null));
    }, 150);
    return () => {
      current = false;
      clearTimeout(timer);
    };
  }, [calories, protein, carbs, fat]);

  return toSplit(calories, grams, shares);
}

/**
 * The P/Cal hint the page has always given: grams of protein that make
 * `ratio` percent of the calories, at 4 kcal per gram.
 */
export function proteinForRatio(
  ratio: number | null,
  calories: number | null,
): number | null {
  if (ratio !== null && ratio > 0 && calories !== null && calories > 0) {
    return Math.round(((ratio / 100) * calories) / 4);
  }
  return null;
}
