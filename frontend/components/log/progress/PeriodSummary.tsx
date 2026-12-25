import type { DailyNutritionSummary } from "@/data/meal";
import type { ChartTargets, WeightPoint } from "./types";

/** The period in four figures. */
export function PeriodSummary({
  loggedDays,
  weightPoints,
  workoutCount,
  days,
  targets,
}: {
  loggedDays: DailyNutritionSummary[];
  weightPoints: WeightPoint[];
  workoutCount: number;
  days: number;
  targets?: ChartTargets;
}) {
  const avgCalories = average(loggedDays.map((d) => d.calories));
  const avgProtein = average(loggedDays.map((d) => d.protein));
  const proteinHitDays = targets?.protein
    ? loggedDays.filter((d) => d.protein >= targets.protein!).length
    : null;
  const weightDelta =
    weightPoints.length > 1
      ? Math.round(
          (weightPoints.at(-1)!.rollingAvg - weightPoints[0].rollingAvg) * 10,
        ) / 10
      : null;

  return (
    <section
      aria-label="Period summary"
      className="grid grid-cols-2 gap-5 border-t-[1.5px] border-b border-t-foreground border-b-border py-5 sm:grid-cols-4 sm:gap-6"
    >
      <div>
        <p className="eyebrow">Avg calories</p>
        <p className="tabular-nums mt-1.5 text-[26px] leading-none font-semibold">
          {avgCalories !== null ? avgCalories.toLocaleString() : "—"}
          {avgCalories !== null && (
            <span className="ml-1 text-xs font-normal text-muted-foreground">
              kcal
            </span>
          )}
        </p>
        {avgCalories !== null && targets?.calories && (
          <p className="tabular-nums mt-1.5 text-xs text-teal">
            {avgCalories - targets.calories > 0 ? "+" : ""}
            {Math.round(
              avgCalories - targets.calories,
            ).toLocaleString()} vs {targets.calories.toLocaleString()} target
          </p>
        )}
      </div>
      <div>
        <p className="eyebrow">Avg protein</p>
        <p className="tabular-nums mt-1.5 text-[26px] leading-none font-semibold">
          {avgProtein !== null ? avgProtein : "—"}
          {avgProtein !== null && (
            <span className="ml-1 text-xs font-normal text-muted-foreground">
              g
            </span>
          )}
        </p>
        {proteinHitDays !== null && loggedDays.length > 0 && (
          <p className="tabular-nums mt-1.5 text-xs text-teal">
            Hit target {proteinHitDays} / {loggedDays.length} days
          </p>
        )}
      </div>
      <div>
        <p className="eyebrow">Weight trend</p>
        <p className="tabular-nums mt-1.5 text-[26px] leading-none font-semibold">
          {weightDelta !== null
            ? `${weightDelta > 0 ? "+" : ""}${weightDelta}`
            : weightPoints.length === 1
              ? weightPoints[0].weight
              : "—"}
          {weightPoints.length > 0 && (
            <span className="ml-1 text-xs font-normal text-muted-foreground">
              kg
            </span>
          )}
        </p>
        {weightPoints.length > 1 && (
          <p className="tabular-nums mt-1.5 text-xs text-muted-foreground">
            {weightPoints[0].rollingAvg} → {weightPoints.at(-1)!.rollingAvg} kg
            (7d avg)
          </p>
        )}
      </div>
      <div>
        <p className="eyebrow">Workouts</p>
        <p className="tabular-nums mt-1.5 text-[26px] leading-none font-semibold">
          {workoutCount}
        </p>
        <p className="tabular-nums mt-1.5 text-xs text-muted-foreground">
          {((workoutCount / days) * 7).toFixed(1)} sessions / week
        </p>
      </div>
    </section>
  );
}

function average(values: number[]) {
  return values.length
    ? Math.round(values.reduce((sum, value) => sum + value, 0) / values.length)
    : null;
}
