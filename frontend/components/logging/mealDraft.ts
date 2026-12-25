"use client";

import { useSyncExternalStore } from "react";
import type { NutritionPer100g } from "@/lib/api/food-photo";
import type { MealSelection } from "./logging";

/**
 * A food or drink the assistant proposed: its name, the amount the person confirms (grams, or ml of a drink; blank
 * when nobody knows how much was drunk), and its figures per 100 g. Water has none: it counts in hydration alone.
 */
export type ProposedItem = {
  key: string;
  idempotencyKey: string;
  name: string;
  grams: string;
  per100g: NutritionPer100g | null;
  drink?: boolean;
};

/** A food typed in by hand, with its nutrition for the amount eaten. */
export type ManualItem = {
  key: string;
  idempotencyKey: string;
  name: string;
  calories: number;
  proteinGrams: number;
  carbsGrams: number;
  fatGrams: number;
};

/**
 * A meal being built: its day and slot and every item in it. Closing the sheet keeps it in this browser, so it
 * can be resumed from Today or by opening the sheet again; logging or discarding it clears it.
 */
export type MealDraft = {
  date: string;
  mealType: string;
  selected: MealSelection[];
  proposed: ProposedItem[];
  manual: ManualItem[];
  updatedAt: number;
};

/** A draft older than this is dropped rather than offered. */
export const DRAFT_MAX_AGE_MS = 48 * 60 * 60 * 1000;

const KEY_PREFIX = "mizan:meal-draft:v1:";
const CHANGE_EVENT = "mizan:meal-draft";

export function draftItemCount(draft: MealDraft | null): number {
  return draft
    ? draft.selected.length + draft.proposed.length + draft.manual.length
    : 0;
}

function storageKey(userId: string) {
  return `${KEY_PREFIX}${userId}`;
}

function isDraft(value: unknown): value is MealDraft {
  const draft = value as MealDraft | null;
  return (
    !!draft &&
    typeof draft.date === "string" &&
    typeof draft.mealType === "string" &&
    Array.isArray(draft.selected) &&
    Array.isArray(draft.proposed) &&
    Array.isArray(draft.manual) &&
    typeof draft.updatedAt === "number"
  );
}

// useSyncExternalStore needs the same object for the same stored text.
let cache: { raw: string | null; draft: MealDraft | null } = {
  raw: null,
  draft: null,
};

export function readDraft(userId: string, now = Date.now()): MealDraft | null {
  if (typeof window === "undefined" || !userId) return null;
  let raw: string | null = null;
  try {
    raw = window.localStorage.getItem(storageKey(userId));
  } catch {
    return null;
  }
  if (raw === cache.raw) return cache.draft;
  let draft: MealDraft | null = null;
  try {
    const parsed: unknown = raw ? JSON.parse(raw) : null;
    draft =
      isDraft(parsed) &&
      now - parsed.updatedAt < DRAFT_MAX_AGE_MS &&
      draftItemCount(parsed) > 0
        ? parsed
        : null;
  } catch {
    draft = null;
  }
  cache = { raw, draft };
  return draft;
}

function announce() {
  window.dispatchEvent(new Event(CHANGE_EVENT));
}

/** Keeps the meal as it stands; an empty meal clears the draft. */
export function saveDraft(userId: string, draft: Omit<MealDraft, "updatedAt">) {
  if (typeof window === "undefined" || !userId) return;
  try {
    if (draftItemCount({ ...draft, updatedAt: 0 }) === 0)
      window.localStorage.removeItem(storageKey(userId));
    else
      window.localStorage.setItem(
        storageKey(userId),
        JSON.stringify({ ...draft, updatedAt: Date.now() }),
      );
  } catch {
    // A full or blocked storage loses the draft, not the meal on screen.
  }
  announce();
}

export function clearDraft(userId: string) {
  if (typeof window === "undefined" || !userId) return;
  try {
    window.localStorage.removeItem(storageKey(userId));
  } catch {
    // Nothing kept.
  }
  announce();
}

// While the logging sheet is open the draft is on screen in it, so nothing else offers it.
let sheetOpen = false;

/** The logging sheet opened or closed. */
export function markSheetOpen(open: boolean) {
  if (sheetOpen === open || typeof window === "undefined") return;
  sheetOpen = open;
  announce();
}

function subscribe(onChange: () => void) {
  const onStorage = (event: StorageEvent) => {
    if (event.key === null || event.key.startsWith(KEY_PREFIX)) onChange();
  };
  window.addEventListener(CHANGE_EVENT, onChange);
  window.addEventListener("storage", onStorage);
  return () => {
    window.removeEventListener(CHANGE_EVENT, onChange);
    window.removeEventListener("storage", onStorage);
  };
}

/**
 * The person's kept draft, live: it changes when the sheet saves it, and in another tab. Null while the
 * logging sheet is open, where the meal is already in view.
 */
export function useMealDraft(userId: string | undefined): MealDraft | null {
  return useSyncExternalStore(
    subscribe,
    () => (userId && !sheetOpen ? readDraft(userId) : null),
    () => null,
  );
}
