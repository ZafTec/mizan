"use client";

import type { FormState } from "@/helper/FormErrorHandler";
import { ErrorNote } from "@/components/ui/states";
import { type Goal, dateLabel } from "./GoalRecord";
import { goalTypeLabel } from "./fields";

/** A saved number as the API stored it, without a trailing ".0". */
const shown = (value: number | null | undefined) =>
  value === null || value === undefined
    ? null
    : Number(value).toLocaleString(undefined, { maximumFractionDigits: 1 });

/** The saved goal at a glance: the three figures a day is measured by. */
export function CurrentGoal({ goal }: { goal: Goal }) {
  const type = goalTypeLabel(goal.goalType);
  const macros = [
    goal.targetCarbsGrams != null && `${shown(goal.targetCarbsGrams)} g carbs`,
    goal.targetFatGrams != null && `${shown(goal.targetFatGrams)} g fat`,
  ].filter(Boolean);
  const facts = [
    {
      label: "Calories",
      value: shown(goal.targetCalories),
      unit: "kcal",
      note: type ? `${type} goal` : null,
    },
    {
      label: "Protein",
      value: shown(goal.targetProteinGrams),
      unit: "g",
      note: macros.length ? macros.join(" · ") : null,
    },
    {
      label: "Target weight",
      value: shown(goal.targetWeight),
      unit: goal.weightUnit === "lb" ? "lb" : "kg",
      note: goal.targetDate
        ? `By ${dateLabel(goal.targetDate)}`
        : goal.targetWeight == null
          ? "Not set"
          : null,
    },
  ];
  return (
    <section aria-label="Current goal" className="facts-strip mb-10">
      {facts.map((fact) => (
        <div key={fact.label} className="min-w-0">
          <p className="text-sm text-muted-foreground">{fact.label}</p>
          <p className="nutrition-value tabular-nums">
            {fact.value ?? "—"}
            {fact.value !== null && (
              <span className="text-sm font-normal text-muted-foreground">
                {" "}
                {fact.unit}
              </span>
            )}
          </p>
          {fact.note && (
            <p className="mt-1 truncate text-xs text-muted-foreground">
              {fact.note}
            </p>
          )}
        </div>
      ))}
    </section>
  );
}

/** The server's answer to a save: its hints, or why it failed. */
export function SaveResult({
  state,
  pending,
}: {
  state: FormState;
  pending: boolean;
}) {
  if (pending) return null;
  if (state.status === "error" && state.message) {
    return <ErrorNote>{state.message}</ErrorNote>;
  }
  if (state.status === "success" && state.warnings?.length) {
    return (
      <div className="border-l-2 border-(--rule-strong) py-1 pl-4 transition-opacity duration-medium ease-out starting:opacity-0">
        <p className="text-sm font-medium">Saved. Worth a second look:</p>
        <ul className="mt-2 space-y-1.5 text-sm text-muted-foreground">
          {state.warnings.map((warning) => (
            <li key={warning}>{warning}</li>
          ))}
        </ul>
      </div>
    );
  }
  return null;
}
