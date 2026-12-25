"use client";

import { type Dispatch, useState } from "react";
import {
  type WorkoutDraft,
  type WorkoutDraftAction,
  type WeightScope,
  draftProgress,
} from "@/lib/workouts/draft";
import { Field } from "@/components/ui/field";
import { EmptyState } from "@/components/ui/states";
import { Modal } from "@/components/ui/dialog";
import ExercisePicker, { type RecentExercise } from "./ExercisePicker";
import { ElapsedClock } from "./ElapsedClock";
import { ExerciseBlock } from "./ExerciseBlock";

export type FinishMode = "as-is" | "only-done" | "all-done";

export default function ActiveWorkout({
  draft,
  dispatch,
  restRemaining,
  onFinish,
  onCancelEdit,
  finishing = false,
  recent = [],
}: {
  draft: WorkoutDraft;
  dispatch: Dispatch<WorkoutDraftAction>;
  restRemaining: number | null;
  onFinish: (mode: FinishMode) => Promise<void>;
  onCancelEdit?: () => void;
  finishing?: boolean;
  recent?: RecentExercise[];
}) {
  const [weightScopes, setWeightScopes] = useState<Record<string, WeightScope>>(
    {},
  );
  const [asking, setAsking] = useState(false);
  const [pickerOpen, setPickerOpen] = useState(false);
  const [gymFocus, setGymFocus] = useState(false);
  const [restState, setRestState] = useState<{ base: number; offset: number }>({
    base: 90,
    offset: 0,
  });
  const editing = Boolean(draft.workoutId);
  const { done, total } = draftProgress(draft);
  const left = total - done;

  const adjustedRest =
    restRemaining === null
      ? null
      : Math.max(0, restRemaining + restState.offset);
  const restDenominator =
    restRemaining === null
      ? 1
      : Math.max(
          restState.base + Math.max(0, restState.offset),
          adjustedRest ?? 0,
          1,
        );
  const restPct =
    adjustedRest !== null
      ? Math.min(100, Math.max(0, (adjustedRest / restDenominator) * 100))
      : 0;

  function finish() {
    if (left === 0) {
      void onFinish("as-is");
      return;
    }
    setAsking(true);
  }

  return (
    <div
      className={
        gymFocus
          ? "dark rounded-md bg-background p-3 text-foreground sm:p-4"
          : undefined
      }
    >
      <fieldset disabled={finishing} className="space-y-5">
        <div className="flex items-start justify-between gap-3">
          <div className="grid flex-1 grid-cols-[minmax(0,1fr)_minmax(0,1fr)] gap-3 sm:grid-cols-3">
            <Field className="min-w-0 sm:col-span-2" label="Workout name">
              <input
                className="input"
                value={draft.name}
                onChange={(event) =>
                  dispatch({
                    type: "set-field",
                    field: "name",
                    value: event.target.value,
                  })
                }
                placeholder="Upper body strength"
              />
            </Field>
            <Field className="min-w-0" label="Date">
              <input
                className="input"
                type="date"
                value={draft.workoutDate}
                onChange={(event) =>
                  dispatch({
                    type: "set-field",
                    field: "workoutDate",
                    value: event.target.value,
                  })
                }
              />
            </Field>
          </div>
        </div>
        <div className="flex flex-wrap items-center justify-between gap-3 border-b border-border pb-3 text-sm">
          {editing ? (
            <span className="text-muted-foreground">
              Changing a logged workout
            </span>
          ) : (
            <ElapsedClock startedAt={draft.startedAt} />
          )}
          <div className="flex items-center gap-3">
            <span
              className="tabular-nums text-muted-foreground"
              aria-live="polite"
            >
              {done} of {total} {total === 1 ? "set" : "sets"} done
            </span>
            <button
              type="button"
              aria-pressed={gymFocus}
              onClick={() => setGymFocus((v) => !v)}
              className={`rounded-[3px] border px-2.5 py-1 text-xs font-medium transition-colors ${
                gymFocus
                  ? "border-teal bg-teal-soft text-teal"
                  : "border-border bg-card text-muted-foreground hover:text-foreground"
              }`}
            >
              {gymFocus ? "Gym Focus · On" : "Gym Focus"}
            </button>
          </div>
        </div>
        <details className="border-b border-border pb-3">
          <summary className="min-h-11 content-center text-sm text-muted-foreground">
            Bodyweight (optional)
          </summary>
          <div className="mt-3 grid items-end gap-3 sm:grid-cols-3">
            <Field label="Bodyweight (kg)">
              <input
                className="input"
                type="number"
                inputMode="decimal"
                min={20}
                max={500}
                step="0.1"
                value={draft.bodyweightKg ?? ""}
                onChange={(event) =>
                  dispatch({
                    type: "set-field",
                    field: "bodyweightKg",
                    value: event.target.value
                      ? Number(event.target.value)
                      : undefined,
                  })
                }
              />
            </Field>
            <div className="sm:col-span-2">
              <p className="text-sm text-muted-foreground">
                Tap the check mark to mark a set complete or undo it. Edit
                weight or reps directly in each row.
              </p>
            </div>
          </div>
        </details>

        {adjustedRest !== null && adjustedRest > 0 && (
          <div
            aria-live="polite"
            className="sticky bottom-[calc(76px+env(safe-area-inset-bottom,0px))] z-20 overflow-hidden rounded-[3px] border border-input bg-card lg:bottom-4"
          >
            <div className="h-[3px] w-full bg-muted">
              <div
                className="h-full w-full origin-left bg-teal transition-transform duration-slow ease-linear"
                style={{ transform: `scaleX(${restPct / 100})` }}
              />
            </div>
            <div className="flex items-center gap-2 px-3.5 py-2.5">
              <div className="mr-auto">
                <p className="eyebrow text-[9.5px]">Rest timer</p>
                <span className="text-xl font-bold tabular-nums">
                  {Math.floor(adjustedRest / 60)}:
                  {String(adjustedRest % 60).padStart(2, "0")}
                </span>
              </div>
              <button
                type="button"
                className="btn-secondary btn-sm tabular-nums"
                onClick={() =>
                  setRestState((s) => ({
                    base: Math.max(s.base, restRemaining ?? 0),
                    offset: s.offset - 15,
                  }))
                }
              >
                −15s
              </button>
              <button
                type="button"
                className="btn-secondary btn-sm tabular-nums"
                onClick={() =>
                  setRestState((s) => ({
                    base: Math.max(s.base, restRemaining ?? 0),
                    offset: s.offset + 15,
                  }))
                }
              >
                +15s
              </button>
              <button
                type="button"
                className="btn-primary btn-sm"
                onClick={() => {
                  setRestState({ base: 90, offset: 0 });
                  dispatch({ type: "clear-rest-timer" });
                }}
              >
                Skip
              </button>
            </div>
          </div>
        )}

        {draft.exercises.length === 0 && (
          <>
            <ExercisePicker dispatch={dispatch} recent={recent} />
            <EmptyState>
              Add your first exercise: search the catalogue, pick a recent one,
              or create your own.
            </EmptyState>
          </>
        )}

        {draft.exercises.map((exercise, exerciseIndex) => (
          <ExerciseBlock
            key={exercise.uid}
            exercise={exercise}
            isLast={exerciseIndex === draft.exercises.length - 1}
            dispatch={dispatch}
            weightScope={weightScopes[exercise.uid] ?? "uncompleted"}
            onWeightScope={(scope) =>
              setWeightScopes((current) => ({
                ...current,
                [exercise.uid]: scope,
              }))
            }
          />
        ))}

        {draft.exercises.length > 0 && (
          <div className="space-y-3 border-t border-border pt-4">
            <button
              type="button"
              className="btn-secondary w-full min-h-11"
              aria-expanded={pickerOpen}
              onClick={() => setPickerOpen((v) => !v)}
            >
              {pickerOpen ? "Hide exercise picker" : "+ Add exercise"}
            </button>
            {pickerOpen && (
              <ExercisePicker dispatch={dispatch} recent={recent} />
            )}
          </div>
        )}

        <div className="flex flex-col gap-2 sm:flex-row">
          <button
            className="btn-primary w-full sm:flex-1"
            disabled={draft.exercises.length === 0 || finishing}
            onClick={finish}
          >
            {finishing
              ? "Saving workout…"
              : editing
                ? "Save changes"
                : "Finish workout"}
          </button>
          {editing && onCancelEdit && (
            <button className="btn-secondary" onClick={onCancelEdit}>
              Cancel
            </button>
          )}
        </div>

        <Modal
          open={asking}
          onClose={() => setAsking(false)}
          size="sm"
          title={
            done === 0
              ? "No set is ticked yet"
              : `${left} ${left === 1 ? "set is" : "sets are"} not ticked`
          }
          description={
            done === 0
              ? "Tick the sets you did, or mark them all done if you did every one."
              : `You ticked ${done} of ${total}. Choose what to log.`
          }
          footer={
            <>
              <button
                className="btn-secondary"
                onClick={() => setAsking(false)}
              >
                Keep training
              </button>
              <button
                className={done === 0 ? "btn-primary" : "btn-secondary"}
                onClick={() => {
                  setAsking(false);
                  void onFinish("all-done");
                }}
              >
                Mark all done
              </button>
              {done > 0 && (
                <button
                  className="btn-primary"
                  onClick={() => {
                    setAsking(false);
                    void onFinish("only-done");
                  }}
                >
                  Log the {done} done
                </button>
              )}
            </>
          }
        />
      </fieldset>
    </div>
  );
}
