"use client";

import { useMemo, useState } from "react";
import {
  BarChart,
  Bar,
  Cell,
  ComposedChart,
  LineChart,
  Line,
  ReferenceLine,
  Scatter,
  XAxis,
  YAxis,
  CartesianGrid,
  Tooltip,
  ResponsiveContainer,
} from "recharts";
import { formatLogDate, shiftDate } from "@/lib/log-date";
import { dailyWeightTrend, exerciseTrends } from "@/lib/log-trends";
import type { DailyNutritionSummary } from "@/data/meal";
import type { BodyMeasurement } from "@/data/bodyMeasurement";
import type { LogWorkout } from "@/data/log";
import { LogEntryButton } from "@/components/logging/LogEntryButton";
import { Select } from "@/components/ui/select";

const axis = { fill: "var(--muted-foreground)", fontSize: 11 };
const dateTick = (date: string) =>
  formatLogDate(date, { month: "short", day: "numeric" });
const tooltipStyle = {
  background: "var(--popover)",
  color: "var(--popover-foreground)",
  border: "1px solid var(--border)",
  borderRadius: 3,
  fontSize: 12,
};

function DataRows({
  rows,
  columns,
}: {
  rows: Array<{ date: string; [key: string]: string | number | null }>;
  columns: Array<{ key: string; label: string }>;
}) {
  return (
    <details className="mt-3 text-[12px] [&_:is(th,td)]:border-b [&_:is(th,td)]:border-border [&_:is(th,td)]:p-2 [&_:is(th,td)]:text-right [&_:is(th,td):first-child]:text-left [&_summary]:flex [&_summary]:min-h-8 [&_summary]:items-center [&_summary]:text-chart-1 [&_table]:w-full [&_table]:border-collapse">
      <summary>View data</summary>
      <div className="overflow-x-auto">
        <table>
          <thead>
            <tr>
              <th>Date</th>
              {columns.map((column) => (
                <th key={column.key}>{column.label}</th>
              ))}
            </tr>
          </thead>
          <tbody>
            {rows.map((row, index) => (
              <tr key={`${row.date}-${index}`}>
                <td>{dateTick(row.date)}</td>
                {columns.map((column) => (
                  <td className="tabular-nums" key={column.key}>
                    {row[column.key]?.toLocaleString() ?? "—"}
                  </td>
                ))}
              </tr>
            ))}
          </tbody>
        </table>
      </div>
    </details>
  );
}

type Targets = {
  calories?: number | null;
  protein?: number | null;
  weight?: number | null;
};

