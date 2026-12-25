"use client";

import { useMemo } from "react";
import { shiftDate } from "@/lib/log-date";
import type { DailyNutritionSummary } from "@/data/meal";
import { DailyBars } from "@/components/charts";
import { LogEntryButton } from "@/components/logging/LogEntryButton";
import { EmptyState } from "@/components/ui/states";
import { ChartPanel, DataRows } from "./ChartPanel";
import type { ChartTargets } from "./types";

/** Calories and protein a day, each on its own axis. */
export function NutritionTrends({
  nutrition,
  days,
  end,
  targets,
}: {
  nutrition: DailyNutritionSummary[];
  days: number;
  end: string;
  targets?: ChartTargets;
}) {
  const points = useMemo(
    () =>
      Array.from({ length: days }, (_, index) => {
        const date = shiftDate(end, index - days + 1);
        const entry = nutrition.find((day) => day.date.slice(0, 10) === date);
        return {
          date,
          calories: entry ? Math.round(entry.calories) : null,
          protein: entry ? Math.round(entry.protein) : null,
        };
      }),
    [nutrition, days, end],
  );
  const calories = targets?.calories;
  const protein = targets?.protein;

  return (
    <div className="grid grid-cols-1 gap-6 lg:grid-cols-2">
      <ChartPanel
        id="calories-trend"
        title="Calories (kcal)"
        aside={
          calories
            ? `Target: ${calories.toLocaleString()} kcal`
            : "Eaten each day"
        }
      >
        {nutrition.length ? (
          <>
            <div className="h-52">
              <DailyBars
                points={points}
                dataKey="calories"
                name="Calories (kcal)"
                target={calories}
                fill={(value) => ({
                  fill:
                    calories && value !== null && value > calories * 1.05
                      ? "var(--carbs)"
                      : "var(--foreground)",
                  fillOpacity: 0.88,
                })}
              />
            </div>
            <DataRows
              rows={points}
              columns={[{ key: "calories", label: "Calories (kcal)" }]}
            />
          </>
        ) : (
          <EmptyState
            action={
              <LogEntryButton kind="meal" className="text-link">
                Log a meal
              </LogEntryButton>
            }
          >
            Your calorie trend starts with a meal.
          </EmptyState>
        )}
      </ChartPanel>

      <ChartPanel
        id="protein-trend"
        title="Protein (g)"
        aside={protein ? `Target: ${protein} g` : "Eaten each day"}
      >
        {nutrition.length ? (
          <>
            <div className="h-52">
              <DailyBars
                points={points}
                dataKey="protein"
                name="Protein (g)"
                unit="g"
                target={protein}
                fill={(value) => ({
                  fill: "var(--protein)",
                  fillOpacity:
                    protein && value !== null && value < protein ? 0.45 : 1,
                })}
              />
            </div>
            <DataRows
              rows={points}
              columns={[{ key: "protein", label: "Protein (g)" }]}
            />
          </>
        ) : (
          <EmptyState>Log meals to see your protein each day.</EmptyState>
        )}
      </ChartPanel>
    </div>
  );
}
