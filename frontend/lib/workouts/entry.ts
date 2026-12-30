import type { components } from "@/types/api.generated";
import type { WorkoutSummaryDto } from "@/types/workout";
import { asTracking, type Tracking } from "./sets";

type Schemas = components["schemas"];
type SetBody = Schemas["ExerciseSetDto"];
type WorkoutBody = Omit<Schemas["LogWorkoutCommand"], "publish">;

/** One set as the form holds it: what the API stores, plus a key for the list. */
export type EntrySet = SetBody & { key: string };

export type EntryExercise = {
  key: string;
  exerciseId: string;
  name: string;
  tracking: Tracking;
  notes?: string | null;
  supersetWithNext: boolean;
  sets: EntrySet[];
};

/** A set measure, and which kinds of exercise record it. */
const RECORDED: Record<Tracking, (keyof SetBody)[]> = {
  WeightReps: ["weightKg", "reps"],
  Reps: ["reps"],
  Time: ["durationSeconds"],
  Distance: ["distanceMeters", "durationSeconds"],
};

const MEASURES = [
  "weightKg",
  "reps",
  "durationSeconds",
  "distanceMeters",
] as const;

function newSet(): EntrySet {
  return { key: crypto.randomUUID(), completed: true };
}

export function newExercise(picked: {
  id: string;
  name: string;
  tracking: string;
}): EntryExercise {
  return {
    key: crypto.randomUUID(),
    exerciseId: picked.id,
    name: picked.name,
    tracking: asTracking(picked.tracking),
    supersetWithNext: false,
    sets: [newSet()],
  };
}

/** The exercises of a logged workout, with everything the form does not show kept for the save. */
export function exercisesOf(workout: WorkoutSummaryDto): EntryExercise[] {
  return workout.exercises.map((exercise) => ({
    key: exercise.id,
    exerciseId: exercise.exerciseId,
    name: exercise.exerciseName,
    tracking: asTracking(exercise.tracking),
    notes: exercise.notes,
    supersetWithNext: exercise.supersetWithNext,
    sets: exercise.sets.map(({ setNumber, ...set }) => ({
      ...set,
      key: `${exercise.id}-${setNumber}`,
    })),
  }));
}

/** One more set, starting from what the last one held: most sets repeat it. */
export function addSet(exercise: EntryExercise): EntryExercise {
  const last = exercise.sets.at(-1);
  const next = newSet();
  for (const measure of MEASURES) if (last) next[measure] = last[measure];
  return { ...exercise, sets: [...exercise.sets, next] };
}

/** Records the exercise another way, dropping what that way does not hold. */
export function trackAs(
  exercise: EntryExercise,
  tracking: Tracking,
): EntryExercise {
  return {
    ...exercise,
    tracking,
    sets: exercise.sets.map((set) => {
      const next = { ...set };
      for (const measure of MEASURES)
        if (!RECORDED[tracking].includes(measure)) next[measure] = null;
      return next;
    }),
  };
}

/** What stops the save, in words for the person, or null when it can be saved. */
export function problemWith(exercises: EntryExercise[]): string | null {
  if (exercises.length === 0)
    return "Add at least one exercise.";
  for (const exercise of exercises) {
    if (exercise.sets.length === 0)
      return `Add a set to ${exercise.name}, or remove it.`;
    // A weight alone says nothing was lifted.
    const counts = RECORDED[exercise.tracking].filter(
      (measure) => measure !== "weightKg",
    );
    const empty = exercise.sets.findIndex(
      (set) => set.completed && !counts.some((measure) => set[measure]),
    );
    if (empty >= 0)
      return `Fill in set ${empty + 1} of ${exercise.name}, or remove it.`;
  }
  return null;
}

/**
 * The request that saves the workout. The API replaces a changed workout whole,
 * so what `original` holds and the form does not show goes back with it.
 */
export function toBody(
  fields: {
    name: string;
    workoutDate: string;
    durationMinutes: number | null;
    notes: string;
  },
  exercises: EntryExercise[],
  original?: WorkoutSummaryDto,
): WorkoutBody {
  return {
    name: fields.name.trim() || null,
    workoutDate: fields.workoutDate,
    templateId: original?.templateId ?? null,
    bodyweightKg: original?.bodyweightKg ?? null,
    startedAt: original?.startedAt ?? null,
    completedAt: original?.completedAt ?? null,
    durationMinutes: fields.durationMinutes,
    caloriesBurned: original?.caloriesBurned ?? null,
    notes: fields.notes.trim() || null,
    exercises: exercises.map((exercise, index) => ({
      exerciseId: exercise.exerciseId,
      notes: exercise.notes ?? null,
      // Nothing follows the last exercise.
      supersetWithNext:
        exercise.supersetWithNext && index < exercises.length - 1,
      sets: exercise.sets.map(({ key: _key, ...set }) => set),
    })),
  };
}
