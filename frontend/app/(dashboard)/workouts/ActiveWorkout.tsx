"use client";

import { useEffect, useState, type Dispatch } from "react";
import {
  draftProgress,
  formatSeconds,
  TRACKING_LABELS,
  type DraftExercise,
  type DraftSet,
  type Tracking,
  type WeightScope,
  type WorkoutDraft,
  type WorkoutDraftAction,
} from "@/lib/workouts/draft";
import ExercisePicker, { type RecentExercise } from "./ExercisePicker";
import { Select } from "@/components/ui/select";
import { Modal } from "@/components/ui/dialog";

export type FinishMode = "as-is" | "only-done" | "all-done";

const COLUMNS: Record<Tracking, string> = {
  WeightReps: "grid-cols-[2rem_1fr_1fr_2.75rem]",
  Reps: "grid-cols-[2rem_1fr_2.75rem]",
  Time: "grid-cols-[2rem_1fr_2.75rem]",
  Distance: "grid-cols-[2rem_1fr_1fr_2.75rem]",
};

const HEADINGS: Record<Tracking, string[]> = {
  WeightReps: ["Weight (kg)", "Reps"],
  Reps: ["Reps"],
  Time: ["Time (s)"],
  Distance: ["Distance (km)", "Time (min)"],
};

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
  const editing = Boolean(draft.workoutId);
  const { done, total } = draftProgress(draft);
  const left = total - done;

  function finish() {
    if (left === 0) {
      void onFinish("as-is");
      return;
    }
    setAsking(true);
  }

  return (
    <fieldset disabled={finishing} className="space-y-5">
      <div className="grid grid-cols-[minmax(0,1fr)_minmax(0,1fr)] gap-3 sm:grid-cols-3">
        <label className="min-w-0 sm:col-span-2">
          <span className="label">Workout name</span>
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
        </label>
        <label className="min-w-0">
          <span className="label">Date</span>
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
        </label>
      </div>
      <div className="flex flex-wrap items-center justify-between gap-3 border-b border-border pb-3 text-sm">
        {editing ? (
          <span className="text-muted-foreground">
            Changing a logged workout
          </span>
        ) : (
          <ElapsedClock startedAt={draft.startedAt} />
        )}
        <span className="tabular-nums text-muted-foreground" aria-live="polite">
          {done} of {total} {total === 1 ? "set" : "sets"} done
        </span>
      </div>
      <details className="border-b border-border pb-3">
        <summary className="min-h-8 text-sm text-muted-foreground">
          Bodyweight and set help
        </summary>
        <div className="mt-3 grid items-end gap-3 sm:grid-cols-3">
          <label>
            <span className="label">Bodyweight (kg)</span>
            <input
              className="input"
              type="number"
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
          </label>
          <div className="sm:col-span-2">
            <p className="text-sm text-muted-foreground">
              Tap the tick to complete a set at its target. On a reps set, tap
              again to count down a rep, down to zero and clear. A timed set
              keeps the time you type.
            </p>
          </div>
        </div>
      </details>

      {restRemaining !== null && (
        <div
          aria-live="polite"
          className="sticky top-0 z-20 flex items-center justify-between rounded-[3px] border border-tuscan-sun-300 bg-tuscan-sun-50 px-4 py-3 dark:border-tuscan-sun-500/30 dark:bg-tuscan-sun-950/80"
        >
          <span className="font-semibold">Rest</span>
          <span className="font-mono text-xl font-bold tabular-nums">
            {Math.floor(restRemaining / 60)}:
            {String(restRemaining % 60).padStart(2, "0")}
          </span>
          <button
            className="btn-ghost btn-sm"
            onClick={() => dispatch({ type: "clear-rest-timer" })}
          >
            Skip
          </button>
        </div>
      )}

      {draft.exercises.length === 0 && (
        <>
          <ExercisePicker dispatch={dispatch} recent={recent} />
          <p className="log-empty text-sm text-muted-foreground">
            Add your first exercise: search the catalogue, pick a recent one, or
            create your own.
          </p>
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
        <details className="border-t border-border py-3">
          <summary className="min-h-8 text-sm font-medium">
            Add an exercise
          </summary>
          <div className="mt-3">
            <ExercisePicker dispatch={dispatch} recent={recent} />
          </div>
        </details>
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
            <button className="btn-secondary" onClick={() => setAsking(false)}>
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
  );
}

function ExerciseBlock({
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
            <label className="flex items-center gap-2 text-xs font-semibold text-muted-foreground">
              Apply weight to
              <Select
                className="w-auto text-sm font-normal"
                value={weightScope}
                onChange={(next) => onWeightScope(next as WeightScope)}
                options={[
                  { value: "set", label: "This set" },
                  { value: "uncompleted", label: "Uncompleted sets" },
                  { value: "all", label: "All sets" },
                ]}
              />
            </label>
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
            className="btn-secondary btn-sm"
            onClick={() =>
              dispatch({ type: "add-set", exerciseUid: exercise.uid })
            }
          >
            Add set
          </button>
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

function SetRow({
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
      className={`grid ${COLUMNS[tracking]} items-center gap-2 border-b border-border px-2 py-3 ${set.completedAt ? "bg-brand-50 dark:bg-brand-950/40" : ""}`}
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
            value={set.weightKg}
            onChange={(event) =>
              dispatch({
                type: "apply-weight",
                exerciseUid: exercise.uid,
                setUid: set.uid,
                weightKg: Number(event.target.value),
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
        aria-label={
          tracking === "Reps" || tracking === "WeightReps"
            ? `Cycle set ${number}`
            : `${set.completedAt ? "Undo" : "Complete"} set ${number}`
        }
        aria-pressed={Boolean(set.completedAt)}
        className={`transition-transform duration-120 ease-out active:scale-[0.985] flex h-11 w-11 items-center justify-center rounded-[3px] ${set.completedAt ? "bg-brand-600 text-white" : "bg-charcoal-blue-100 text-muted-foreground dark:bg-charcoal-blue-900"}`}
        onClick={() =>
          dispatch({
            type:
              tracking === "Reps" || tracking === "WeightReps"
                ? "cycle-reps"
                : "toggle-done",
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

/** Time since the session started, to the second. */
function ElapsedClock({ startedAt }: { startedAt: string }) {
  const [now, setNow] = useState<number | null>(null);
  useEffect(() => {
    const tick = () => setNow(Date.now());
    tick();
    const timer = window.setInterval(tick, 1000);
    return () => window.clearInterval(timer);
  }, []);
  const elapsed =
    now === null
      ? 0
      : Math.max(0, Math.floor((now - Date.parse(startedAt)) / 1000));
  // A draft resumed days later says nothing useful about this session.
  if (elapsed > 24 * 3600) return <span />;
  return (
    <span className="tabular-nums text-muted-foreground" aria-live="off">
      {formatSeconds(elapsed)} since you started
    </span>
  );
}
