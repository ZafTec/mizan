import { X } from "lucide-react";
import type { EntrySet } from "@/lib/workouts/entry";
import { setKindLabel, type Tracking } from "@/lib/workouts/sets";

type Column = {
  measure: "weightKg" | "reps" | "durationSeconds" | "distanceMeters";
  heading: string;
  spoken: string;
  max: number;
  /** Stored units in one shown unit: metres in a kilometre, seconds in a minute. */
  scale: number;
  whole?: boolean;
};

export const SET_COLUMNS: Record<Tracking, Column[]> = {
  WeightReps: [
    {
      measure: "weightKg",
      heading: "kg",
      spoken: "weight in kg",
      max: 1000,
      scale: 1,
    },
    {
      measure: "reps",
      heading: "Reps",
      spoken: "reps",
      max: 1000,
      scale: 1,
      whole: true,
    },
  ],
  Reps: [
    {
      measure: "reps",
      heading: "Reps",
      spoken: "reps",
      max: 1000,
      scale: 1,
      whole: true,
    },
  ],
  Time: [
    {
      measure: "durationSeconds",
      heading: "Seconds",
      spoken: "seconds",
      max: 86400,
      scale: 1,
      whole: true,
    },
  ],
  Distance: [
    {
      measure: "distanceMeters",
      heading: "km",
      spoken: "distance in km",
      max: 1000,
      scale: 1000,
    },
    {
      measure: "durationSeconds",
      heading: "Minutes",
      spoken: "minutes",
      max: 1440,
      scale: 60,
    },
  ],
};

export function setGrid(tracking: Tracking) {
  return SET_COLUMNS[tracking].length === 2
    ? "grid-cols-[1.5rem_1fr_1fr_2.75rem]"
    : "grid-cols-[1.5rem_1fr_2.75rem]";
}

/** One set of a workout already done: its numbers, and a button that takes it out. */
export function WorkoutSetRow({
  exerciseName,
  tracking,
  set,
  number,
  onChange,
  onRemove,
}: {
  exerciseName: string;
  tracking: Tracking;
  set: EntrySet;
  number: number;
  onChange: (patch: Partial<EntrySet>) => void;
  onRemove: () => void;
}) {
  const name = `${exerciseName}, set ${number}`;
  const kind = setKindLabel(set.kind);
  return (
    <li className="py-1">
      <div className={`grid ${setGrid(tracking)} items-center gap-2`}>
        <span className="text-sm text-muted-foreground tabular-nums">
          {number}
        </span>
        {SET_COLUMNS[tracking].map((column) => {
          const stored = set[column.measure];
          return (
            <input
              key={column.measure}
              aria-label={`${name}, ${column.spoken}`}
              className="input min-h-11 min-w-0 text-center tabular-nums"
              type="number"
              inputMode={column.whole ? "numeric" : "decimal"}
              min={0}
              max={column.max}
              step={column.whole ? 1 : "any"}
              value={
                stored == null ? "" : Number((stored / column.scale).toFixed(3))
              }
              onChange={(event) => {
                const typed = event.target.value;
                const value = Number(typed) * column.scale;
                onChange({
                  [column.measure]:
                    typed === ""
                      ? null
                      : column.scale === 1
                        ? value
                        : Math.round(value),
                });
              }}
            />
          );
        })}
        <button
          type="button"
          className="icon-button"
          aria-label={`Remove ${name}`}
          onClick={onRemove}
        >
          <X size={16} aria-hidden="true" />
        </button>
      </div>
      {kind && <p className="pl-8 text-xs text-muted-foreground">{kind}</p>}
      {!set.completed && (
        <p className="flex items-center gap-2 pl-8 text-xs text-muted-foreground">
          Not done, so not counted.
          <button
            type="button"
            className="text-link min-h-11"
            aria-label={`Mark ${name} as done`}
            onClick={() => onChange({ completed: true })}
          >
            Mark as done
          </button>
        </p>
      )}
    </li>
  );
}
