/**
 * How a set of an exercise is recorded. The API decides it for a catalogue
 * exercise, a template and a logged workout (`tracking`); the person can change
 * it for an exercise in the log.
 */
export type Tracking = "WeightReps" | "Reps" | "Time" | "Distance";

export const TRACKING_LABELS: Record<Tracking, string> = {
  WeightReps: "Weight and reps",
  Reps: "Reps",
  Time: "Time",
  Distance: "Distance and time",
};

export function asTracking(value: string | null | undefined): Tracking {
  return value === "Reps" ||
    value === "Time" ||
    value === "Distance" ||
    value === "WeightReps"
    ? value
    : "WeightReps";
}

export type DraftSet = {
  uid: string;
  targetReps?: number;
  repsCompleted?: number;
  /** Missing until it is known: a planned lift with no history has no weight. */
  weightKg?: number;
  /** The planned time of a timed set, from the template. */
  targetSeconds?: number;
  durationSeconds?: number;
  /** The planned distance, from the template. */
  targetDistanceMeters?: number;
  distanceMeters?: number;
  completedAt?: string;
};

export type DraftExercise = {
  uid: string;
  exerciseId: string;
  name: string;
  category: string;
  muscleGroup?: string;
  tracking: Tracking;
  notes?: string;
  supersetWithNext: boolean;
  restSecondsMin?: number;
  restSecondsMax?: number;
  sets: DraftSet[];
};

export type WorkoutDraft = {
  name: string;
  workoutDate: string;
  templateId?: string;
  /** Set when the draft changes a workout already logged. */
  workoutId?: string;
  bodyweightKg?: number;
  startedAt: string;
  exercises: DraftExercise[];
  restTimer?: { startedAt: string; seconds: number };
};

export type StoredWorkoutDraft = {
  draft: WorkoutDraft;
  updatedAt: string;
};

export type WeightScope = "set" | "uncompleted" | "all";

export type WorkoutDraftAction =
  | { type: "replace"; draft: WorkoutDraft }
  | {
      type: "set-field";
      field: "name" | "workoutDate" | "bodyweightKg";
      value: string | number | undefined;
    }
  | { type: "add-exercise"; exercise: DraftExercise }
  | { type: "remove-exercise"; exerciseUid: string }
  | { type: "set-exercise-notes"; exerciseUid: string; notes: string }
  | { type: "set-tracking"; exerciseUid: string; tracking: Tracking }
  | { type: "toggle-superset"; exerciseUid: string }
  | { type: "add-set"; exerciseUid: string }
  | { type: "remove-set"; exerciseUid: string; setUid: string }
  | { type: "cycle-reps"; exerciseUid: string; setUid: string; now: string }
  | { type: "toggle-done"; exerciseUid: string; setUid: string; now: string }
  | {
      type: "edit-set";
      exerciseUid: string;
      setUid: string;
      patch: Partial<DraftSet>;
    }
  | {
      type: "apply-weight";
      exerciseUid: string;
      setUid: string;
      weightKg: number | undefined;
      scope: WeightScope;
    }
  | { type: "mark-all-done"; now: string }
  | { type: "clear-rest-timer" };

export function createEmptyDraft(now = new Date()): WorkoutDraft {
  return {
    name: "",
    workoutDate: now.toLocaleDateString("en-CA"),
    startedAt: now.toISOString(),
    exercises: [],
  };
}

/** A set of a timed or distance exercise is done once it has a time or distance. */
function completeSet(set: DraftSet, tracking: Tracking, now: string): DraftSet {
  if (tracking === "Time")
    return {
      ...set,
      durationSeconds: set.durationSeconds ?? set.targetSeconds ?? 0,
      completedAt: now,
    };
  if (tracking === "Distance")
    return {
      ...set,
      distanceMeters: set.distanceMeters ?? set.targetDistanceMeters,
      durationSeconds: set.durationSeconds ?? set.targetSeconds,
      completedAt: now,
    };
  return {
    ...set,
    repsCompleted: set.repsCompleted ?? set.targetReps ?? 0,
    completedAt: now,
  };
}

