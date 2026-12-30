"use client";

import { useRef, useState, type FormEvent } from "react";
import { Plus } from "lucide-react";
import { Field } from "@/components/ui/field";
import { ErrorNote } from "@/components/ui/states";
import { clientApi } from "@/lib/api.client";
import { dateInTimeZone } from "@/lib/log-date";
import { publishLogFeedback } from "@/lib/log-feedback";
import { getErrorMessage } from "@/lib/toast";
import {
  exercisesOf,
  newExercise,
  problemWith,
  toBody,
  type EntryExercise,
} from "@/lib/workouts/entry";
import type { LogWorkoutResult, WorkoutSummaryDto } from "@/types/workout";
import ExercisePicker from "./ExercisePicker";
import { useRecentExercises } from "./useRecentExercises";
import { WorkoutExerciseFields } from "./WorkoutExerciseFields";

/** A workout already done, typed in afterwards, or a logged one being corrected. Training live is the app's. */
export default function WorkoutLogForm({
  workout,
  initialDate,
  timeZone = "UTC",
  onSaved,
  onBusyChange,
}: {
  /** The logged workout to change. Without one the form logs a new workout. */
  workout?: WorkoutSummaryDto;
  initialDate?: string;
  timeZone?: string;
  onSaved: (message: string) => void;
  onBusyChange: (busy: boolean) => void;
}) {
  const today = dateInTimeZone(timeZone);
  const recent = useRecentExercises();
  const [exercises, setExercises] = useState<EntryExercise[]>(() =>
    workout ? exercisesOf(workout) : [],
  );
  const [picking, setPicking] = useState(!workout);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const savingRef = useRef(false);
  // The same workout sent again after a failure keeps its key, so it is not logged twice.
  const attempt = useRef({ body: "", key: "" });

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (savingRef.current) return;
    const data = new FormData(event.currentTarget);
    const problem = problemWith(exercises);
    if (problem) {
      setError(problem);
      return;
    }
    const body = toBody(
      {
        name: String(data.get("name") ?? ""),
        workoutDate: String(data.get("date")),
        durationMinutes: data.get("duration")
          ? Number(data.get("duration"))
          : null,
        notes: String(data.get("notes") ?? ""),
      },
      exercises,
      workout,
    );
    savingRef.current = true;
    setBusy(true);
    onBusyChange(true);
    setError("");
    try {
      if (workout) {
        await clientApi(`/api/Workouts/${workout.id}`, {
          method: "PUT",
          body,
        });
        onSaved("Workout updated");
      } else {
        const sent = JSON.stringify(body);
        if (attempt.current.body !== sent)
          attempt.current = { body: sent, key: crypto.randomUUID() };
        const result = await clientApi<LogWorkoutResult>("/api/Workouts", {
          method: "POST",
          headers: { "Idempotency-Key": attempt.current.key },
          body,
        });
        publishLogFeedback(result);
        const records = result.personalRecords ?? [];
        onSaved(
          records.length
            ? `Workout logged. New best: ${records.map((record) => record.exerciseName).join(", ")}`
            : "Workout logged",
        );
      }
    } catch (cause) {
      setError(
        getErrorMessage(
          cause,
          "Could not save your workout. Please try again.",
        ),
      );
    } finally {
      savingRef.current = false;
      setBusy(false);
      onBusyChange(false);
    }
  }

  return (
    <form onSubmit={submit} className="space-y-5">
      <fieldset disabled={busy} className="min-w-0 space-y-5">
        <Field
          className="space-y-1.5"
          label={
            <>
              Name{" "}
              <span className="font-normal text-muted-foreground">
                (optional)
              </span>
            </>
          }
        >
          <input
            name="name"
            maxLength={100}
            defaultValue={workout?.name ?? ""}
            placeholder="e.g. Leg day"
            className="input min-h-11 w-full"
          />
        </Field>
        <div className="grid grid-cols-2 gap-3">
          <Field className="space-y-1.5" label="Date">
            <input
              name="date"
              type="date"
              required
              max={today}
              defaultValue={workout?.workoutDate ?? initialDate ?? today}
              className="input min-h-11 w-full min-w-0"
            />
          </Field>
          <Field className="space-y-1.5" label="Minutes">
            <input
              name="duration"
              type="number"
              inputMode="numeric"
              min="1"
              max="1440"
              defaultValue={workout?.durationMinutes ?? ""}
              placeholder="e.g. 45"
              className="input min-h-11 w-full"
            />
          </Field>
        </div>
        {exercises.map((exercise) => (
          <WorkoutExerciseFields
            key={exercise.key}
            exercise={exercise}
            onChange={(next) =>
              setExercises((list) =>
                list.map((item) => (item.key === next.key ? next : item)),
              )
            }
            onRemove={() =>
              setExercises((list) =>
                list.filter((item) => item.key !== exercise.key),
              )
            }
          />
        ))}
        {picking || exercises.length === 0 ? (
          <ExercisePicker
            recent={recent}
            onPick={(picked) => {
              setExercises((list) => [...list, newExercise(picked)]);
              setPicking(false);
              setError("");
            }}
          />
        ) : (
          <button
            type="button"
            className="btn-secondary min-h-11 w-full"
            onClick={() => setPicking(true)}
          >
            <Plus size={16} aria-hidden="true" />
            Add exercise
          </button>
        )}
        <Field
          className="space-y-1.5"
          label={
            <>
              Notes{" "}
              <span className="font-normal text-muted-foreground">
                (optional)
              </span>
            </>
          }
        >
          <textarea
            name="notes"
            rows={2}
            maxLength={500}
            defaultValue={workout?.notes ?? ""}
            className="input w-full resize-y"
          />
        </Field>
      </fieldset>
      {/* Stays in sight while the exercises scroll, above a phone's keyboard. */}
      <div className="sticky bottom-0 z-10 space-y-3 border-t border-border bg-background pt-3 pb-[calc(1rem+env(safe-area-inset-bottom,0px))] sm:pb-6">
        {error && <ErrorNote>{error}</ErrorNote>}
        <button
          type="submit"
          disabled={busy}
          className="btn-primary min-h-11 w-full"
        >
          {busy ? "Saving…" : workout ? "Save changes" : "Log workout"}
        </button>
      </div>
    </form>
  );
}
