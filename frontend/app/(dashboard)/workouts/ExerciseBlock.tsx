"use client";

import type { Dispatch } from "react";
import {
  type Tracking,
  type DraftExercise,
  type WorkoutDraftAction,
  type WeightScope,
  TRACKING_LABELS,
} from "@/lib/workouts/draft";
import { Select } from "@/components/ui/select";
import { COLUMNS, SetRow } from "./SetRow";

const HEADINGS: Record<Tracking, string[]> = {
  WeightReps: ["Weight (kg)", "Reps"],
  Reps: ["Reps"],
  Time: ["Time (s)"],
  Distance: ["Distance (km)", "Time (min)"],
};

export function ExerciseBlock({
  exercise,
  isLast,
  dispatch,
  weightScope,
  onWeightScope,
}: {
  exercise: DraftExercise;
  isLast: boolean;
  dispatch: Dispatch<WorkoutDraftAction>;
  weightScope: WeightScope;
  onWeightScope: (scope: WeightScope) => void;
}) {
  const tracking = exercise.tracking;
  const doneHere = exercise.sets.filter((set) => set.completedAt).length;
  return (
    <article
      className="border-t border-foreground/70"
      data-testid="workout-exercise"
    >
      <header className="flex flex-wrap items-center gap-3 py-4">
        <div className="min-w-0 flex-1">
          <h2 className="font-semibold">{exercise.name}</h2>
          <p className="text-xs text-muted-foreground tabular-nums">
            {[
              exercise.muscleGroup,
              `${doneHere} of ${exercise.sets.length} sets`,
            ]
              .filter(Boolean)
              .join(" · ")}
            {exercise.supersetWithNext ? " · superset with the next" : ""}
          </p>
        </div>
        {!isLast && (
          <button
            className={`btn-sm ${exercise.supersetWithNext ? "btn-primary" : "btn-ghost"}`}
            aria-pressed={exercise.supersetWithNext}
            onClick={() =>
              dispatch({ type: "toggle-superset", exerciseUid: exercise.uid })
            }
          >
            Superset
          </button>
        )}
        <button
          className="btn-ghost-destructive btn-sm"
          onClick={() =>
            dispatch({ type: "remove-exercise", exerciseUid: exercise.uid })
          }
        >
          Remove
        </button>
      </header>
      <div className="space-y-3">
        <div className="flex flex-wrap items-center justify-end gap-3">
          <label className="flex items-center gap-2 text-xs font-semibold text-muted-foreground">
            Track
            <Select
              className="w-auto text-sm font-normal"
              value={tracking}
              onChange={(next) =>
                dispatch({
                  type: "set-tracking",
                  exerciseUid: exercise.uid,
                  tracking: next as Tracking,
                })
              }
              options={(Object.keys(TRACKING_LABELS) as Tracking[]).map(
                (value) => ({ value, label: TRACKING_LABELS[value] }),
              )}
            />
          </label>
          {tracking === "WeightReps" && (
            <div className="flex items-center gap-2 text-xs font-semibold text-muted-foreground">
              <span>Apply weight to</span>
              <div
                role="group"
                aria-label="Apply weight scope"
                className="inline-flex rounded-[3px] bg-muted p-0.5 font-normal"
              >
                {(
                  [
                    { value: "set", label: "This" },
                    { value: "uncompleted", label: "Remaining" },
                    { value: "all", label: "All" },
                  ] as const
                ).map((option) => (
                  <button
                    key={option.value}
                    type="button"
                    aria-pressed={weightScope === option.value}
                    onClick={() => onWeightScope(option.value)}
                    className={`tap rounded-[2px] px-2.5 py-1 text-xs transition-colors ${
                      weightScope === option.value
                        ? "bg-card font-semibold text-foreground"
                        : "text-muted-foreground hover:text-foreground"
                    }`}
                  >
                    {option.label}
                  </button>
                ))}
              </div>
            </div>
          )}
        </div>
        <div
          className={`grid ${COLUMNS[tracking]} gap-2 px-2 text-xs font-semibold text-muted-foreground`}
        >
          <span>Set</span>
          {HEADINGS[tracking].map((heading) => (
            <span key={heading}>{heading}</span>
          ))}
          <span>Done</span>
        </div>
        {exercise.sets.map((set, index) => (
          <SetRow
            key={set.uid}
            exercise={exercise}
            set={set}
            index={index}
            dispatch={dispatch}
            weightScope={weightScope}
          />
        ))}
        <div className="flex flex-wrap gap-2">
          <button
            type="button"
            className="btn-secondary btn-sm"
            onClick={() =>
              dispatch({ type: "add-set", exerciseUid: exercise.uid })
            }
          >
            Add set
          </button>
          {tracking === "WeightReps" && exercise.sets.length > 0 && (
            <>
              <button
                type="button"
                className="btn-secondary btn-sm tabular-nums"
                onClick={() => {
                  const target =
                    exercise.sets.find((s) => !s.completedAt) ??
                    exercise.sets.at(-1)!;
                  dispatch({
                    type: "apply-weight",
                    exerciseUid: exercise.uid,
                    setUid: target.uid,
                    weightKg: Math.max(0, (target.weightKg ?? 0) - 2.5),
                    scope: weightScope,
                  });
                }}
              >
                −2.5 kg
              </button>
              <button
                type="button"
                className="btn-secondary btn-sm tabular-nums"
                onClick={() => {
                  const target =
                    exercise.sets.find((s) => !s.completedAt) ??
                    exercise.sets.at(-1)!;
                  dispatch({
                    type: "apply-weight",
                    exerciseUid: exercise.uid,
                    setUid: target.uid,
                    weightKg: Math.min(1000, (target.weightKg ?? 0) + 2.5),
                    scope: weightScope,
                  });
                }}
              >
                +2.5 kg
              </button>
            </>
          )}
          {exercise.sets.length > 1 && (
            <button
              className="btn-ghost-destructive btn-sm"
              onClick={() =>
                dispatch({
                  type: "remove-set",
                  exerciseUid: exercise.uid,
                  setUid: exercise.sets.at(-1)!.uid,
                })
              }
            >
              Remove last
            </button>
          )}
        </div>
        <input
          className="input"
          value={exercise.notes ?? ""}
          onChange={(event) =>
            dispatch({
              type: "set-exercise-notes",
              exerciseUid: exercise.uid,
              notes: event.target.value,
            })
          }
          placeholder="Exercise notes"
          aria-label={`Notes for ${exercise.name}`}
          maxLength={500}
        />
      </div>
    </article>
  );
}
