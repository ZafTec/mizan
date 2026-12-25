"use client";

import { useState } from "react";
import type { BodyMeasurement } from "@/data/bodyMeasurement";
import type { UserGoal } from "@/data/goal";
import { SeriesLines } from "@/components/charts";
import { EmptyState } from "@/components/ui/states";

type TimeRange = "1M" | "3M" | "6M" | "1Y" | "ALL";
type Tab = "composition" | "bodyFat" | "circumference";

const TIME_RANGES: { label: string; value: TimeRange }[] = [
  { label: "1M", value: "1M" },
  { label: "3M", value: "3M" },
  { label: "6M", value: "6M" },
  { label: "1Y", value: "1Y" },
  { label: "All", value: "ALL" },
];

const CIRCUMFERENCE_SERIES = [
  { key: "waist", label: "Waist", color: "var(--teal)", group: "core" },
  { key: "hips", label: "Hips", color: "var(--chart-4)", group: "core" },
  { key: "chest", label: "Chest", color: "var(--chart-5)", group: "core" },
  {
    key: "leftArm",
    label: "Left Arm",
    color: "var(--chart-2)",
    group: "limbs",
  },
  {
    key: "rightArm",
    label: "Right Arm",
    color: "var(--chart-3)",
    group: "limbs",
  },
  {
    key: "leftThigh",
    label: "Left Thigh",
    color: "var(--foreground)",
    group: "limbs",
  },
  {
    key: "rightThigh",
    label: "Right Thigh",
    color: "var(--muted-foreground)",
    group: "limbs",
  },
] as const;

type CircKey = (typeof CIRCUMFERENCE_SERIES)[number]["key"];

function getDateCutoff(range: TimeRange): Date | null {
  if (range === "ALL") return null;
  const now = new Date();
  const months = { "1M": 1, "3M": 3, "6M": 6, "1Y": 12 }[range];
  now.setMonth(now.getMonth() - months);
  return now;
}

type ChartPoint = ReturnType<typeof buildData>[number];

/** Each tab but the circumferences is a fixed set of lines in one unit; a dashed line is a goal. */
const BODY_SERIES = {
  composition: {
    unit: "kg",
    empty: "No weight or muscle data in this period.",
    lines: [
      { key: "weight", label: "Weight", color: "var(--foreground)" },
      { key: "muscle", label: "Muscle", color: "var(--teal)" },
      {
        key: "goalWeight",
        label: "Weight goal",
        color: "var(--foreground)",
        goal: true,
      },
      {
        key: "goalMuscle",
        label: "Muscle goal",
        color: "var(--teal)",
        goal: true,
      },
    ],
  },
  bodyFat: {
    unit: "%",
    empty: "No body fat data in this period.",
    lines: [
      { key: "bodyFat", label: "Body fat", color: "var(--chart-4)" },
      {
        key: "goalBodyFat",
        label: "Body fat goal",
        color: "var(--chart-4)",
        goal: true,
      },
    ],
  },
} as const;

const measured = (data: ChartPoint[], key: keyof ChartPoint) =>
  data.some((point) => point[key] !== null);

function TimeRangePicker({
  range,
  onChange,
}: {
  range: TimeRange;
  onChange: (r: TimeRange) => void;
}) {
  return (
    <div role="group" aria-label="Period" className="flex gap-4">
      {TIME_RANGES.map((r) => (
        <button
          key={r.value}
          type="button"
          onClick={() => onChange(r.value)}
          aria-pressed={range === r.value}
          className={`tabular-nums min-h-11 min-w-11 text-sm transition-colors ${range === r.value ? "font-semibold text-foreground" : "text-muted-foreground hover:text-foreground"}`}
        >
          {r.label}
        </button>
      ))}
    </div>
  );
}

function BodyChart({
  data,
  tab,
}: {
  data: ChartPoint[];
  tab: keyof typeof BODY_SERIES;
}) {
  const { unit, empty, lines } = BODY_SERIES[tab];
  const present = lines.filter((line) => measured(data, line.key));
  if (!present.some((line) => !("goal" in line)))
    return <EmptyState>{empty}</EmptyState>;
  return (
    <div className="h-70">
      <SeriesLines data={data} series={present} unit={unit} />
    </div>
  );
}

function CircumferenceChart({
  data,
  active,
  onToggle,
}: {
  data: ChartPoint[];
  active: Set<CircKey>;
  onToggle: (k: CircKey) => void;
}) {
  const available = CIRCUMFERENCE_SERIES.filter((s) => measured(data, s.key));
  const visible = available.filter((s) => active.has(s.key));

  if (available.length === 0) {
    return <EmptyState>No circumference data in this period.</EmptyState>;
  }

  return (
    <>
      {(["core", "limbs"] as const).map((group) => {
        const series = available.filter((s) => s.group === group);
        return series.length > 0 ? (
          <div key={group} className="mb-3">
            <p className="eyebrow mb-1.5">
              {group === "core" ? "Core" : "Limbs"}
            </p>
            <div className="flex flex-wrap gap-2">
              <ToggleGroup
                series={series}
                active={active}
                onToggle={onToggle}
              />
            </div>
          </div>
        ) : null;
      })}

      {visible.length === 0 ? (
        <EmptyState>Pick a measurement above to draw it.</EmptyState>
      ) : (
        <div className="h-70">
          <SeriesLines data={data} series={[...visible]} unit="cm" />
        </div>
      )}
    </>
  );
}

