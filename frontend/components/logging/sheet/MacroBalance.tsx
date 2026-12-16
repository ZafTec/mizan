"use client";

import type { MealPreviewResult } from "@/lib/api/meals";

const tenth = (value: number) => Math.round(value * 10) / 10;

/** "Leaves 435 kcal and 0 g protein", "2 g protein over", from what the server says is left after the meal. */
function leftLine(preview: MealPreviewResult): string | null {
  const left = preview.day?.leftAfterMeal;
  if (!left) return null;
  const parts: string[] = [];
  if (left.calories != null)
    parts.push(
      left.calories < 0
        ? `${Math.round(-left.calories).toLocaleString()} kcal over`
        : `${Math.round(left.calories).toLocaleString()} kcal left`,
    );
  if (left.proteinGrams != null)
    parts.push(
      left.proteinGrams <= 0
        ? left.proteinGrams < 0
          ? `protein target passed by ${Math.round(-left.proteinGrams)} g`
          : "protein target reached"
        : `${Math.round(left.proteinGrams)} g protein to go`,
    );
  return parts.length ? `After this meal: ${parts.join(", ")}.` : null;
}

/**
 * The footer's balance (#249): the meal's protein, carbs and fat as shares of its energy, and what is left of
 * the day after it. Every figure is the preview API's.
 */
export default function MacroBalance({
  preview,
  count,
}: {
  preview: MealPreviewResult | null;
  count: number;
}) {
  if (count === 0)
    return (
      <p className="text-sm text-muted-foreground">
        Add food to build your meal.
      </p>
    );
  if (!preview)
    return (
      <p className="text-sm text-muted-foreground" aria-busy="true">
        Adding it up…
      </p>
    );
  const balance = preview.balance;
  const left = leftLine(preview);
  return (
    <div className="space-y-1.5" aria-live="polite" data-testid="macro-balance">
      <p className="text-sm">
        <span
          className="font-semibold tabular-nums"
          data-testid="meal-form-total"
        >
          {Math.round(preview.calories).toLocaleString()}
          {preview.complete ? "" : "+"} kcal
        </span>
        <span className="text-muted-foreground">
          {" "}
          · {count} {count === 1 ? "item" : "items"}
        </span>
      </p>
      {balance && (
        <div
          role="img"
          aria-label={`Energy from protein ${balance.protein}%, carbs ${balance.carbs}%, fat ${balance.fat}%`}
          className="flex h-1.5 w-full gap-0.5 overflow-hidden rounded-full"
        >
          <span
            className="h-full bg-chart-1"
            style={{ width: `${balance.protein}%` }}
          />
          <span
            className="h-full bg-chart-2"
            style={{ width: `${balance.carbs}%` }}
          />
          <span
            className="h-full bg-chart-3"
            style={{ width: `${balance.fat}%` }}
          />
        </div>
      )}
      <p className="text-xs text-muted-foreground tabular-nums">
        <span className="text-foreground">
          Protein {tenth(preview.proteinGrams)} g
        </span>
        {" · "}Carbs {tenth(preview.carbsGrams)} g{" · "}Fat{" "}
        {tenth(preview.fatGrams)} g
      </p>
      {left && <p className="text-xs text-muted-foreground">{left}</p>}
    </div>
  );
}
