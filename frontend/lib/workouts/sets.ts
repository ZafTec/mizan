/**
 * How a set of an exercise is recorded. The API decides it for a catalogue
 * exercise, a template and a logged workout (`tracking`); the person can change
 * it for an exercise in a workout they log.
 */
export type Tracking = "WeightReps" | "Reps" | "Time" | "Distance";

export const TRACKING_LABELS: Record<Tracking, string> = {
  WeightReps: "Weight and reps",
  Reps: "Reps",
  Time: "Time",
  Distance: "Distance and time",
};

export function asTracking(value: string | null | undefined): Tracking {
  return value === "Reps" ||
    value === "Time" ||
    value === "Distance" ||
    value === "WeightReps"
    ? value
    : "WeightReps";
}

/** What a set was for, where it was more than a working set. */
export function setKindLabel(kind: string | null | undefined) {
  if (kind === "WarmUp") return "Warm-up";
  if (kind === "Drop") return "Drop set";
  if (kind === "Failure") return "To failure";
  return null;
}

type Measures = {
  reps?: number | null;
  weightKg?: number | null;
  durationSeconds?: number | null;
  distanceMeters?: number | null;
};

/** "60 kg × 8", "30 reps", "45 s", "5 km in 28:00", "20 kg × 10 (warm-up)": a set by what it holds. */
export function describeSet(
  set: Measures & { kind?: string | null; rpe?: number | null },
) {
  const notes = [
    setKindLabel(set.kind)?.toLowerCase(),
    set.rpe != null && `effort ${set.rpe}`,
  ].filter(Boolean);
  const measures = describeMeasures(set);
  return notes.length ? `${measures} (${notes.join(", ")})` : measures;
}

function describeMeasures(set: Measures) {
  const time = set.durationSeconds ? formatSeconds(set.durationSeconds) : null;
  if (set.distanceMeters)
    return `${formatDistance(set.distanceMeters)}${time ? ` in ${time}` : ""}`;
  if (set.weightKg && set.weightKg > 0)
    return `${set.weightKg} kg × ${set.reps ?? 0}`;
  if (set.reps != null && set.reps > 0) return `${set.reps} reps`;
  if (time) return time;
  return "Set";
}

export function formatSeconds(total: number) {
  if (total < 60) return `${total} s`;
  const hours = Math.floor(total / 3600);
  const minutes = Math.floor((total % 3600) / 60);
  const seconds = total % 60;
  const mm = hours ? String(minutes).padStart(2, "0") : String(minutes);
  return `${hours ? `${hours}:` : ""}${mm}:${String(seconds).padStart(2, "0")}`;
}

export function formatDistance(metres: number) {
  return metres >= 1000
    ? `${Number((metres / 1000).toFixed(2))} km`
    : `${Math.round(metres)} m`;
}
