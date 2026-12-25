import { describe, expect, it } from "vitest";
import {
  draftFromTemplate,
  createEmptyDraft,
  describeSet,
  draftFromWorkout,
  draftProgress,
  toLogWorkoutPayload,
  newerStoredDraft,
  parseStoredDraft,
  serializeStoredDraft,
  workoutDraftReducer,
  type WorkoutDraft,
} from "./draft";

const base: WorkoutDraft = {
  ...createEmptyDraft(new Date("2026-07-18T12:00:00Z")),
  exercises: [
    {
      uid: "exercise",
      exerciseId: "id",
      name: "Bench Press",
      category: "Strength",
      tracking: "WeightReps",
      supersetWithNext: false,
      restSecondsMax: 90,
      sets: [
        { uid: "a", targetReps: 5, weightKg: 80 },
        { uid: "b", targetReps: 5, weightKg: 80 },
      ],
    },
  ],
};

describe("workout draft reducer", () => {
  it("cycles target reps down to an incomplete set", () => {
    let state = workoutDraftReducer(base, {
      type: "cycle-reps",
      exerciseUid: "exercise",
      setUid: "a",
      now: "2026-07-18T12:01:00Z",
    });
    expect(state.exercises[0].sets[0].repsCompleted).toBe(5);
    expect(state.restTimer?.seconds).toBe(90);
    state = workoutDraftReducer(state, {
      type: "cycle-reps",
      exerciseUid: "exercise",
      setUid: "a",
      now: "2026-07-18T12:02:00Z",
    });
    expect(state.exercises[0].sets[0].repsCompleted).toBe(4);
    expect(state.restTimer?.startedAt).toBe("2026-07-18T12:01:00Z");
    for (let count = 0; count < 5; count++)
      state = workoutDraftReducer(state, {
        type: "cycle-reps",
        exerciseUid: "exercise",
        setUid: "a",
        now: "2026-07-18T12:03:00Z",
      });
    expect(state.exercises[0].sets[0].repsCompleted).toBeUndefined();
  });

  it("keeps the newest local or server draft", () => {
    const local = parseStoredDraft(
      serializeStoredDraft(base, "2026-07-18T12:05:00Z"),
    );
    const server = parseStoredDraft(
      JSON.stringify({ ...base, name: "Server" }),
      "2026-07-18T12:04:00Z",
    );
    expect(newerStoredDraft(local, server)?.draft.name).toBe(base.name);
    expect(newerStoredDraft(null, server)?.draft.name).toBe("Server");
  });

  it("applies weight only to uncompleted sets", () => {
    const completed = workoutDraftReducer(base, {
      type: "cycle-reps",
      exerciseUid: "exercise",
      setUid: "a",
      now: "2026-07-18T12:01:00Z",
    });
    const state = workoutDraftReducer(completed, {
      type: "apply-weight",
      exerciseUid: "exercise",
      setUid: "b",
      weightKg: 85,
      scope: "uncompleted",
    });
    expect(state.exercises[0].sets.map((set) => set.weightKg)).toEqual([
      80, 85,
    ]);
  });
});

const mixed: WorkoutDraft = {
  ...createEmptyDraft(new Date("2026-07-18T12:00:00Z")),
  exercises: [
    {
      uid: "plank",
      exerciseId: "plank-id",
      name: "Plank",
      category: "Strength",
      tracking: "Time",
      supersetWithNext: true,
      restSecondsMax: 60,
      sets: [{ uid: "p1", targetSeconds: 45, weightKg: 0 }],
    },
    {
      uid: "situp",
      exerciseId: "situp-id",
      name: "Sit-Up",
      category: "Strength",
      tracking: "Reps",
      supersetWithNext: false,
      restSecondsMax: 30,
      sets: [
        { uid: "s1", targetReps: 30, weightKg: 0 },
        { uid: "s2", targetReps: 30, weightKg: 0 },
      ],
    },
    {
      uid: "run",
      exerciseId: "run-id",
      name: "Run",
      category: "Cardio",
      tracking: "Distance",
      supersetWithNext: false,
      sets: [{ uid: "r1", targetDistanceMeters: 5000, weightKg: 0 }],
    },
  ],
};

