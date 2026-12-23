/**
 * The share of the typed calories each macro target takes, for the split bar.
 *
 * The API has no endpoint for this yet: the same energy factors live in the
 * backend's GoalHints (Mizan.Domain/Goals/GoalHints.cs: protein 4, carbs 4,
 * fat 9 kcal per gram), which warns on save when targets and calories
 * disagree. The page already turned protein grams into kcal at 4 kcal/g for
 * its P/Cal hint; this keeps that one conversion in one place for all three.
 */
export const KCAL_PER_GRAM = { protein: 4, carbs: 4, fat: 9 } as const;

export type MacroKey = keyof typeof KCAL_PER_GRAM;
export const MACRO_ORDER: readonly MacroKey[] = ["protein", "carbs", "fat"];

export interface MacroSegment {
  key: MacroKey;
  grams: number | null;
  /** Share of the typed calories, 0-100+, or null without calories or grams. */
  percent: number | null;
}

export interface MacroSplit {
  calories: number | null;
  segments: MacroSegment[];
  /** True when the three targets add up to more energy than the calories typed. */
  over: boolean;
}

export function macroSplit(
  calories: number | null,
  grams: Record<MacroKey, number | null>,
): MacroSplit {
  const usable = calories !== null && calories > 0 ? calories : null;
  const segments = MACRO_ORDER.map((key) => {
    const g = grams[key];
    return {
      key,
      grams: g,
      percent:
        usable !== null && g !== null && g >= 0
          ? ((g * KCAL_PER_GRAM[key]) / usable) * 100
          : null,
    };
  });
  const total = segments.reduce((sum, s) => sum + (s.percent ?? 0), 0);
  return { calories: usable, segments, over: total > 100.5 };
}

/** The P/Cal hint: grams of protein that make `ratio` percent of the calories. */
export function proteinForRatio(
  ratio: number | null,
  calories: number | null,
): number | null {
  if (ratio !== null && ratio > 0 && calories !== null && calories > 0) {
    return Math.round(((ratio / 100) * calories) / KCAL_PER_GRAM.protein);
  }
  return null;
}
