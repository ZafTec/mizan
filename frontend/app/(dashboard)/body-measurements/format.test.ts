import { describe, expect, it } from "vitest";
import type { BodyMeasurement } from "@/data/bodyMeasurement";
import { measurementFacts, otherMetrics, since, withUnit } from "./format";

const day = (n: number) => `2026-12-${String(n).padStart(2, "0")}`;
const row = (n: number, patch: Partial<BodyMeasurement>): BodyMeasurement => ({
  id: `m-${n}`,
  date: day(n),
  ...patch,
});

describe("the measurement strip", () => {
  it("leads with the latest weight, its change over the period and the waist", () => {
    const facts = measurementFacts([
      row(20, { weightKg: 74.2, waistCm: 80.5 }),
      row(12, { weightKg: 74.6000000000001, waistCm: 81 }),
      row(4, { weightKg: 75.6 }),
    ]);
    expect(facts.map((f) => [f.label, f.value, f.unit])).toEqual([
      ["Weight", "74.2", "kg"],
      ["Change", "−1.4", "kg"],
      ["Waist", "80.5", "cm"],
    ]);
    expect(facts[1].note).toMatch(/^Since /);
    expect(facts[2].note).toBe("−0.5 cm since last");
  });

  it("falls back to body fat when no waist was taken", () => {
    const facts = measurementFacts([
      row(20, { weightKg: 74, bodyFatPercentage: 18 }),
      row(10, { bodyFatPercentage: 18.4 }),
    ]);
    expect(facts[2]).toMatchObject({
      label: "Body fat",
      value: "18",
      note: "−0.4 % since last",
    });
    expect(facts[1]).toMatchObject({
      value: null,
      note: "After a second weigh-in",
    });
  });

  it("is empty without measurements", () => {
    expect(measurementFacts([]).map((f) => f.value)).toEqual([
      null,
      null,
      null,
    ]);
  });
});

describe("a phone row", () => {
  it("lists only what was measured, one decimal each", () => {
    expect(
      otherMetrics(
        row(1, { weightKg: 70, bodyFatPercentage: 17.25, hipsCm: 96 }),
      ),
    ).toEqual(["body fat 17.3%", "hips 96 cm"]);
  });

  it("reads change in words", () => {
    expect(since(80, 80.02, "cm")).toBe("No change since last");
    expect(since(80, null, "cm")).toBeNull();
    expect(withUnit(null, "kg")).toBe("—");
  });
});
