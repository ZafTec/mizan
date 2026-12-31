import { describe, expect, test } from "bun:test";
import { stepAt } from "./badge";

describe("the step on screen", () => {
  const steps = [{ startsAt: 3.4 }, { startsAt: 8 }, { startsAt: 12.5 }];

  test.each([
    [0, -1],
    [3.4, 0],
    [7.96, 1],
    [11, 1],
    [90, 2],
  ])("at %p seconds it is step %p", (seconds, index) => {
    expect(stepAt(steps, seconds)).toBe(index);
  });
});
