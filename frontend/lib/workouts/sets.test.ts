import { expect, it } from "vitest";
import { describeSet } from "./sets";

it.each([
  [{ reps: 8, weightKg: 60 }, "60 kg × 8"],
  [{ reps: 30, weightKg: 0 }, "30 reps"],
  [{ durationSeconds: 45 }, "45 s"],
  [{ distanceMeters: 5000, durationSeconds: 1680 }, "5 km in 28:00"],
])("describes %o as %s", (set, text) => {
  expect(describeSet(set)).toBe(text);
});
