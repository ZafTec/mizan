"use client";

import type { Dispatch } from "react";
import type {
  Tracking,
  DraftExercise,
  DraftSet,
  WorkoutDraftAction,
  WeightScope,
} from "@/lib/workouts/draft";

export const COLUMNS: Record<Tracking, string> = {
  WeightReps: "grid-cols-[2rem_1fr_1fr_2.75rem]",
  Reps: "grid-cols-[2rem_1fr_2.75rem]",
  Time: "grid-cols-[2rem_1fr_2.75rem]",
  Distance: "grid-cols-[2rem_1fr_1fr_2.75rem]",
};

export function SetRow({
  exercise,
  set,
  index,
  dispatch,
  weightScope,
}: {
  exercise: DraftExercise;
  set: DraftSet;
  index: number;
  dispatch: Dispatch<WorkoutDraftAction>;
  weightScope: WeightScope;
}) {
  const tracking = exercise.tracking;
  const number = index + 1;
  const patch = (value: Partial<DraftSet>) =>
    dispatch({
      type: "edit-set",
      exerciseUid: exercise.uid,
      setUid: set.uid,
      patch: value,
    });
  const repsInput = (
    <input
      aria-label={`Reps for set ${number}`}
      className="input !py-2 text-center"
      type="number"
      inputMode="numeric"
      min={0}
      max={1000}
      value={set.repsCompleted ?? set.targetReps ?? ""}
      onChange={(event) =>
        patch({
          repsCompleted: event.target.value
            ? Number(event.target.value)
            : undefined,
        })
      }
    />
  );
  return (
    <div
      className={`grid ${COLUMNS[tracking]} items-center gap-2 border-b border-border px-2 py-3 ${set.completedAt ? "bg-teal-soft" : ""}`}
    >
      <span className="text-center text-sm font-semibold text-muted-foreground">
        {number}
      </span>
      {tracking === "WeightReps" && (
        <>
          <input
            aria-label={`Weight (kg) for set ${number}`}
            className="input !py-2 text-center"
            type="number"
            inputMode="decimal"
            min={0}
            max={1000}
            step="0.5"
            value={set.weightKg ?? ""}
            onChange={(event) =>
              dispatch({
                type: "apply-weight",
                exerciseUid: exercise.uid,
                setUid: set.uid,
                weightKg:
                  event.target.value === ""
                    ? undefined
                    : Number(event.target.value),
                scope: weightScope,
              })
            }
          />
          {repsInput}
        </>
      )}
      {tracking === "Reps" && repsInput}
      {tracking === "Time" && (
        <input
          aria-label={`Seconds for set ${number}`}
          className="input !py-2 text-center"
          type="number"
          inputMode="numeric"
          min={0}
          max={86400}
          placeholder={set.targetSeconds ? String(set.targetSeconds) : "45"}
          value={set.durationSeconds ?? set.targetSeconds ?? ""}
          onChange={(event) =>
            patch({
              durationSeconds: event.target.value
                ? Number(event.target.value)
                : undefined,
            })
          }
        />
      )}
      {tracking === "Distance" && (
        <>
          <input
            aria-label={`Distance (km) for set ${number}`}
            className="input !py-2 text-center"
            type="number"
            inputMode="decimal"
            min={0}
            max={1000}
            step="0.01"
            value={
              (set.distanceMeters ?? set.targetDistanceMeters) !== undefined
                ? Number(
                    (
                      (set.distanceMeters ?? set.targetDistanceMeters)! / 1000
                    ).toFixed(3),
                  )
                : ""
            }
            onChange={(event) =>
              patch({
                distanceMeters: event.target.value
                  ? Math.round(Number(event.target.value) * 1000)
                  : undefined,
              })
            }
          />
          <input
            aria-label={`Minutes for set ${number}`}
            className="input !py-2 text-center"
            type="number"
            inputMode="decimal"
            min={0}
            max={1440}
            step="0.5"
            value={
              (set.durationSeconds ?? set.targetSeconds) !== undefined
                ? Number(
                    ((set.durationSeconds ?? set.targetSeconds)! / 60).toFixed(
                      2,
                    ),
                  )
                : ""
            }
            onChange={(event) =>
              patch({
                durationSeconds: event.target.value
                  ? Math.round(Number(event.target.value) * 60)
                  : undefined,
              })
            }
          />
        </>
      )}
      <button
        type="button"
        aria-label={`${set.completedAt ? "Undo" : "Complete"} set ${number}`}
        aria-pressed={Boolean(set.completedAt)}
        className={`transition-colors duration-instant ease-out active:scale-[0.985] flex h-11 w-11 items-center justify-center rounded-[3px] border ${
          set.completedAt
            ? "border-teal bg-teal text-background"
            : "border-input bg-card text-muted-foreground hover:border-foreground hover:text-foreground"
        }`}
        onClick={() =>
          dispatch({
            type: "toggle-done",
            exerciseUid: exercise.uid,
            setUid: set.uid,
            now: new Date().toISOString(),
          })
        }
      >
        <svg className="size-5" aria-hidden="true">
          <use href="/illustrations/icons-workout.svg#wi-rep-check" />
        </svg>
      </button>
    </div>
  );
}