function ToggleGroup({
  series,
  active,
  onToggle,
}: {
  series: readonly { key: CircKey; label: string; color: string }[];
  active: Set<CircKey>;
  onToggle: (k: CircKey) => void;
}) {
  return (
    <>
      {series.map((s) => {
        const on = active.has(s.key);
        return (
          <button
            key={s.key}
            type="button"
            aria-pressed={on}
            onClick={() => onToggle(s.key)}
            className={`tap inline-flex items-center gap-1.5 text-xs transition-colors ${on ? "font-medium text-foreground" : "text-muted-foreground hover:text-foreground"}`}
          >
            <span
              aria-hidden="true"
              className={`inline-block h-2 w-2 rounded-full ${on ? "" : "opacity-40"}`}
              style={{ backgroundColor: s.color }}
            />
            {s.label}
          </button>
        );
      })}
    </>
  );
}

function findGoalForDate(
  date: string,
  goalHistory: UserGoal[],
): UserGoal | undefined {
  const d = new Date(date);
  for (const g of goalHistory) {
    if (new Date(g.createdAt) <= d) return g;
  }
  return undefined;
}

function buildData(
  measurements: BodyMeasurement[],
  goalHistory: UserGoal[] = [],
) {
  return measurements.map((m) => {
    const goal = findGoalForDate(m.date, goalHistory);
    return {
      date: new Date(m.date).toLocaleDateString(undefined, {
        month: "short",
        day: "numeric",
      }),
      weight: m.weightKg ?? null,
      bodyFat: m.bodyFatPercentage ?? null,
      muscle: m.muscleMassKg ?? null,
      goalWeight: goal?.targetWeight ?? null,
      goalBodyFat: goal?.targetBodyFatPercentage ?? null,
      goalMuscle: goal?.targetMuscleMassKg ?? null,
      waist: m.waistCm ?? null,
      hips: m.hipsCm ?? null,
      chest: m.chestCm ?? null,
      leftArm: m.leftArmCm ?? null,
      rightArm: m.rightArmCm ?? null,
      leftThigh: m.leftThighCm ?? null,
      rightThigh: m.rightThighCm ?? null,
    };
  });
}

export default function MeasurementChart({
  measurements,
  goalHistory = [],
}: {
  measurements: BodyMeasurement[];
  goalHistory?: UserGoal[];
}) {
  const [range, setRange] = useState<TimeRange>("3M");
  const [tab, setTab] = useState<Tab>("composition");
  const [activeCirc, setActiveCirc] = useState<Set<CircKey>>(
    new Set(["waist", "hips", "chest"]),
  );

  const toggleCirc = (key: CircKey) => {
    setActiveCirc((prev) => {
      const next = new Set(prev);
      if (next.has(key)) next.delete(key);
      else next.add(key);
      return next;
    });
  };

  const cutoff = getDateCutoff(range);
  const filtered = measurements
    .filter((m) => !cutoff || new Date(m.date) >= cutoff)
    .sort((a, b) => new Date(a.date).getTime() - new Date(b.date).getTime());

  const data = buildData(filtered, goalHistory);

  if (measurements.length < 2) {
    return (
      <section aria-labelledby="trend-title">
        <header className="log-section-header">
          <h2 id="trend-title">Trend</h2>
        </header>
        <EmptyState>A second measurement draws the first line.</EmptyState>
      </section>
    );
  }

  return (
    <section aria-labelledby="trend-title" className="space-y-4">
      <header className="log-section-header">
        <div
          role="tablist"
          aria-label="Measurement"
          className="flex flex-wrap gap-x-4 sm:gap-x-5"
        >
          {(
            [
              { id: "composition", label: "Weight" },
              { id: "bodyFat", label: "Body fat" },
              { id: "circumference", label: "Circumference" },
            ] as const
          ).map((item) => (
            <button
              key={item.id}
              type="button"
              role="tab"
              aria-selected={tab === item.id}
              onClick={() => setTab(item.id)}
              id={item.id === "composition" ? "trend-title" : undefined}
              className={`min-h-11 text-lg font-semibold transition-colors sm:text-xl ${tab === item.id ? "text-foreground" : "text-muted-foreground hover:text-foreground"}`}
            >
              {item.label}
            </button>
          ))}
        </div>
      </header>
      <TimeRangePicker range={range} onChange={setRange} />

      <p className="text-xs text-muted-foreground">
        {tab === "composition"
          ? "Weight and muscle in kilograms. A dashed line is a goal."
          : tab === "bodyFat"
            ? "Body fat in percent. A dashed line is a goal."
            : "Circumferences in centimetres."}
      </p>

      {tab !== "circumference" ? (
        <BodyChart data={data} tab={tab} />
      ) : (
        <CircumferenceChart
          data={data}
          active={activeCirc}
          onToggle={toggleCirc}
        />
      )}
    </section>
  );
}