export default function ProgressCharts({
  nutrition,
  measurements,
  workouts,
  days,
  end,
  targets,
}: {
  nutrition: DailyNutritionSummary[];
  measurements: BodyMeasurement[];
  workouts: LogWorkout[];
  days: number;
  end: string;
  targets?: Targets;
}) {
  const exercises = exerciseTrends(workouts);
  const [exerciseId, setExerciseId] = useState("");
  const [strengthMetric, setStrengthMetric] = useState<
    "estimatedMax" | "volume"
  >("estimatedMax");
  const selected =
    exercises.find((exercise) => exercise.id === exerciseId) ?? exercises[0];

  const weightPoints = useMemo(() => {
    const raw = dailyWeightTrend(measurements);
    return raw.map((point, index) => {
      const window = raw.slice(Math.max(0, index - 6), index + 1);
      const avg =
        window.reduce((sum, item) => sum + item.weight, 0) / window.length;
      return {
        date: point.date,
        weight: point.weight,
        rollingAvg: Math.round(avg * 10) / 10,
      };
    });
  }, [measurements]);

  const nutritionPoints = useMemo(
    () =>
      Array.from({ length: days }, (_, index) => {
        const date = shiftDate(end, index - days + 1);
        const entry = nutrition.find((day) => day.date.slice(0, 10) === date);
        return {
          date,
          calories: entry ? Math.round(entry.calories) : null,
          protein: entry ? Math.round(entry.protein) : null,
        };
      }),
    [nutrition, days, end],
  );

  const loggedDays = nutrition.filter((d) => d.calories > 0);
  const avgCalories = loggedDays.length
    ? Math.round(
        loggedDays.reduce((s, d) => s + d.calories, 0) / loggedDays.length,
      )
    : null;
  const avgProtein = loggedDays.length
    ? Math.round(
        loggedDays.reduce((s, d) => s + d.protein, 0) / loggedDays.length,
      )
    : null;
  const proteinHitDays = targets?.protein
    ? loggedDays.filter((d) => d.protein >= targets.protein!).length
    : null;
  const weightDelta =
    weightPoints.length > 1
      ? Math.round(
          (weightPoints.at(-1)!.rollingAvg - weightPoints[0].rollingAvg) * 10,
        ) / 10
      : null;
  const bestStrength = selected
    ? Math.max(...selected.points.map((p) => p[strengthMetric] ?? 0))
    : 0;
  const sparseNutrition = loggedDays.length > 0 && loggedDays.length < 4;

  return (
    <div className="space-y-8">
      {/* Period KPI Strip */}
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
            <p className="tabular-nums mt-1.5 text-xs text-chart-1">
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
            <p className="tabular-nums mt-1.5 text-xs text-chart-1">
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
              {weightPoints[0].rollingAvg} → {weightPoints.at(-1)!.rollingAvg}{" "}
              kg (7d avg)
            </p>
          )}
        </div>
        <div>
          <p className="eyebrow">Workouts</p>
          <p className="tabular-nums mt-1.5 text-[26px] leading-none font-semibold">
            {workouts.length}
          </p>
          <p className="tabular-nums mt-1.5 text-xs text-muted-foreground">
            {((workouts.length / days) * 7).toFixed(1)} sessions / week
          </p>
        </div>
      </section>

      {sparseNutrition && (
        <p className="border-l-2 border-l-chart-1 bg-surface-inset px-3.5 py-2.5 text-xs text-muted-foreground">
          Showing {loggedDays.length} logged{" "}
          {loggedDays.length === 1 ? "day" : "days"} in this {days}-day window.
          Keep logging to see clear patterns emerge.
        </p>
      )}

      {/* Single-Axis Nutrition Grid */}
      <div className="grid grid-cols-1 gap-6 lg:grid-cols-2">
        <section
          aria-labelledby="calories-trend"
          className="rounded-[3px] border border-border bg-card p-4 sm:p-5"
        >
          <header className="mb-3 flex items-baseline justify-between gap-3">
            <h2 id="calories-trend" className="text-[15px] font-semibold">
              Calories (kcal)
            </h2>
            <span className="tabular-nums text-xs text-muted-foreground">
              {targets?.calories
                ? `Target: ${targets.calories.toLocaleString()} kcal`
                : "Single-axis daily intake"}
            </span>
          </header>
          {nutrition.length ? (
            <>
              <div className="h-52">
                <ResponsiveContainer width="100%" height="100%">
                  <BarChart
                    data={nutritionPoints}
                    margin={{ top: 10, right: 8, left: -12, bottom: 0 }}
                    accessibilityLayer
                  >
                    <CartesianGrid vertical={false} stroke="var(--border)" />
                    <XAxis
                      dataKey="date"
                      tickFormatter={dateTick}
                      tick={axis}
                      tickLine={false}
                      axisLine={false}
                      minTickGap={35}
                    />
                    <YAxis
                      tick={axis}
                      tickLine={false}
                      axisLine={false}
                      width={52}
                    />
                    <Tooltip
                      contentStyle={tooltipStyle}
                      labelFormatter={(label) => dateTick(String(label))}
                    />
                    {targets?.calories ? (
                      <ReferenceLine
                        y={targets.calories}
                        stroke="var(--chart-1)"
                        strokeDasharray="4 4"
                        strokeWidth={1.5}
                      />
                    ) : null}
                    <Bar
                      dataKey="calories"
                      name="Calories (kcal)"
                      radius={[2, 2, 0, 0]}
                      isAnimationActive={false}
                    >
                      {nutritionPoints.map((entry) => (
                        <Cell
                          key={entry.date}
                          fill={
                            targets?.calories &&
                            entry.calories !== null &&
                            entry.calories > targets.calories * 1.05
                              ? "var(--carbs)"
                              : "var(--foreground)"
                          }
                          fillOpacity={0.88}
                        />
                      ))}
                    </Bar>
                  </BarChart>
                </ResponsiveContainer>
              </div>
              <DataRows
                rows={nutritionPoints}
                columns={[{ key: "calories", label: "Calories (kcal)" }]}
              />
            </>
          ) : (
            <div className="log-empty">
              <p className="text-sm text-muted-foreground">
                Your calorie trend starts with a meal.
              </p>
              <LogEntryButton kind="meal" className="text-link mt-2">
                Log a meal
              </LogEntryButton>
            </div>
          )}
        </section>

        <section
          aria-labelledby="protein-trend"
          className="rounded-[3px] border border-border bg-card p-4 sm:p-5"
        >
          <header className="mb-3 flex items-baseline justify-between gap-3">
            <h2 id="protein-trend" className="text-[15px] font-semibold">
              Protein (g)
            </h2>
            <span className="tabular-nums text-xs text-muted-foreground">
              {targets?.protein
                ? `Target: ${targets.protein} g`
                : "Single-axis daily intake"}
            </span>
          </header>
          {nutrition.length ? (
            <>
              <div className="h-52">
                <ResponsiveContainer width="100%" height="100%">
                  <BarChart
                    data={nutritionPoints}
                    margin={{ top: 10, right: 8, left: -12, bottom: 0 }}
                    accessibilityLayer
                  >
                    <CartesianGrid vertical={false} stroke="var(--border)" />
                    <XAxis
                      dataKey="date"
                      tickFormatter={dateTick}
                      tick={axis}
                      tickLine={false}
                      axisLine={false}
                      minTickGap={35}
                    />
                    <YAxis
                      tick={axis}
                      tickLine={false}
                      axisLine={false}
                      width={44}
                      unit="g"
                    />
                    <Tooltip
                      contentStyle={tooltipStyle}
                      labelFormatter={(label) => dateTick(String(label))}
                    />
                    {targets?.protein ? (
                      <ReferenceLine
                        y={targets.protein}
                        stroke="var(--chart-1)"
                        strokeDasharray="4 4"
                        strokeWidth={1.5}
                      />
                    ) : null}
                    <Bar
                      dataKey="protein"
                      name="Protein (g)"
                      radius={[2, 2, 0, 0]}
                      isAnimationActive={false}
                    >
                      {nutritionPoints.map((entry) => (
                        <Cell
                          key={entry.date}
                          fill="var(--protein)"
                          fillOpacity={
                            targets?.protein &&
                            entry.protein !== null &&
                            entry.protein < targets.protein
                              ? 0.45
                              : 1
                          }
                        />
                      ))}
                    </Bar>
                  </BarChart>
                </ResponsiveContainer>
              </div>
              <DataRows
                rows={nutritionPoints}
                columns={[{ key: "protein", label: "Protein (g)" }]}
              />
            </>
          ) : (
            <div className="log-empty">
              <p className="text-sm text-muted-foreground">
                Log meals to track daily protein consistency.
              </p>
            </div>
          )}
        </section>
      </div>

      {/* Bodyweight & Single-Axis Strength Grid */}
      <div className="grid grid-cols-1 gap-6 lg:grid-cols-2">
        <section
          aria-labelledby="weight-trend"
          className="rounded-[3px] border border-border bg-card p-4 sm:p-5"
        >
          <header className="mb-3 flex items-baseline justify-between gap-3">
            <h2 id="weight-trend" className="text-[15px] font-semibold">
              Bodyweight (kg)
            </h2>
            <span className="text-xs text-muted-foreground">
              Raw dots + 7-day rolling line
            </span>
          </header>
          {weightPoints.length ? (
            <>
              <div className="h-52">
                <ResponsiveContainer width="100%" height="100%">
                  <ComposedChart
                    data={weightPoints}
                    margin={{ top: 10, right: 12, left: -12, bottom: 0 }}
                    accessibilityLayer
                  >
                    <CartesianGrid vertical={false} stroke="var(--border)" />
                    <XAxis
                      dataKey="date"
                      tickFormatter={dateTick}
                      tick={axis}
                      tickLine={false}
                      axisLine={false}
                      minTickGap={35}
                    />
                    <YAxis
                      domain={["dataMin - 1", "dataMax + 1"]}
                      tickFormatter={(value: number) =>
                        value.toLocaleString(undefined, {
                          maximumFractionDigits: 1,
                        })
                      }
                      tick={axis}
                      tickLine={false}
                      axisLine={false}
                      width={52}
                    />
                    <Tooltip
                      contentStyle={tooltipStyle}
                      labelFormatter={(label) => dateTick(String(label))}
                    />
                    {targets?.weight ? (
                      <ReferenceLine
                        y={targets.weight}
                        stroke="var(--chart-1)"
                        strokeDasharray="4 4"
                        strokeOpacity={0.75}
                        label={{
                          value: `Goal ${targets.weight} kg`,
                          position: "insideBottomRight",
                          fill: "var(--chart-1)",
                          fontSize: 10,
                        }}
                      />
                    ) : null}
                    <Scatter
                      dataKey="weight"
                      name="Weigh-in (kg)"
                      fill="var(--muted-foreground)"
                      fillOpacity={0.55}
                      isAnimationActive={false}
                    />
                    <Line
                      type="monotone"
                      dataKey="rollingAvg"
                      name="7-day trend (kg)"
                      stroke="var(--chart-1)"
                      strokeWidth={2.5}
                      dot={{ r: 0 }}
                      activeDot={{ r: 4 }}
                      isAnimationActive={false}
                    />
                  </ComposedChart>
                </ResponsiveContainer>
              </div>
              <DataRows
                rows={weightPoints}
                columns={[
                  { key: "weight", label: "Weigh-in (kg)" },
                  { key: "rollingAvg", label: "7-day trend (kg)" },
                ]}
              />
            </>
          ) : (
            <div className="log-empty">
              <p className="text-sm text-muted-foreground">
                Add a weigh-in to start seeing your rolling trend.
              </p>
              <LogEntryButton kind="measurement" className="text-link mt-2">
                Add a measurement
              </LogEntryButton>
            </div>
          )}
        </section>

        <section
          aria-labelledby="strength-trend"
          className="rounded-[3px] border border-border bg-card p-4 sm:p-5"
        >
          <header className="mb-3 flex flex-wrap items-center justify-between gap-2">
            <h2 id="strength-trend" className="text-[15px] font-semibold">
              Strength
            </h2>
            <div
              role="group"
              aria-label="Strength metric"
              className="inline-flex rounded-[3px] bg-muted p-0.5"
            >
              {(
                [
                  { id: "estimatedMax", label: "Est. 1RM" },
                  { id: "volume", label: "Volume" },
                ] as const
              ).map((option) => (
                <button
                  key={option.id}
                  type="button"
                  aria-pressed={strengthMetric === option.id}
                  onClick={() => setStrengthMetric(option.id)}
                  className={`rounded-[2px] px-2.5 py-1 text-xs font-medium transition-colors ${
                    strengthMetric === option.id
                      ? "bg-card text-foreground font-semibold"
                      : "text-muted-foreground hover:text-foreground"
                  }`}
                >
                  {option.label}
                </button>
              ))}
            </div>
          </header>
          {selected ? (
            <>
              <div className="mb-2 flex flex-wrap items-center justify-between gap-2">
                <div className="min-w-[180px]">
                  <label className="sr-only" htmlFor="trend-exercise">
                    Exercise
                  </label>
                  <Select
                    id="trend-exercise"
                    value={selected.id}
                    onChange={setExerciseId}
                    options={exercises.map((exercise) => ({
                      value: exercise.id,
                      label: exercise.name,
                    }))}
                  />
                </div>
                {bestStrength > 0 && (
                  <span className="tabular-nums text-xs font-semibold text-chart-1">
                    Best: {Math.round(bestStrength * 10) / 10} kg
                  </span>
                )}
              </div>
              <div className="h-44">
                <ResponsiveContainer width="100%" height="100%">
                  <LineChart
                    data={selected.points}
                    margin={{ top: 12, right: 12, left: -12, bottom: 0 }}
                    accessibilityLayer
                  >
                    <CartesianGrid vertical={false} stroke="var(--border)" />
                    <XAxis
                      dataKey="date"
                      tickFormatter={dateTick}
                      tick={axis}
                      tickLine={false}
                      axisLine={false}
                      minTickGap={35}
                    />
                    <YAxis
                      tick={axis}
                      tickLine={false}
                      axisLine={false}
                      width={52}
                    />
                    <Tooltip
                      contentStyle={tooltipStyle}
                      labelFormatter={(label) => dateTick(String(label))}
                    />
                    <Line
                      type="monotone"
                      dataKey={strengthMetric}
                      name={
                        strengthMetric === "estimatedMax"
                          ? "Estimated 1RM (kg)"
                          : "Volume (kg)"
                      }
                      stroke="var(--foreground)"
                      strokeWidth={2}
                      dot={(props) => {
                        const isBest =
                          Number(props.payload?.[strengthMetric] ?? 0) ===
                            bestStrength && bestStrength > 0;
                        return (
                          <circle
                            key={`${props.cx}-${props.cy}`}
                            cx={props.cx}
                            cy={props.cy}
                            r={isBest ? 4.5 : 2.5}
                            fill={
                              isBest ? "var(--chart-1)" : "var(--foreground)"
                            }
                          />
                        );
                      }}
                      activeDot={{ r: 5 }}
                      isAnimationActive={false}
                    />
                  </LineChart>
                </ResponsiveContainer>
              </div>
              <p className="mt-1 text-[11px] text-muted-foreground">
                Volume = weight × reps across completed sets. Est. 1RM uses
                Epley (≤12 reps).
              </p>
              <DataRows
                rows={selected.points}
                columns={[
                  { key: "estimatedMax", label: "Estimated 1RM (kg)" },
                  { key: "volume", label: "Volume (kg)" },
                ]}
              />
            </>
          ) : (
            <div className="log-empty">
              <p className="text-sm text-muted-foreground">
                Complete weighted sets to see strength progression here.
              </p>
              <LogEntryButton kind="workout" className="text-link mt-2">
                Start a workout
              </LogEntryButton>
            </div>
          )}
        </section>
      </div>
    </div>
  );
}
