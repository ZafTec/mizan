"use client";

import { useState } from "react";
import { exerciseTrends } from "@/lib/log-trends";
import type { LogWorkout } from "@/data/log";
import { StrengthLine } from "@/components/charts";
import { LogEntryButton } from "@/components/logging/LogEntryButton";
import { Field } from "@/components/ui/field";
import { Select } from "@/components/ui/select";
import { EmptyState } from "@/components/ui/states";
import { ChartPanel, DataRows } from "./ChartPanel";

const METRICS = [
  { id: "estimatedMax", label: "Est. 1RM" },
  { id: "volume", label: "Volume" },
] as const;

export function StrengthTrend({ workouts }: { workouts: LogWorkout[] }) {
  const exercises = exerciseTrends(workouts);
  const [exerciseId, setExerciseId] = useState("");
  const [metric, setMetric] =
    useState<(typeof METRICS)[number]["id"]>("estimatedMax");
  const selected =
    exercises.find((exercise) => exercise.id === exerciseId) ?? exercises[0];
  const best = selected
    ? Math.max(...selected.points.map((point) => point[metric] ?? 0))
    : 0;

  return (
    <ChartPanel
      id="strength-trend"
      title="Strength"
      aside={
        <div
          role="group"
          aria-label="Strength metric"
          className="inline-flex rounded-[3px] bg-muted p-0.5"
        >
          {METRICS.map((option) => (
            <button
              key={option.id}
              type="button"
              aria-pressed={metric === option.id}
              onClick={() => setMetric(option.id)}
              className={`tap rounded-[2px] px-2.5 py-1 text-xs transition-colors ${
                metric === option.id
                  ? "bg-card font-semibold text-foreground"
                  : "font-medium text-muted-foreground hover:text-foreground"
              }`}
            >
              {option.label}
            </button>
          ))}
        </div>
      }
    >
      {selected ? (
        <>
          <div className="mb-2 flex flex-wrap items-center justify-between gap-2">
            <Field className="min-w-[180px]" label="Exercise" hideLabel>
              <Select
                id="trend-exercise"
                value={selected.id}
                onChange={setExerciseId}
                options={exercises.map((exercise) => ({
                  value: exercise.id,
                  label: exercise.name,
                }))}
              />
            </Field>
            {best > 0 && (
              <span className="tabular-nums text-xs font-semibold text-teal">
                Best: {Math.round(best * 10) / 10} kg
              </span>
            )}
          </div>
          <div className="h-44">
            <StrengthLine
              points={selected.points}
              metric={metric}
              best={best}
            />
          </div>
          <p className="mt-1 text-[11px] text-muted-foreground">
            Volume = weight × reps across completed sets. Est. 1RM uses Epley
            (≤12 reps).
          </p>
          <DataRows
            rows={selected.points}
            columns={[
              { key: "estimatedMax", label: "Estimated 1RM (kg)" },
              { key: "volume", label: "Volume (kg)" },
            ]}
          />
        </>
      ) : (
        <EmptyState
          action={
            <LogEntryButton kind="workout" className="text-link">
              Start a workout
            </LogEntryButton>
          }
        >
          Complete weighted sets to see strength progression here.
        </EmptyState>
      )}
    </ChartPanel>
  );
}
