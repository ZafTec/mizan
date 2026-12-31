"use client";

import { useEffect, useState } from "react";
import { clientApi } from "@/lib/api.client";
import type { components } from "@/types/api.generated";

/** The activity levels the API knows, as the form names them. */
export const ACTIVITY_LABELS = {
  sedentary: "Sedentary (desk job, little/no exercise)",
  light: "Light (exercise 1–3 days/week)",
  moderate: "Moderate (exercise 3–5 days/week)",
  active: "Active (hard exercise 6–7 days/week)",
  extra: "Extra active (very hard exercise + physical job)",
} as const;

export type ActivityKey = keyof typeof ACTIVITY_LABELS;

type EstimateInput = components["schemas"]["EnergyEstimateInput"];
type EstimateResult = components["schemas"]["EnergyEstimateResult"];

export type CalorieEstimate =
  | { state: "incomplete" | "pending" | "impossible" | "failed" }
  | { state: "ready"; calories: number };

/**
 * The calorie estimate for what was typed, from POST /api/Goals/estimate. The
 * formula lives in the backend (EnergyEstimate). An answer counts only for the
 * input it was asked with, so the page never offers a number that belongs to an
 * earlier entry.
 */
export function useCalorieEstimate(input: EstimateInput): CalorieEstimate {
  const [answer, setAnswer] = useState<{
    body: string;
    estimate: CalorieEstimate;
  } | null>(null);
  const body = JSON.stringify(input);
  const complete =
    input.age !== null &&
    input.weight !== null &&
    (input.heightCm !== null || input.heightFeet !== null);

  useEffect(() => {
    if (!complete) return;
    let current = true;
    const settle = (estimate: CalorieEstimate) => {
      if (current) setAnswer({ body, estimate });
    };
    const timer = setTimeout(() => {
      clientApi<EstimateResult>("/api/Goals/estimate", {
        method: "POST",
        body: JSON.parse(body) as EstimateInput,
      })
        .then(({ caloriesPerDay }) =>
          settle(
            caloriesPerDay == null
              ? { state: "impossible" }
              : { state: "ready", calories: caloriesPerDay },
          ),
        )
        .catch(() => settle({ state: "failed" }));
    }, 150);
    return () => {
      current = false;
      clearTimeout(timer);
    };
  }, [body, complete]);

  if (!complete) return { state: "incomplete" };
  return answer?.body === body ? answer.estimate : { state: "pending" };
}