export function workoutDraftReducer(
  state: WorkoutDraft,
  action: WorkoutDraftAction,
): WorkoutDraft {
  if (action.type === "replace") return action.draft;
  if (action.type === "set-field")
    return { ...state, [action.field]: action.value };
  if (action.type === "add-exercise")
    return { ...state, exercises: [...state.exercises, action.exercise] };
  if (action.type === "remove-exercise")
    return {
      ...state,
      exercises: state.exercises.filter(
        (exercise) => exercise.uid !== action.exerciseUid,
      ),
    };
  if (action.type === "clear-rest-timer")
    return { ...state, restTimer: undefined };
  if (action.type === "mark-all-done")
    return {
      ...state,
      restTimer: undefined,
      exercises: state.exercises.map((exercise) => ({
        ...exercise,
        sets: exercise.sets.map((set) =>
          set.completedAt
            ? set
            : completeSet(set, exercise.tracking, action.now),
        ),
      })),
    };

  return {
    ...state,
    exercises: state.exercises.map((exercise) => {
      if (exercise.uid !== action.exerciseUid) return exercise;
      if (action.type === "set-exercise-notes")
        return { ...exercise, notes: action.notes };
      if (action.type === "set-tracking")
        return { ...exercise, tracking: action.tracking };
      if (action.type === "toggle-superset")
        return { ...exercise, supersetWithNext: !exercise.supersetWithNext };
      if (action.type === "add-set") {
        const previous = exercise.sets.at(-1);
        return {
          ...exercise,
          sets: [
            ...exercise.sets,
            {
              uid: crypto.randomUUID(),
              targetReps: previous?.targetReps,
              weightKg: previous ? previous.weightKg : 0,
              targetSeconds: previous?.targetSeconds,
              targetDistanceMeters: previous?.targetDistanceMeters,
            },
          ],
        };
      }
      if (action.type === "remove-set")
        return {
          ...exercise,
          sets: exercise.sets.filter((set) => set.uid !== action.setUid),
        };
      if (action.type === "apply-weight") {
        return {
          ...exercise,
          sets: exercise.sets.map((set) => {
            const applies =
              action.scope === "all" ||
              set.uid === action.setUid ||
              (action.scope === "uncompleted" && !set.completedAt);
            return applies ? { ...set, weightKg: action.weightKg } : set;
          }),
        };
      }
      return {
        ...exercise,
        sets: exercise.sets.map((set) => {
          if (set.uid !== action.setUid) return set;
          if (action.type === "edit-set") return { ...set, ...action.patch };
          if (action.type === "toggle-done")
            return set.completedAt
              ? { ...set, completedAt: undefined }
              : completeSet(set, exercise.tracking, action.now);
          if (action.type === "cycle-reps") {
            if (set.repsCompleted === undefined || !set.completedAt)
              return completeSet(set, exercise.tracking, action.now);
            if (set.repsCompleted > 0)
              return {
                ...set,
                repsCompleted: set.repsCompleted - 1,
                completedAt: action.now,
              };
            return { ...set, repsCompleted: undefined, completedAt: undefined };
          }
          return set;
        }),
      };
    }),
    restTimer: restTimerForAction(state, action),
  };
}

/**
 * Finishing a set starts the rest. A set of an exercise done as a superset with
 * the next one goes straight on to its partner, so it starts none.
 */
function restTimerForAction(state: WorkoutDraft, action: WorkoutDraftAction) {
  if (action.type !== "cycle-reps" && action.type !== "toggle-done")
    return state.restTimer;
  const exercise = state.exercises.find(
    (item) => item.uid === action.exerciseUid,
  );
  const set = exercise?.sets.find((item) => item.uid === action.setUid);
  if (!exercise || !set) return state.restTimer;
  const finishing =
    action.type === "toggle-done"
      ? !set.completedAt
      : set.repsCompleted === undefined || !set.completedAt;
  if (!finishing) {
    return action.type === "cycle-reps" && set.repsCompleted === 0
      ? undefined
      : state.restTimer;
  }
  if (exercise.supersetWithNext) return undefined;
  return exercise.restSecondsMax
    ? { startedAt: action.now, seconds: exercise.restSecondsMax }
    : state.restTimer;
}

export function draftProgress(draft: WorkoutDraft) {
  const sets = draft.exercises.flatMap((exercise) => exercise.sets);
  return {
    done: sets.filter((set) => set.completedAt).length,
    total: sets.length,
  };
}

/** The tracking an older draft lacks, from its category; the API's answer wins once known. */
function fallbackTracking(category: string): Tracking {
  return category === "Cardio" ? "Distance" : "WeightReps";
}

function normalizeDraft(draft: WorkoutDraft): WorkoutDraft {
  return {
    ...draft,
    exercises: (draft.exercises ?? []).map((exercise) => ({
      ...exercise,
      tracking: exercise.tracking
        ? asTracking(exercise.tracking)
        : fallbackTracking(exercise.category),
    })),
  };
}