describe("sets by kind of exercise", () => {
  it("sends only what each kind records", () => {
    const body = toLogWorkoutPayload(mixed);
    expect(body.exercises[0].sets[0]).toMatchObject({
      reps: null,
      weightKg: null,
      durationSeconds: 45,
      distanceMeters: null,
    });
    expect(body.exercises[1].sets[0]).toMatchObject({
      reps: 30,
      weightKg: null,
      durationSeconds: null,
    });
    expect(body.exercises[2].sets[0]).toMatchObject({
      reps: null,
      distanceMeters: 5000,
    });
  });

  it("logs only ticked sets when asked, dropping exercises with none", () => {
    const state = workoutDraftReducer(mixed, {
      type: "cycle-reps",
      exerciseUid: "situp",
      setUid: "s1",
      now: "2026-07-18T12:01:00Z",
    });
    expect(draftProgress(state)).toEqual({ done: 1, total: 4 });
    const body = toLogWorkoutPayload(state, { onlyDone: true });
    expect(body.exercises).toHaveLength(1);
    expect(body.exercises[0].sets).toEqual([
      expect.objectContaining({ reps: 30, completed: true }),
    ]);
  });

  it("marks every set done with what it was meant to hold", () => {
    const state = workoutDraftReducer(mixed, {
      type: "mark-all-done",
      now: "2026-07-18T12:30:00Z",
    });
    expect(draftProgress(state)).toEqual({ done: 4, total: 4 });
    expect(state.exercises[0].sets[0].durationSeconds).toBe(45);
    expect(state.exercises[2].sets[0].distanceMeters).toBe(5000);
  });

  it("starts no rest between exercises of a superset", () => {
    const state = workoutDraftReducer(mixed, {
      type: "toggle-done",
      exerciseUid: "plank",
      setUid: "p1",
      now: "2026-07-18T12:01:00Z",
    });
    expect(state.exercises[0].sets[0].completedAt).toBeDefined();
    expect(state.restTimer).toBeUndefined();
  });

  it("describes a set by what it holds", () => {
    expect(describeSet({ reps: 8, weightKg: 60 })).toBe("60 kg × 8");
    expect(describeSet({ reps: 30, weightKg: 0 })).toBe("30 reps");
    expect(describeSet({ durationSeconds: 45 })).toBe("45 s");
    expect(describeSet({ distanceMeters: 5000, durationSeconds: 1680 })).toBe(
      "5 km in 28:00",
    );
  });
});

describe("drafts from a logged workout", () => {
  const logged = {
    id: "w1",
    name: "Core",
    workoutDate: "2026-07-10",
    templateId: "t1",
    createdAt: "2026-07-10T08:00:00Z",
    completedSets: 1,
    volumeKg: 0,
    exercises: [
      {
        id: "e1",
        exerciseId: "situp-id",
        exerciseName: "Sit-Up",
        category: "Strength",
        tracking: "Reps",
        sortOrder: 0,
        supersetWithNext: false,
        sets: [
          { setNumber: 1, reps: 30, weightKg: 0, completed: true },
          { setNumber: 2, reps: 20, weightKg: 0, completed: false },
        ],
      },
    ],
  };

  it("repeats it as a new session that keeps its template", () => {
    const draft = draftFromWorkout(
      logged,
      "repeat",
      new Map([["situp-id", { min: 15, max: 30 }]]),
    );
    expect(draft.workoutId).toBeUndefined();
    expect(draft.templateId).toBe("t1");
    expect(draft.exercises[0].restSecondsMax).toBe(30);
    expect(draft.exercises[0].sets.every((set) => !set.completedAt)).toBe(true);
    expect(draft.exercises[0].sets[0].targetReps).toBe(30);
  });

  it("edits it as the same workout with its ticks kept", () => {
    const draft = draftFromWorkout(logged, "edit");
    expect(draft.workoutId).toBe("w1");
    expect(draft.workoutDate).toBe("2026-07-10");
    expect(draft.exercises[0].sets[0].completedAt).toBeDefined();
    expect(draft.exercises[0].sets[1].completedAt).toBeUndefined();
    expect(toLogWorkoutPayload(draft)).toMatchObject({ id: "w1" });
  });
});

describe("a session that starts from a template", () => {
  const session = (weightKg: number | null) =>
    draftFromTemplate({
      templateId: "t1",
      name: "Push",
      exercises: [
        {
          exerciseId: "bench",
          name: "Bench press",
          category: "Strength",
          tracking: "WeightReps",
          supersetWithNext: false,
          sets: [{ targetReps: 8, weightKg }],
        },
      ],
    });

  it("leaves the weight empty when none is known, and does not send a zero", () => {
    const draft = session(null);
    expect(draft.exercises[0].sets[0].weightKg).toBeUndefined();
    expect(session(55).exercises[0].sets[0].weightKg).toBe(55);
  });

  it("gives an added set the empty weight too", () => {
    const draft = session(null);
    const next = workoutDraftReducer(draft, {
      type: "add-set",
      exerciseUid: draft.exercises[0].uid,
    });
    expect(next.exercises[0].sets[1].weightKg).toBeUndefined();
  });
});
