import { cleanNumberText } from "./numbers";

/**
 * Every number the goal form sends, with the bounds the page's number inputs
 * always enforced (they were `min`/`max` on `type="number"` fields). The
 * fields are text now so "72,5" and "2 200" are accepted, so the bounds are
 * checked here before the form is sent.
 */
export const GOAL_NUMBER_FIELDS = {
  calories: { label: "Calories", min: 0 },
  protein: { label: "Protein", min: 0 },
  carbs: { label: "Carbs", min: 0 },
  fat: { label: "Fat", min: 0 },
  fiber: { label: "Fiber", min: 0 },
  targetProteinCalorieRatio: { label: "Target P/Cal ratio", min: 1, max: 100 },
  targetWeight: { label: "Target weight", min: 20 },
  targetBodyFatPercentage: { label: "Target body fat", min: 1, max: 60 },
  targetMuscleMassKg: { label: "Target muscle mass", min: 1, max: 200 },
} as const satisfies Record<
  string,
  { label: string; min: number; max?: number }
>;

export type GoalNumberField = keyof typeof GOAL_NUMBER_FIELDS;
export type GoalValues = Record<GoalNumberField, string>;

export const EMPTY_GOAL_VALUES: GoalValues = {
  calories: "",
  protein: "",
  carbs: "",
  fat: "",
  fiber: "",
  targetProteinCalorieRatio: "",
  targetWeight: "",
  targetBodyFatPercentage: "",
  targetMuscleMassKg: "",
};

/** A message per field that cannot be sent; empty fields are left to the server. */
export function validateGoal(
  values: GoalValues,
): Partial<Record<GoalNumberField, string>> {
  const errors: Partial<Record<GoalNumberField, string>> = {};
  for (const [name, spec] of Object.entries(GOAL_NUMBER_FIELDS) as [
    GoalNumberField,
    { label: string; min: number; max?: number },
  ][]) {
    const text = cleanNumberText(values[name]);
    if (text === "") continue;
    if (text === null) {
      errors[name] = `${spec.label} must be a number`;
      continue;
    }
    const value = Number(text);
    if (spec.max !== undefined && (value < spec.min || value > spec.max)) {
      errors[name] =
        `${spec.label} must be between ${spec.min} and ${spec.max}`;
    } else if (value < spec.min) {
      errors[name] = `${spec.label} must be at least ${spec.min}`;
    }
  }
  return errors;
}

/** The form data with every number field's typed text replaced by its clean number. */
export function withCleanNumbers(formData: FormData) {
  for (const name of Object.keys(GOAL_NUMBER_FIELDS) as GoalNumberField[]) {
    const typed = formData.get(name);
    formData.set(
      name,
      cleanNumberText(typeof typed === "string" ? typed : "") ?? "",
    );
  }
  return formData;
}

/** The form's text for a saved goal, each number as the API stored it. */
export function goalValues(goal: {
  targetCalories?: number | null;
  targetProteinGrams?: number | null;
  targetCarbsGrams?: number | null;
  targetFatGrams?: number | null;
  targetFiberGrams?: number | null;
  targetProteinCalorieRatio?: number | null;
  targetWeight?: number | null;
  targetBodyFatPercentage?: number | null;
  targetMuscleMassKg?: number | null;
}): GoalValues {
  const text = (value: number | null | undefined) => value?.toString() ?? "";
  return {
    calories: text(goal.targetCalories),
    protein: text(goal.targetProteinGrams),
    carbs: text(goal.targetCarbsGrams),
    fat: text(goal.targetFatGrams),
    fiber: text(goal.targetFiberGrams),
    targetProteinCalorieRatio: text(goal.targetProteinCalorieRatio),
    targetWeight: text(goal.targetWeight),
    targetBodyFatPercentage: text(goal.targetBodyFatPercentage),
    targetMuscleMassKg: text(goal.targetMuscleMassKg),
  };
}

export const GOAL_TYPES = [
  { value: "weight_loss", label: "Weight Loss" },
  { value: "muscle_gain", label: "Muscle Gain" },
  { value: "maintenance", label: "Maintenance" },
  { value: "general", label: "General Health" },
] as const;

export const goalTypeLabel = (value: string | null | undefined) =>
  GOAL_TYPES.find((type) => type.value === value)?.label ?? null;
