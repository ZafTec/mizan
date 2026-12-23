import { describe, expect, it } from "vitest";
import {
  EMPTY_GOAL_VALUES,
  goalValues,
  validateGoal,
  withCleanNumbers,
} from "./fields";

const values = (patch: Partial<typeof EMPTY_GOAL_VALUES>) => ({
  ...EMPTY_GOAL_VALUES,
  ...patch,
});

describe("the goal form keeps the bounds its number inputs had", () => {
  it.each([
    [{ calories: "2 200", protein: "150,5" }, {}],
    [{ calories: "-5" }, { calories: "Calories must be at least 0" }],
    [
      { targetWeight: "12" },
      { targetWeight: "Target weight must be at least 20" },
    ],
    [
      { targetBodyFatPercentage: "61" },
      { targetBodyFatPercentage: "Target body fat must be between 1 and 60" },
    ],
    [
      { targetMuscleMassKg: "0,5" },
      { targetMuscleMassKg: "Target muscle mass must be between 1 and 200" },
    ],
    [
      { targetProteinCalorieRatio: "101" },
      {
        targetProteinCalorieRatio:
          "Target P/Cal ratio must be between 1 and 100",
      },
    ],
    [{ fat: "lots" }, { fat: "Fat must be a number" }],
    [{}, {}],
  ])("%j gives %j", (patch, errors) => {
    expect(validateGoal(values(patch))).toEqual(errors);
  });

  it("sends the clean numbers", () => {
    const form = new FormData();
    form.set("calories", " 2 200 kcal");
    form.set("targetWeight", "72,5");
    form.set("goalType", "maintenance");
    const data = withCleanNumbers(form);
    expect(data.get("calories")).toBe("2200");
    expect(data.get("targetWeight")).toBe("72.5");
    expect(data.get("fiber")).toBe("");
    expect(data.get("goalType")).toBe("maintenance");
  });

  it("fills the form from a saved goal", () => {
    expect(
      goalValues({ targetCalories: 2200, targetProteinGrams: 140.5 }),
    ).toEqual(values({ calories: "2200", protein: "140.5" }));
  });
});
