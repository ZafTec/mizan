import { describe, expect, it } from "vitest";
import { macroSplit, proteinForRatio } from "./macroSplit";

describe("the macro split reads the typed calories", () => {
  it("gives each macro its share of the calories, in order", () => {
    const split = macroSplit(2000, { protein: 150, carbs: 200, fat: 60 });
    expect(split.segments.map((s) => [s.key, s.percent])).toEqual([
      ["protein", 30],
      ["carbs", 40],
      ["fat", 27],
    ]);
    expect(split.over).toBe(false);
  });

  it("says when the targets add up to more than the calories", () => {
    expect(macroSplit(1000, { protein: 150, carbs: 200, fat: 60 }).over).toBe(
      true,
    );
  });

  it("has no shares without calories", () => {
    const split = macroSplit(null, { protein: 150, carbs: null, fat: 60 });
    expect(split.segments.map((s) => s.percent)).toEqual([null, null, null]);
  });

  it("keeps the P/Cal hint the page always gave", () => {
    expect(proteinForRatio(30, 2000)).toBe(150);
    expect(proteinForRatio(null, 2000)).toBeNull();
  });
});