export function serializeStoredDraft(
  draft: WorkoutDraft,
  updatedAt = new Date().toISOString(),
) {
  return JSON.stringify({ draft, updatedAt } satisfies StoredWorkoutDraft);
}

export function parseStoredDraft(
  value: string,
  fallbackUpdatedAt?: string,
): StoredWorkoutDraft | null {
  try {
    const parsed = JSON.parse(value) as WorkoutDraft | StoredWorkoutDraft;
    if ("draft" in parsed && "updatedAt" in parsed)
      return {
        draft: normalizeDraft(parsed.draft),
        updatedAt: parsed.updatedAt,
      };
    if ("startedAt" in parsed)
      return {
        draft: normalizeDraft(parsed),
        updatedAt: fallbackUpdatedAt ?? parsed.startedAt,
      };
    return null;
  } catch {
    return null;
  }
}

export function newerStoredDraft(
  local: StoredWorkoutDraft | null,
  server: StoredWorkoutDraft | null,
) {
  if (!local) return server;
  if (!server) return local;
  return Date.parse(local.updatedAt) >= Date.parse(server.updatedAt)
    ? local
    : server;
}

export function draftFromTemplate(template: {
  templateId: string;
  name: string;
  exercises: Array<{
    exerciseId: string;
    name: string;
    category: string;
    muscleGroup?: string | null;
    tracking?: string | null;
    notes?: string | null;
    supersetWithNext: boolean;
    restSecondsMin?: number | null;
    restSecondsMax?: number | null;
    sets: Array<{
      targetReps?: number | null;
      /** Null when nothing says a weight: the box stays empty. */
      weightKg?: number | null;
      targetSeconds?: number | null;
      targetDistanceMeters?: number | null;
    }>;
  }>;
}): WorkoutDraft {
  const draft = createEmptyDraft();
  return {
    ...draft,
    name: template.name,
    templateId: template.templateId,
    exercises: template.exercises.map((exercise) => ({
      uid: crypto.randomUUID(),
      exerciseId: exercise.exerciseId,
      name: exercise.name,
      category: exercise.category,
      muscleGroup: exercise.muscleGroup ?? undefined,
      tracking: exercise.tracking
        ? asTracking(exercise.tracking)
        : fallbackTracking(exercise.category),
      notes: exercise.notes ?? undefined,
      supersetWithNext: exercise.supersetWithNext,
      restSecondsMin: exercise.restSecondsMin ?? undefined,
      restSecondsMax: exercise.restSecondsMax ?? undefined,
      sets: exercise.sets.map((set) => ({
        uid: crypto.randomUUID(),
        targetReps: set.targetReps ?? undefined,
        weightKg: set.weightKg ?? undefined,
        targetSeconds: set.targetSeconds ?? undefined,
        targetDistanceMeters: set.targetDistanceMeters ?? undefined,
      })),
    })),
  };
}

type LoggedWorkout = {
  id: string;
  name?: string | null;
  workoutDate: string;
  templateId?: string | null;
  bodyweightKg?: number | null;
  startedAt?: string | null;
  exercises: Array<{
    exerciseId: string;
    exerciseName: string;
    category: string;
    muscleGroup?: string | null;
    tracking: string;
    notes?: string | null;
    supersetWithNext: boolean;
    sets: Array<{
      reps?: number | null;
      weightKg?: number | null;
      durationSeconds?: number | null;
      distanceMeters?: number | null;
      completed: boolean;
      completedAt?: string | null;
    }>;
  }>;
};

/**
 * A logged workout as a draft: to repeat it (a new session, targets from what was
 * done, the template kept so its progression counts) or to change it (the same
 * workout, its sets as they were saved).
 */
