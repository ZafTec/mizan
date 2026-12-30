import { ViewTransition } from "react";
import type { LogWorkout } from "@/data/log";
import DeleteLogEntry from "@/components/log/DeleteLogEntry";
import { LogEntryButton } from "@/components/logging/LogEntryButton";
import { rowMotion } from "@/components/motion/list";

export function DayTraining({
  workouts,
  date,
}: {
  workouts: LogWorkout[];
  date: string;
}) {
  return (
    <section aria-labelledby="training-title">
      <header className="log-section-header">
        <h2 id="training-title">Training</h2>
      </header>
      {workouts.length ? (
        workouts.map((workout) => (
          <ViewTransition key={workout.id} {...rowMotion}>
            <div className="py-4 border-b">
              <div className="flex justify-between gap-3">
                <h3 className="font-medium">{workout.name || "Workout"}</h3>
                <DeleteLogEntry
                  kind="Workouts"
                  id={workout.id}
                  name={workout.name || "workout"}
                />
              </div>
              <p className="text-muted-foreground text-sm mt-1">
                {workout.exercises.length} exercise
                {workout.exercises.length === 1 ? "" : "s"}
                {workout.durationMinutes
                  ? ` · ${workout.durationMinutes} min`
                  : ""}
              </p>
              <details className="mt-3 text-sm">
                <summary className="text-link">View sets</summary>
                <ul className="mt-2 space-y-2">
                  {workout.exercises.map((exercise) => (
                    <li key={exercise.id}>
                      <span className="font-medium">
                        {exercise.exerciseName}
                      </span>
                      <p className="text-muted-foreground text-xs mt-1">
                        {exercise.sets
                          .filter((set) => set.completed)
                          .map(
                            (set) =>
                              `${set.reps ?? "–"} reps${set.weightKg != null ? ` × ${set.weightKg} kg` : ""}`,
                          )
                          .join(" · ") || "No completed sets"}
                      </p>
                    </li>
                  ))}
                </ul>
              </details>
            </div>
          </ViewTransition>
        ))
      ) : (
        <div className="py-5">
          <p className="text-muted-foreground text-sm">
            No workout logged for this day.
          </p>
          <LogEntryButton kind="workout" date={date} className="text-link mt-3">
            Log a past workout
          </LogEntryButton>
        </div>
      )}
    </section>
  );
}
