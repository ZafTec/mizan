import * as z from "@/lib/zod";
import type { GenerateMealPlanRequest } from "@/lib/api/mealPlans";
import { MACRO_MODES, peopleText } from "@/lib/planning/rules";

const optionalTarget = (label: string, max: number) =>
  z
    .string()
    .trim()
    .transform((value) => (value === "" ? null : Number(value)))
    .refine(
      (value) =>
        value === null || (Number.isFinite(value) && value > 0 && value <= max),
      `${label} must be a number above zero`,
    );

/**
 * The "Draft with the assistant" form as typed: strings from inputs, checked
 * here and shaped into the generate request. The API validates again and owns
 * every rule; this only names what is wrong before the metered round trip. A
 * weekly budget becomes the one budget ceiling and a daily budget the ceiling
 * for each day, both in the price region's currency.
 */
export type DraftFormValues = {
  name: string;
  startDate: string;
  durationDays: string;
  people: string;
  weeklyBudget: string;
  dailyBudget: string;
  preference: string;
  /** None follows the goal's calories and protein when no target is typed (#220). */
  macroMode: (typeof MACRO_MODES)[number];
  targetCalories: string;
  targetProtein: string;
};

export type DraftFormErrors = Partial<Record<keyof DraftFormValues, string>>;

export const MAX_DRAFT_DAYS = 14;

const draftSchema = z.object({
  name: z.string().trim().max(120, "Keep the name under 120 characters"),
  startDate: z.string().regex(/^\d{4}-\d{2}-\d{2}$/, "Pick a start date"),
  durationDays: z
    .string()
    .trim()
    .min(1, "Length is a number of days")
    .transform(Number)
    .refine(Number.isInteger, "Length is a whole number of days")
    .refine(
      (days) => days >= 1 && days <= MAX_DRAFT_DAYS,
      `A drafted plan runs 1 to ${MAX_DRAFT_DAYS} days`,
    ),
  people: peopleText,
  weeklyBudget: z
    .string()
    .trim()
    .transform((value) => (value === "" ? null : Number(value)))
    .refine(
      (value) => value === null || Number.isFinite(value),
      "Weekly budget must be a number",
    )
    .refine(
      (value) => value === null || (value > 0 && value <= 1_000_000),
      "Weekly budget must be above zero",
    ),
  dailyBudget: z
    .string()
    .trim()
    .transform((value) => (value === "" ? null : Number(value)))
    .refine(
      (value) => value === null || Number.isFinite(value),
      "Daily budget must be a number",
    )
    .refine(
      (value) => value === null || (value > 0 && value <= 1_000_000),
      "Daily budget must be above zero",
    ),
  preference: z
    .string()
    .trim()
    .max(1000, "Keep what you would like under 1,000 characters"),
  macroMode: z.enum(MACRO_MODES),
  targetCalories: optionalTarget("Calories", 10_000),
  targetProtein: optionalTarget("Protein", 1_000),
});

export function emptyDraftForm(today: string): DraftFormValues {
  return {
    name: "",
    startDate: today,
    durationDays: "7",
    people: "1",
    weeklyBudget: "",
    dailyBudget: "",
    preference: "",
    macroMode: "None",
    targetCalories: "",
    targetProtein: "",
  };
}

export function parseDraftForm(
  values: DraftFormValues,
):
  | { request: GenerateMealPlanRequest; errors: null }
  | { request: null; errors: DraftFormErrors } {
  const result = draftSchema.safeParse(values);
  if (!result.success) {
    const errors: DraftFormErrors = {};
    for (const issue of result.error.issues) {
      const key = issue.path[0] as keyof DraftFormValues | undefined;
      if (key && !errors[key]) errors[key] = issue.message;
    }
    return { request: null, errors };
  }
  const value = result.data;
  return {
    errors: null,
    request: {
      name: value.name || null,
      startDate: value.startDate,
      durationDays: value.durationDays,
      people: value.people,
      preference: value.preference || null,
      budgetCeilings: value.weeklyBudget === null ? [] : [value.weeklyBudget],
      dailyBudget: value.dailyBudget,
      // No rules at all lets the API hold the draft to the goal.
      rules:
        value.macroMode === "None" &&
        value.targetCalories === null &&
        value.targetProtein === null
          ? undefined
          : {
              macroMode: value.macroMode,
              targetCalories: value.targetCalories,
              targetProtein: value.targetProtein,
              allowedFoodIds: [],
              forbiddenFoodIds: [],
              prepStyle: "Daily",
              batchDays: [],
            },
    },
  };
}

/** How a plan the assistant drafted is labelled wherever it is listed or shown. */
export const DRAFTED_BY_ASSISTANT = "Drafted by the assistant";

/** Whether the plan came from generation: the API sets `generatedFrom` only then. */
export function isGenerated(plan: { generatedFrom?: unknown }): boolean {
  return plan.generatedFrom != null;
}
