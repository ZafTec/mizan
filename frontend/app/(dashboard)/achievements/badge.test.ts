import { describe, expect, test } from "bun:test";
import { foldingBadge, largeBadge, stepAt } from "./badge";

describe("a badge's pictures", () => {
  test("a shipped badge has a large and a folding one", () => {
    const small = "https://mizan.test/badges/128/achievement-first-meal.png";
    expect(largeBadge(small)).toBe(
      "https://mizan.test/badges/512/achievement-first-meal.png",
    );
    expect(foldingBadge(small)).toBe(
      "https://mizan.test/badges/fold/achievement-first-meal.webp",
    );
  });

  test("an uploaded badge is shown as it is", () => {
    const uploaded = "https://media.mizan.test/achievements/gym.png";
    expect(largeBadge(uploaded)).toBe(uploaded);
  });
});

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
