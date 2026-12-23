import type { BodyMeasurement } from "@/data/bodyMeasurement";

type Value = number | null | undefined;

/** One decimal, never the raw database value; null where nothing was taken. */
export const num = (value: Value, digits = 1) =>
  value === null || value === undefined
    ? null
    : Number(value).toFixed(digits).replace(/\.0$/, "");

/** "74.2 kg", or an em dash where nothing was taken. */
export const withUnit = (value: Value, suffix: string) => {
  const text = num(value);
  if (text === null) return "—";
  return suffix === "%" ? `${text}%` : `${text} ${suffix}`;
};

export const shortDate = (iso: string) =>
  new Date(iso).toLocaleDateString(undefined, {
    day: "numeric",
    month: "short",
  });

export const fullDate = (iso: string) =>
  new Date(iso).toLocaleDateString(undefined, {
    day: "numeric",
    month: "short",
    year: "numeric",
  });

/** A difference as words and a sign, so the direction reads without a colour. */
const signed = (diff: number) =>
  Math.abs(diff) < 0.05
    ? "0"
    : `${diff > 0 ? "+" : "−"}${Math.abs(diff).toFixed(1).replace(/\.0$/, "")}`;

/** "−0.2 kg since last", or "No change since last". */
export function since(latest: Value, previous: Value, suffix: string) {
  if (latest == null || previous == null) return null;
  const diff = Number(latest) - Number(previous);
  if (Math.abs(diff) < 0.05) return "No change since last";
  return `${signed(diff)} ${suffix} since last`;
}

export type Fact = {
  label: string;
  value: string | null;
  unit: string;
  note: string | null;
};

/**
 * The three figures over the page: the latest weight, how far it moved over
 * the measurements shown (newest first), and the latest waist, or body fat
 * when no waist was ever taken. Each value is the one recorded, even when the
 * fields came from different days.
 */
export function measurementFacts(newestFirst: BodyMeasurement[]): Fact[] {
  const taken = (pick: (m: BodyMeasurement) => Value) =>
    newestFirst.filter((m) => pick(m) != null);

  const weights = taken((m) => m.weightKg);
  const latest = weights[0];
  const earliest = weights.length > 1 ? weights[weights.length - 1] : null;

  const waists = taken((m) => m.waistCm);
  const fats = taken((m) => m.bodyFatPercentage);
  const third =
    waists.length > 0 || fats.length === 0
      ? {
          label: "Waist",
          unit: "cm",
          rows: waists,
          pick: (m: BodyMeasurement) => m.waistCm,
        }
      : {
          label: "Body fat",
          unit: "%",
          rows: fats,
          pick: (m: BodyMeasurement) => m.bodyFatPercentage,
        };

  return [
    {
      label: "Weight",
      value: num(latest?.weightKg),
      unit: "kg",
      note: latest ? `On ${shortDate(latest.date)}` : null,
    },
    {
      label: "Change",
      value:
        latest && earliest
          ? signed(Number(latest.weightKg) - Number(earliest.weightKg))
          : null,
      unit: "kg",
      note: earliest
        ? `Since ${shortDate(earliest.date)}`
        : latest
          ? "After a second weigh-in"
          : null,
    },
    {
      label: third.label,
      value: num(third.rows[0] ? third.pick(third.rows[0]) : null),
      unit: third.unit,
      note: since(
        third.rows[0] ? third.pick(third.rows[0]) : null,
        third.rows[1] ? third.pick(third.rows[1]) : null,
        third.unit,
      ),
    },
  ];
}

/** Everything but the weight, for the muted second line of a phone row. */
export function otherMetrics(m: BodyMeasurement): string[] {
  return (
    [
      ["body fat", m.bodyFatPercentage, "%"],
      ["muscle", m.muscleMassKg, "kg"],
      ["waist", m.waistCm, "cm"],
      ["hips", m.hipsCm, "cm"],
      ["chest", m.chestCm, "cm"],
      ["L arm", m.leftArmCm, "cm"],
      ["R arm", m.rightArmCm, "cm"],
      ["L thigh", m.leftThighCm, "cm"],
      ["R thigh", m.rightThighCm, "cm"],
    ] as const
  )
    .filter(([, value]) => value != null)
    .map(([name, value, suffix]) => `${name} ${withUnit(value, suffix)}`);
}
