"use client";

import { useState } from "react";
import { useRouter } from "next/navigation";
import { logFood, type MealLogSuggestion } from "@/lib/api/meals";
import { publishLogFeedback } from "@/lib/log-feedback";
import type { GamificationFeedback } from "@/types/gamification";
import { formatMl } from "@/lib/api/hydration";
import { appToast } from "@/lib/toast";
import { formatMealType } from "@/lib/utils/mealType";
import { showLoggedToast } from "@/components/logging/loggedToast";
import { changeList } from "@/components/motion/changeList";

function amount(suggestion: MealLogSuggestion) {
  return suggestion.volumeMl != null
    ? formatMl(suggestion.volumeMl)
    : suggestion.grams != null
      ? `${Math.round(suggestion.grams * 10) / 10} g`
      : `${suggestion.servings ?? 1} ${suggestion.servings === 1 ? "serving" : "servings"}`;
}

/**
 * Today's quick row (#251): the person's usual items for the meal slot they are in. One tap logs the item at
 * the amount they last had, and a toast offers Undo and Edit.
 */
export default function QuickRow({
  date,
  mealType,
  items,
}: {
  date: string;
  mealType: string;
  items: MealLogSuggestion[];
}) {
  const router = useRouter();
  const [logging, setLogging] = useState<string | null>(null);
  if (!items.length) return null;
  const meal = formatMealType(mealType);

  async function log(suggestion: MealLogSuggestion, key: string) {
    setLogging(key);
    try {
      const food = suggestion.kind === "food";
      const result = await logFood({
        ...(food
          ? {
              foodId: suggestion.foodId,
              amountGrams: suggestion.grams,
              volumeMl: suggestion.volumeMl,
            }
          : {
              recipeId: suggestion.recipeId,
              servings: suggestion.servings ?? 1,
            }),
        entryDate: date,
        mealType,
      });
      publishLogFeedback(result as GamificationFeedback);
      const refresh = () => changeList(() => router.refresh());
      showLoggedToast(
        `Logged ${suggestion.name}, ${amount(suggestion)}`,
        [
          {
            id: result.id,
            groupId: result.groupId,
            name: suggestion.name,
            amountGrams: food ? suggestion.grams : null,
            servings: food ? undefined : (suggestion.servings ?? 1),
            volumeMl: suggestion.volumeMl,
            mealType,
            date,
          },
        ],
        refresh,
      );
      refresh();
    } catch (error) {
      appToast.error(error, `${suggestion.name} could not be logged.`);
    } finally {
      setLogging(null);
    }
  }

  return (
    <section aria-labelledby="quick-row-title" className="mb-8">
      <p id="quick-row-title" className="mb-2 text-sm font-semibold">
        Quick add to {meal}
      </p>
      <ul className="-mx-1 flex gap-2 overflow-x-auto px-1 pb-1">
        {items.map((suggestion) => {
          const key = `${suggestion.kind}-${suggestion.foodId ?? suggestion.recipeId}`;
          return (
            <li key={key} className="shrink-0">
              <button
                type="button"
                disabled={logging !== null}
                onClick={() => void log(suggestion, key)}
                className="flex min-h-11 items-center gap-2 rounded-sm border border-border px-3 text-sm whitespace-nowrap hover:bg-muted disabled:opacity-60"
              >
                <span aria-hidden="true" className="text-teal">
                  +
                </span>
                <span className="font-medium">
                  <span className="sr-only">Log </span>
                  {suggestion.name}
                </span>{" "}
                <span className="text-xs text-muted-foreground tabular-nums">
                  {logging === key ? "Logging…" : amount(suggestion)}
                  <span className="sr-only"> to {meal}</span>
                </span>
              </button>
            </li>
          );
        })}
      </ul>
    </section>
  );
}