export function draftFromWorkout(
  workout: LoggedWorkout,
  mode: "repeat" | "edit",
  rests?: Map<string, { min?: number | null; max?: number | null }>,
): WorkoutDraft {
  const editing = mode === "edit";
  const base = createEmptyDraft();
  return {
    ...base,
    name: workout.name || (editing ? "Workout" : "Repeated workout"),
    workoutDate: editing ? workout.workoutDate : base.workoutDate,
    startedAt: editing ? (workout.startedAt ?? base.startedAt) : base.startedAt,
    workoutId: editing ? workout.id : undefined,
    templateId: workout.templateId ?? undefined,
    bodyweightKg: editing ? (workout.bodyweightKg ?? undefined) : undefined,
    exercises: workout.exercises.map((exercise) => {
      const rest = rests?.get(exercise.exerciseId);
      return {
        uid: crypto.randomUUID(),
        exerciseId: exercise.exerciseId,
        name: exercise.exerciseName,
        category: exercise.category,
        muscleGroup: exercise.muscleGroup ?? undefined,
        tracking: asTracking(exercise.tracking),
        notes: exercise.notes ?? undefined,
        supersetWithNext: exercise.supersetWithNext,
        restSecondsMin: rest?.min ?? 60,
        restSecondsMax: rest?.max ?? 120,
        sets: exercise.sets.map((set) => ({
          uid: crypto.randomUUID(),
          targetReps: set.reps ?? undefined,
          repsCompleted:
            editing && set.completed ? (set.reps ?? undefined) : undefined,
          weightKg: set.weightKg ?? 0,
          targetSeconds: set.durationSeconds ?? undefined,
          durationSeconds: editing
            ? (set.durationSeconds ?? undefined)
            : undefined,
          targetDistanceMeters: set.distanceMeters ?? undefined,
          distanceMeters: editing
            ? (set.distanceMeters ?? undefined)
            : undefined,
          completedAt:
            editing && set.completed
              ? (set.completedAt ?? new Date().toISOString())
              : undefined,
        })),
      };
    }),
  };
}

/**
 * The body of POST or PUT /api/Workouts. Each set sends only what its exercise's
 * tracking records. With `onlyDone`, sets not ticked are left out, and so are
 * exercises left with none.
 */
export function toLogWorkoutPayload(
  draft: WorkoutDraft,
  { onlyDone = false }: { onlyDone?: boolean } = {},
) {
  return {
    ...(draft.workoutId ? { id: draft.workoutId } : {}),
    name: draft.name || "Workout",
    workoutDate: draft.workoutDate,
    templateId: draft.templateId ?? null,
    bodyweightKg: draft.bodyweightKg ?? null,
    startedAt: draft.startedAt,
    completedAt: new Date().toISOString(),
    exercises: draft.exercises
      .map((exercise) => ({
        exerciseId: exercise.exerciseId,
        notes: exercise.notes ?? null,
        supersetWithNext: exercise.supersetWithNext,
        sets: exercise.sets
          .filter((set) => !onlyDone || set.completedAt)
          .map((set) => {
            const tracking = exercise.tracking;
            const timed = tracking === "Time" || tracking === "Distance";
            return {
              reps: timed
                ? null
                : (set.repsCompleted ?? set.targetReps ?? null),
              weightKg:
                tracking === "WeightReps" ? (set.weightKg ?? null) : null,
              durationSeconds: timed
                ? (set.durationSeconds ?? set.targetSeconds ?? null)
                : null,
              distanceMeters:
                tracking === "Distance"
                  ? (set.distanceMeters ?? set.targetDistanceMeters ?? null)
                  : null,
              completedAt: set.completedAt ?? null,
              completed: Boolean(set.completedAt),
            };
          }),
      }))
      .filter((exercise) => exercise.sets.length > 0),
  };
}

/** "60 kg × 8", "30 reps", "45 s", "5 km in 28:00": a set by what it holds. */
export function describeSet(set: {
  reps?: number | null;
  weightKg?: number | null;
  durationSeconds?: number | null;
  distanceMeters?: number | null;
}) {
  const time = set.durationSeconds ? formatSeconds(set.durationSeconds) : null;
  if (set.distanceMeters)
    return `${formatDistance(set.distanceMeters)}${time ? ` in ${time}` : ""}`;
  if (set.weightKg && set.weightKg > 0)
    return `${set.weightKg} kg × ${set.reps ?? 0}`;
  if (set.reps != null && set.reps > 0) return `${set.reps} reps`;
  if (time) return time;
  return "Set";
}

export function formatSeconds(total: number) {
  if (total < 60) return `${total} s`;
  const hours = Math.floor(total / 3600);
  const minutes = Math.floor((total % 3600) / 60);
  const seconds = total % 60;
  const mm = hours ? String(minutes).padStart(2, "0") : String(minutes);
  return `${hours ? `${hours}:` : ""}${mm}:${String(seconds).padStart(2, "0")}`;
}

export function formatDistance(metres: number) {
  return metres >= 1000
    ? `${Number((metres / 1000).toFixed(2))} km`
    : `${Math.round(metres)} m`;
}
