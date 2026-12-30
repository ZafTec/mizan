"use client";

import { useState } from "react";
import DeleteLogEntry from "@/components/log/DeleteLogEntry";
import { LogEntryButton } from "@/components/logging/LogEntryButton";
import { EmptyState } from "@/components/ui/states";
import { clientApi } from "@/lib/api.client";
import { appToast } from "@/lib/toast";
import { describeSet } from "@/lib/workouts/sets";
import type { WorkoutSummaryDto } from "@/types/workout";
import { PAGE_SIZE } from "./pageSize";
import { shortDate } from "./shortDate";

export type WorkoutPage = { items: WorkoutSummaryDto[]; totalCount: number };

/** Every workout logged, newest first, each with its sets and what changes it. */
export function WorkoutHistory({ first }: { first: WorkoutPage }) {
  // Older pages belong to the first page they follow: a change brings a new first page and drops them.
  const [older, setOlder] = useState<{
    after: WorkoutPage;
    items: WorkoutSummaryDto[];
  } | null>(null);
  const [loadingMore, setLoadingMore] = useState(false);
  const { totalCount } = first;
  const workouts =
    older?.after === first ? [...first.items, ...older.items] : first.items;

  async function loadMore() {
    setLoadingMore(true);
    try {
      const page = await clientApi<WorkoutPage>(
        `/api/Workouts?page=${Math.floor(workouts.length / PAGE_SIZE) + 1}&pageSize=${PAGE_SIZE}&sortBy=date&sortOrder=desc`,
      );
      const known = new Set(workouts.map((item) => item.id));
      setOlder({
        after: first,
        items: [
          ...workouts.slice(first.items.length),
          ...page.items.filter((item) => !known.has(item.id)),
        ],
      });
    } catch (error) {
      appToast.error(error, "Could not load older workouts");
    } finally {
      setLoadingMore(false);
    }
  }

  if (workouts.length === 0) {
    return (
      <EmptyState>
        No workouts yet. Log one you have done, or train with the Mizan app.
      </EmptyState>
    );
  }

  return (
    <div>
      <ul className="border-t border-foreground">
        {workouts.map((workout) => {
          const notDone =
            workout.exercises.reduce(
              (total, exercise) => total + exercise.sets.length,
              0,
            ) - workout.completedSets;
          return (
            <li key={workout.id}>
              <details className="group border-b border-border">
                <summary className="flex min-h-14 cursor-pointer list-none items-center gap-4 py-3 pr-2">
                  <span className="min-w-0 flex-1">
                    <strong className="block truncate">
                      {workout.name || "Workout"}
                    </strong>
                    <span className="tabular-nums text-sm text-muted-foreground">
                      {[
                        shortDate(workout.workoutDate),
                        `${workout.exercises.length} ${workout.exercises.length === 1 ? "exercise" : "exercises"}`,
                        `${workout.completedSets} ${workout.completedSets === 1 ? "set" : "sets"}`,
                        workout.durationMinutes
                          ? `${workout.durationMinutes} min`
                          : null,
                      ]
                        .filter(Boolean)
                        .join(" · ")}
                    </span>
                  </span>
                  {workout.volumeKg > 0 && (
                    <span className="tabular-nums hidden text-sm sm:block">
                      <span className="font-semibold">
                        {Math.round(workout.volumeKg).toLocaleString()}
                      </span>{" "}
                      <span className="text-muted-foreground">kg</span>
                    </span>
                  )}
                </summary>
                <ul className="border-t border-border pb-1 pl-1">
                  {workout.exercises.map((exercise) => {
                    const done = exercise.sets.filter((set) => set.completed);
                    const skipped = exercise.sets.length - done.length;
                    return (
                      <li
                        key={exercise.id}
                        className="flex items-baseline justify-between gap-4 py-2 text-sm"
                      >
                        <span className="font-medium">
                          {exercise.exerciseName}
                        </span>
                        <span className="tabular-nums text-right text-muted-foreground">
                          {done.map(describeSet).join(" · ") || "No set done"}
                          {skipped > 0 ? ` · ${skipped} not done` : ""}
                        </span>
                      </li>
                    );
                  })}
                </ul>
                <div className="flex flex-wrap items-center gap-2 pb-3">
                  <LogEntryButton
                    kind="workout"
                    workout={workout}
                    className="btn-secondary btn-sm"
                  >
                    Edit
                  </LogEntryButton>
                  <DeleteLogEntry
                    kind="Workouts"
                    id={workout.id}
                    name={workout.name || "workout"}
                  />
                  {notDone > 0 && (
                    <span className="self-center text-xs text-muted-foreground">
                      Sets not done are not counted.
                    </span>
                  )}
                </div>
              </details>
            </li>
          );
        })}
      </ul>
      {workouts.length < totalCount && (
        <button
          className="btn-secondary mt-4"
          disabled={loadingMore}
          onClick={loadMore}
        >
          {loadingMore
            ? "Loading…"
            : `Show more (${totalCount - workouts.length} older)`}
        </button>
      )}
    </div>
  );
}
