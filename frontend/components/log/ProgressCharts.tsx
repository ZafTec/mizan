"use client";

import { useMemo } from "react";
import { dailyWeightTrend } from "@/lib/log-trends";
import type { DailyNutritionRange } from "@/data/meal";
import type { BodyMeasurement } from "@/data/bodyMeasurement";
import type { LogWorkout } from "@/data/log";
import { NutritionTrends } from "./progress/NutritionTrends";
import { PeriodSummary } from "./progress/PeriodSummary";
import { StrengthTrend } from "./progress/StrengthTrend";
import { WeightTrend } from "./progress/WeightTrend";
import type { ChartTargets } from "./progress/types";

export default function ProgressCharts({
  range,
  measurements,
  workouts,
  days,
  end,
  targets,
}: {
  range: DailyNutritionRange;
  measurements: BodyMeasurement[];
  workouts: LogWorkout[];
  days: number;
  end: string;
  targets?: ChartTargets;
}) {
  const weightPoints = useMemo(() => {
    const raw = dailyWeightTrend(measurements);
    return raw.map((point, index) => {
      const window = raw.slice(Math.max(0, index - 6), index + 1);
      const avg =
        window.reduce((sum, item) => sum + item.weight, 0) / window.length;
      return {
        date: point.date,
        weight: point.weight,
        rollingAvg: Math.round(avg * 10) / 10,
      };
    });
  }, [measurements]);
  const loggedDays = range.days.length;

  return (
    <div className="space-y-8">
      <PeriodSummary
        range={range}
        weightPoints={weightPoints}
        workoutCount={workouts.length}
        days={days}
        targets={targets}
      />

      {loggedDays > 0 && loggedDays < 4 && (
        <p className="border-l-2 border-l-teal bg-surface-inset px-3.5 py-2.5 text-xs text-muted-foreground">
          Showing {loggedDays} logged {loggedDays === 1 ? "day" : "days"} in
          this {days}-day window. Keep logging to see clear patterns emerge.
        </p>
      )}

      <NutritionTrends
        nutrition={range.days}
        days={days}
        end={end}
        targets={targets}
      />
      <div className="grid grid-cols-1 gap-6 lg:grid-cols-2">
        <WeightTrend points={weightPoints} target={targets?.weight} />
        <StrengthTrend workouts={workouts} />
      </div>
    </div>
  );
}
