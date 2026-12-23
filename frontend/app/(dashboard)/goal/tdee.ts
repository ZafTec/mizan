/**
 * The TDEE estimate the Goals page has always made in the browser
 * (Mifflin-St Jeor times an activity factor). Moved here unchanged from the
 * old single-file page; it only suggests a number for the calories field.
 */
export const ACTIVITY_FACTORS = {
  sedentary: { label: "Sedentary (desk job, little/no exercise)", value: 1.2 },
  light: { label: "Light (exercise 1–3 days/week)", value: 1.375 },
  moderate: { label: "Moderate (exercise 3–5 days/week)", value: 1.55 },
  active: { label: "Active (hard exercise 6–7 days/week)", value: 1.725 },
  extra: {
    label: "Extra active (very hard exercise + physical job)",
    value: 1.9,
  },
} as const;

export type ActivityKey = keyof typeof ACTIVITY_FACTORS;

export function calcTDEE(
  sex: "male" | "female",
  age: number,
  weightKg: number,
  heightCm: number,
  activity: ActivityKey,
): number {
  const bmr =
    sex === "male"
      ? 10 * weightKg + 6.25 * heightCm - 5 * age + 5
      : 10 * weightKg + 6.25 * heightCm - 5 * age - 161;
  return Math.round(bmr * ACTIVITY_FACTORS[activity].value);
}

export interface TdeeInput {
  sex: "male" | "female";
  age: number | null;
  weight: number | null;
  weightUnit: "kg" | "lb";
  heightCm: number | null;
  heightFt: number | null;
  heightIn: number | null;
  heightUnit: "cm" | "ft";
  activity: ActivityKey;
}

/** The estimate for what was typed, or null until age, weight and height are there. */
export function estimateTdee(input: TdeeInput): number | null {
  const a = input.age === null ? NaN : Math.trunc(input.age);
  const w = input.weight ?? NaN;
  const hCm =
    input.heightUnit === "cm"
      ? (input.heightCm ?? NaN)
      : Math.trunc(input.heightFt ?? 0) * 30.48 + (input.heightIn ?? 0) * 2.54;
  const wKg = input.weightUnit === "lb" ? w * 0.453592 : w;
  if (!isNaN(a) && a > 0 && !isNaN(wKg) && wKg > 0 && hCm > 0) {
    return calcTDEE(input.sex, a, wKg, hCm, input.activity);
  }
  return null;
}
