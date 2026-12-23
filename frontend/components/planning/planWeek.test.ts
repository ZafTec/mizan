import { describe, expect, it } from "vitest";
import type { PlanDay } from "@/lib/api/mealPlans";
import { dayLabel, planWeek } from "./planWeek";

const days = (count: number): PlanDay[] =>
  Array.from({ length: count }, (_, dayIndex) => ({
    dayIndex,
    date: null,
    slots: [],
    totals: {
      calories: 0,
      proteinGrams: 0,
      carbsGrams: 0,
      fatGrams: 0,
      fiberGrams: 0,
    },
    unresolvedCount: 0,
    entryCount: 0,
    loggedCount: 0,
    violations: [],
  }));

const indexes = (week: PlanDay[]) => week.map((day) => day.dayIndex);

describe("the week the strip shows", () => {
  it("shows a week-long or shorter plan whole, in day order", () => {
    expect(indexes(planWeek(days(7).reverse(), 3))).toEqual([
      0, 1, 2, 3, 4, 5, 6,
    ]);
    expect(indexes(planWeek(days(3), 1))).toEqual([0, 1, 2]);
  });

  it.each([
    [0, 0],
    [6, 0],
    [7, 7],
    [12, 7],
    // The last, shorter week shows the plan's last seven days.
    [15, 9],
    // Today outside the plan: its first week.
    [-1, 0],
  ])("in a 16-day plan, day %i shows the week from day %i", (today, from) => {
    const week = planWeek(days(16), today);
    expect(indexes(week)).toEqual(
      Array.from({ length: 7 }, (_, i) => from + i),
    );
  });
});

describe("a day's label", () => {
  it("reads the plan date as a calendar day, whatever the zone", () => {
    expect(dayLabel("2026-12-21")).toEqual({
      weekday: "Mon",
      day: "21",
      full: "Monday, Dec 21",
    });
  });
});
