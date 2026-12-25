import Link from "next/link";
import type { getDayDiary, getLogGoal } from "@/data/log";

/** The day's calories against the target and the pace of the day, then each macro against its own. */
export function DailyNutrition({
  totals,
  goal,
  hour,
}: {
  totals: Awaited<ReturnType<typeof getDayDiary>>["totals"];
  goal: Awaited<ReturnType<typeof getLogGoal>>;
  /** The person's hour now, or null for a day that has passed. */
  hour: number | null;
}) {
  const pace =
    hour === null
      ? null
      : Math.min(95, Math.max(8, Math.round((hour / 22) * 100)));
  const caloriesTarget = goal?.targetCalories ?? 0;
  const caloriesDiff =
    caloriesTarget > 0 ? Math.round(caloriesTarget - totals.calories) : null;
  const nutrients = [
    {
      name: "Protein",
      value: totals.protein,
      target: goal?.targetProteinGrams,
      unit: "g",
      color: "var(--protein)",
    },
    {
      name: "Carbs",
      value: totals.carbs,
      target: goal?.targetCarbsGrams,
      unit: "g",
      color: "var(--carbs)",
    },
    {
      name: "Fat",
      value: totals.fat,
      target: goal?.targetFatGrams,
      unit: "g",
      color: "var(--fat)",
    },
  ];
  return (
    <section
      aria-label="Daily nutrition"
      className="mb-8 grid grid-cols-1 items-center gap-6 border-t-[1.5px] border-b border-t-foreground border-b-border pt-5 pb-6 lg:grid-cols-[1.15fr_1.85fr] lg:gap-10"
    >
      <div>
        <p className="eyebrow">
          {caloriesTarget > 0
            ? caloriesDiff !== null && caloriesDiff < 0
              ? "Calories over"
              : "Calories remaining"
            : "Calories"}
        </p>
        <p className="tabular-nums mt-1.5 text-[38px] leading-none font-semibold tracking-[-0.03em] sm:text-[44px]">
          {caloriesTarget > 0
            ? Math.abs(caloriesDiff ?? 0).toLocaleString()
            : Math.round(totals.calories).toLocaleString()}
          <span className="ml-1.5 text-sm font-normal tracking-normal text-muted-foreground">
            {caloriesTarget > 0
              ? caloriesDiff !== null && caloriesDiff < 0
                ? "kcal over"
                : "kcal left"
              : "kcal"}
          </span>
        </p>
        {caloriesTarget > 0 ? (
          <>
            <div
              className="relative mt-3 h-1.5 overflow-visible rounded-[1px] bg-muted"
              role="meter"
              aria-label="Calories"
              aria-valuenow={Math.round(totals.calories)}
              aria-valuemin={0}
              aria-valuemax={Math.max(
                caloriesTarget,
                Math.round(totals.calories),
              )}
              aria-valuetext={`${Math.round(totals.calories)} of ${caloriesTarget} kcal`}
            >
              <span
                className="block h-full rounded-[1px]"
                style={{
                  width: `${Math.min(100, (totals.calories / caloriesTarget) * 100)}%`,
                  background:
                    totals.calories > caloriesTarget
                      ? "var(--destructive)"
                      : "var(--foreground)",
                }}
              />
              {pace !== null && (
                <span
                  aria-hidden="true"
                  className="absolute -top-1 -bottom-1 w-[2px] bg-teal"
                  style={{ left: `${pace}%` }}
                />
              )}
            </div>
            <p className="tabular-nums mt-2 text-xs text-muted-foreground">
              {Math.round(totals.calories).toLocaleString()} /{" "}
              {caloriesTarget.toLocaleString()} kcal eaten
            </p>
          </>
        ) : (
          <p className="mt-2 text-xs text-muted-foreground">
            <Link href="/goal" className="text-link">
              Set your targets
            </Link>{" "}
            for remaining calories and pacing.
          </p>
        )}
      </div>
      <div className="grid grid-cols-3 gap-4 sm:gap-6">
        {nutrients.map((nutrient) => {
          const left =
            nutrient.target && nutrient.target > 0
              ? Math.round(nutrient.target - nutrient.value)
              : null;
          return (
            <div key={nutrient.name} className="min-w-0">
              <div className="flex items-baseline justify-between gap-2 text-xs">
                <span className="font-semibold text-foreground">
                  {nutrient.name}
                </span>
                {left !== null && (
                  <span className="tabular-nums text-muted-foreground max-sm:hidden">
                    {left >= 0 ? `${left} g left` : `${Math.abs(left)} g over`}
                  </span>
                )}
              </div>
              <p className="tabular-nums mt-1 mb-2 text-[20px] leading-tight font-semibold tracking-[-0.02em] sm:text-[22px]">
                {Math.round(nutrient.value).toLocaleString()}
                <span className="ml-1 text-xs font-normal text-muted-foreground">
                  {nutrient.target
                    ? `/ ${nutrient.target.toLocaleString()} ${nutrient.unit}`
                    : nutrient.unit}
                </span>
              </p>
              {nutrient.target && nutrient.target > 0 ? (
                <div
                  className="h-1 overflow-hidden rounded-[1px] bg-muted"
                  role="meter"
                  aria-label={nutrient.name}
                  aria-valuenow={Math.round(nutrient.value)}
                  aria-valuemin={0}
                  aria-valuemax={Math.max(
                    nutrient.target,
                    Math.round(nutrient.value),
                  )}
                  aria-valuetext={`${Math.round(nutrient.value)} of ${nutrient.target} ${nutrient.unit}`}
                >
                  <span
                    className="block h-full"
                    style={{
                      width: `${Math.min(100, (nutrient.value / nutrient.target) * 100)}%`,
                      background: nutrient.color,
                    }}
                  />
                </div>
              ) : null}
            </div>
          );
        })}
      </div>
    </section>
  );
}
