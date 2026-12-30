import { useEffect, useState } from "react";
import { clientApi } from "@/lib/api.client";
import type { WorkoutSummaryDto } from "@/types/workout";
import type { PickedExercise } from "./ExercisePicker";

/** The exercises of the last few workouts, offered before any search. */
export function useRecentExercises() {
  const [recent, setRecent] = useState<PickedExercise[]>([]);
  useEffect(() => {
    let current = true;
    clientApi<{ items: WorkoutSummaryDto[] }>(
      "/api/Workouts?page=1&pageSize=5&sortBy=date&sortOrder=desc",
    )
      .then(({ items }) => {
        if (!current) return;
        const seen = new Map<string, PickedExercise>();
        for (const exercise of items.flatMap((workout) => workout.exercises))
          if (!seen.has(exercise.exerciseId))
            seen.set(exercise.exerciseId, {
              id: exercise.exerciseId,
              name: exercise.exerciseName,
              category: exercise.category,
              muscleGroup: exercise.muscleGroup,
              tracking: exercise.tracking,
            });
        setRecent([...seen.values()].slice(0, 6));
      })
      .catch(() => {
        // Only a shortcut: the search still finds every exercise.
      });
    return () => {
      current = false;
    };
  }, []);
  return recent;
}
