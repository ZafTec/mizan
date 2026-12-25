"use client";

import Link from "next/link";
import type { MealPlanDetail, PlanDay } from "@/lib/api/mealPlans";

type Targets = MealPlanDetail["effectiveTargets"];

const TARGET_SOURCES: Record<string, string> = {
  goal: "from your goal",
  mode: "from the macro mode",
  derived: "from the macro mode",
  typed: "set on this plan",
};

/**
 * The day's totals against the targets the plan is held to: typed on the plan,
 * or taken from the goal or the macro mode (#219). Carbs is a ceiling, the rest
 * are targets. The API resolves every target; this only prints them.
 */
export function DayTotals({
  day,
  targets,
}: {
  day: PlanDay;
  targets: Targets;
}) {
  const rows = [
    {
      name: "Calories",
      value: day.totals.calories,
      target: targets.calories,
      unit: "kcal",
      ceiling: false,
    },
    {
      name: "Protein",
      value: day.totals.proteinGrams,
      target: targets.protein,
      unit: "g",
      ceiling: false,
    },
    {
      name: "Carbs",
      value: day.totals.carbsGrams,
      target: targets.maxCarbs,
      unit: "g",
      ceiling: true,
    },
    {
      name: "Fat",
      value: day.totals.fatGrams,
      target: targets.fat,
      unit: "g",
      ceiling: false,
    },
  ];
  // "Calories from your goal, protein from the macro mode."
  const bySource = new Map<string, string[]>();
  for (const row of rows) {
    const source = row.target.source;
    if (row.target.value == null || !source || !(source in TARGET_SOURCES))
      continue;
    const label = TARGET_SOURCES[source];
    bySource.set(label, [
      ...(bySource.get(label) ?? []),
      row.name.toLowerCase(),
    ]);
  }
  const sourceText = [...bySource]
    .map(([label, names]) => `${names.join(" and ")} ${label}`)
    .join(", ");
  return (
    <section aria-label="Day totals" className="space-y-2">
      {/* The day tabs above already end in a rule. */}
      <div className="nutrition-strip border-t-0! pt-0!">
        {rows.map((row) => (
          <div className="nutrition-readout" key={row.name}>
            <p className="text-sm text-muted-foreground">{row.name}</p>
            <p className="tabular-nums nutrition-value">
              {Math.round(row.value).toLocaleString()}
              <span className="text-sm font-normal text-muted-foreground">
                {" "}
                {row.target.value != null
                  ? `${row.ceiling ? "of max" : "/"} ${Math.round(row.target.value).toLocaleString()} `
                  : " "}
                {row.unit}
              </span>
            </p>
          </div>
        ))}
      </div>
      {targets.goalMissing ? (
        <p className="text-sm text-muted-foreground">
          This macro mode takes its targets from your goal, and you have none.{" "}
          <Link href="/goal" className="text-link">
            Set your targets
          </Link>
        </p>
      ) : sourceText ? (
        <p
          className="text-xs text-muted-foreground"
          data-testid="target-source"
        >
          {sourceText.charAt(0).toUpperCase() + sourceText.slice(1)}.
        </p>
      ) : null}
    </section>
  );
}
