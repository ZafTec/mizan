import { describe, expect, it } from "vitest";
import { proteinForRatio, toSplit } from "./macroSplit";

describe("the macro split shows the API's shares beside the typed grams", () => {
  it("keeps protein, carbs and fat in that order", () => {
    const split = toSplit(
      2000,
      { protein: 150, carbs: 200, fat: 60 },
      { proteinPercent: 30, carbsPercent: 40, fatPercent: 27, over: false },
    );
    expect(split.segments.map((s) => [s.key, s.grams, s.percent])).toEqual([
      ["protein", 150, 30],
      ["carbs", 200, 40],
      ["fat", 60, 27],
    ]);
    expect(split.over).toBe(false);
  });

  it("has no shares before the API answers or without calories", () => {
    const split = toSplit(null, { protein: 150, carbs: null, fat: 60 }, null);
    expect(split.calories).toBeNull();
    expect(split.segments.map((s) => s.percent)).toEqual([null, null, null]);
  });

  it("keeps the P/Cal hint the page always gave", () => {
    expect(proteinForRatio(30, 2000)).toBe(150);
    expect(proteinForRatio(null, 2000)).toBeNull();
  });
});
