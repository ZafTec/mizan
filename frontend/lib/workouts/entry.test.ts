import { describe, expect, it } from "vitest";
import type { WorkoutSummaryDto } from "@/types/workout";
import {
  addSet,
  exercisesOf,
  newExercise,
  problemWith,
  toBody,
  trackAs,
} from "./entry";

const bench = { id: "bench", name: "Bench press", tracking: "WeightReps" };

const logged: WorkoutSummaryDto = {
  id: "w1",
  name: "Upper body",
  workoutDate: "2026-07-10",
  templateId: "t1",
  bodyweightKg: 80,
  startedAt: "2026-07-10T08:00:00Z",
  completedAt: "2026-07-10T08:50:00Z",
  durationMinutes: 50,
  caloriesBurned: 300,
  notes: null,
  createdAt: "2026-07-10T08:50:00Z",
  completedSets: 1,
  volumeKg: 480,
  exercises: [
    {
      id: "e1",
      exerciseId: "bench",
      exerciseName: "Bench press",
      category: "Strength",
      sortOrder: 0,
      notes: "Slow",
      supersetWithNext: true,
      tracking: "WeightReps",
      sets: [
        {
          setNumber: 1,
          reps: 8,
          weightKg: 60,
          resistanceLevel: 3,
          completedAt: "2026-07-10T08:10:00Z",
          completed: true,
          kind: "Failure",
          rpe: 9.5,
        },
        {
          setNumber: 2,
          reps: 8,
          weightKg: 60,
          completed: false,
          kind: "Working",
        },
      ],
    },
    {
      id: "e2",
      exerciseId: "row",
      exerciseName: "Row",
      category: "Strength",
      sortOrder: 1,
      supersetWithNext: false,
      tracking: "WeightReps",
      sets: [
        {
          setNumber: 1,
          reps: 10,
          weightKg: 40,
          completed: true,
          kind: "Working",
        },
      ],
    },
  ],
};
const fields = {
  name: " Push ",
  workoutDate: "2026-07-09",
  durationMinutes: 45,
  notes: " ",
};

describe("a workout typed in afterwards", () => {
  it("starts the next set from the last one", () => {
    const one = newExercise(bench);
    one.sets[0] = { ...one.sets[0], reps: 8, weightKg: 60 };
    const [first, second] = addSet(one).sets;
    expect(second).toMatchObject({ reps: 8, weightKg: 60, completed: true });
    expect(second.key).not.toBe(first.key);
  });

  it("drops what another way of recording does not hold", () => {
    const one = newExercise(bench);
    one.sets[0] = { ...one.sets[0], reps: 8, weightKg: 60 };
    expect(trackAs(one, "Reps").sets[0]).toMatchObject({
      reps: 8,
      weightKg: null,
    });
  });

  it("says what is missing before it is sent", () => {
    const empty = newExercise(bench);
    expect(problemWith([])).toBe("Add at least one exercise.");
    expect(problemWith([empty])).toBe(
      "Fill in set 1 of Bench press, or remove it.",
    );
    expect(problemWith([{ ...empty, sets: [] }])).toContain("Bench press");
    empty.sets[0].weightKg = 60;
    expect(problemWith([empty])).not.toBeNull();
    empty.sets[0].reps = 8;
    expect(problemWith([empty])).toBeNull();
  });
});

describe("a logged workout being corrected", () => {
  it("sends back everything the form does not show", () => {
    const body = toBody(fields, exercisesOf(logged), logged);
    expect(body).toMatchObject({
      name: "Push",
      workoutDate: "2026-07-09",
      durationMinutes: 45,
      notes: null,
      templateId: "t1",
      bodyweightKg: 80,
      startedAt: "2026-07-10T08:00:00Z",
      completedAt: "2026-07-10T08:50:00Z",
      caloriesBurned: 300,
    });
    expect(body.exercises[0]).toEqual({
      exerciseId: "bench",
      notes: "Slow",
      supersetWithNext: true,
      sets: [
        {
          reps: 8,
          weightKg: 60,
          resistanceLevel: 3,
          completedAt: "2026-07-10T08:10:00Z",
          completed: true,
          kind: "Failure",
          rpe: 9.5,
        },
        { reps: 8, weightKg: 60, completed: false, kind: "Working" },
      ],
    });
  });

  it("pairs the last exercise with nothing once the one after it is gone", () => {
    const [first] = exercisesOf(logged);
    expect(toBody(fields, [first], logged).exercises[0].supersetWithNext).toBe(
      false,
    );
  });
});
