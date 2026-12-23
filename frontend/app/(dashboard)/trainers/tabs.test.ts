import { describe, expect, it } from "vitest";
import { activeCoachingTab } from "./tabs";

describe("the coaching tab a page marks as current", () => {
  const cases: [string | null, string | null][] = [
    ["/trainers", "/trainers"],
    ["/trainers/my-trainer", "/trainers/my-trainer"],
    ["/trainers/requests", "/trainers/requests"],
    ["/trainers/requests/extra", "/trainers/requests"],
    ["/trainersx", null],
    ["/today", null],
    [null, null],
  ];
  for (const [path, tab] of cases)
    it(`${path} marks ${tab}`, () => expect(activeCoachingTab(path)).toBe(tab));
});
