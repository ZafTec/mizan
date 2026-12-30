import { formatDistance, formatSeconds } from "@/lib/workouts/sets";
import type { WorkoutStatsDto } from "@/types/workout";
import { shortDate } from "./shortDate";

const MEASURE_UNITS: Record<string, (value: number) => string> = {
  Weight: (value) => `${value} kg`,
  Reps: (value) => `${value} reps`,
  Distance: (value) => formatDistance(value),
  Time: (value) => formatSeconds(value),
};

function measured(measure: string, value: number) {
  return (MEASURE_UNITS[measure] ?? MEASURE_UNITS.Weight)(value);
}

export function WorkoutStats({ stats }: { stats: WorkoutStatsDto }) {
  const maxWeekly = Math.max(
    1,
    ...stats.perMuscleGroup.map((group) => group.setsPerWeek),
  );
  const range = `${shortDate(stats.from)} to ${shortDate(stats.to)}`;
  return (
    <div className="space-y-8">
      <p className="text-sm text-muted-foreground tabular-nums">{range}</p>
      <div className="facts-strip">
        <Fact
          label="Workouts a week"
          value={stats.workoutsPerWeek.toFixed(1)}
        />
        <Fact label="Sets a week" value={stats.setsPerWeek.toFixed(1)} />
        <Fact
          label="Average session"
          value={
            stats.averageSessionMinutes > 0
              ? `${Math.round(stats.averageSessionMinutes)} min`
              : "No times yet"
          }
        />
      </div>
      <ul>
        <Ledger
          label="Personal records"
          value={stats.personalRecordCount.toLocaleString()}
        />
        <Ledger
          label="Total volume"
          value={`${Math.round(stats.totalVolumeKg).toLocaleString()} kg`}
        />
        {stats.heaviestLift && (
          <Ledger
            label="Heaviest lift"
            value={`${stats.heaviestLift.name} · ${stats.heaviestLift.weightKg} kg · ${shortDate(stats.heaviestLift.date)}`}
          />
        )}
      </ul>

      {stats.perMuscleGroup.length > 0 && (
        <section>
          <header className="log-section-header">
            <h2>Sets a week by muscle</h2>
          </header>
          <ul>
            {stats.perMuscleGroup.map((group) => (
              <li
                key={group.muscleGroup}
                className="border-b border-border py-3"
              >
                <div className="mb-1.5 flex justify-between text-sm">
                  <span>{group.muscleGroup}</span>
                  <span className="tabular-nums">
                    <strong>{group.setsPerWeek}</strong>{" "}
                    <span className="text-muted-foreground">
                      a week · {group.sets} in all
                    </span>
                  </span>
                </div>
                <div className="target-track">
                  <span
                    className="bg-teal"
                    style={{
                      width: `${(group.setsPerWeek / maxWeekly) * 100}%`,
                    }}
                  />
                </div>
              </li>
            ))}
          </ul>
        </section>
      )}

      {stats.perExercise.length > 0 && (
        <section>
          <header className="log-section-header">
            <h2>Exercise progress</h2>
          </header>
          <ul>
            {stats.perExercise.map((exercise) => {
              const points = exercise.points;
              const latest = points.at(-1);
              const measure = latest?.measure ?? "Weight";
              const same = points.filter((point) => point.measure === measure);
              const best = Math.max(...same.map((point) => point.best));
              const records = points.filter(
                (point) => point.isPersonalRecord,
              ).length;
              return (
                <li
                  key={exercise.exerciseId}
                  className="ledger-row"
                  data-testid="exercise-progress"
                >
                  <span className="min-w-0 flex-1">
                    <strong className="block truncate text-sm">
                      {exercise.name}
                    </strong>
                    <span className="text-xs text-muted-foreground tabular-nums">
                      {points.length}{" "}
                      {points.length === 1 ? "session" : "sessions"}
                      {records > 0
                        ? ` · ${records} ${records === 1 ? "record" : "records"}`
                        : ""}
                    </span>
                  </span>
                  <Sparkline values={same.map((point) => point.best)} />
                  <span className="w-28 text-right text-sm tabular-nums">
                    {latest && (
                      <>
                        <strong className="block">
                          {measured(measure, latest.best)}
                        </strong>
                        <span className="text-xs text-muted-foreground">
                          best {measured(measure, best)}
                        </span>
                      </>
                    )}
                  </span>
                </li>
              );
            })}
          </ul>
        </section>
      )}
    </div>
  );
}

/** A trend line of an exercise's best per session; drawn only with two or more sessions. */
function Sparkline({ values }: { values: number[] }) {
  if (values.length < 2) return <span className="w-20" />;
  const width = 80;
  const height = 24;
  const min = Math.min(...values);
  const span = Math.max(...values) - min || 1;
  const points = values
    .map(
      (value, index) =>
        `${((index / (values.length - 1)) * width).toFixed(1)},${(height - 2 - ((value - min) / span) * (height - 4)).toFixed(1)}`,
    )
    .join(" ");
  return (
    <svg
      width={width}
      height={height}
      viewBox={`0 0 ${width} ${height}`}
      className="shrink-0 text-teal"
      aria-hidden="true"
    >
      <polyline
        points={points}
        fill="none"
        stroke="currentColor"
        strokeWidth="1.5"
        strokeLinejoin="round"
      />
    </svg>
  );
}

function Fact({ label, value }: { label: string; value: string }) {
  return (
    <div>
      <p className="eyebrow">{label}</p>
      <p className="nutrition-value tabular-nums">{value}</p>
    </div>
  );
}

function Ledger({ label, value }: { label: string; value: string }) {
  return (
    <li className="ledger-row justify-between text-sm">
      <span className="text-muted-foreground">{label}</span>
      <span className="text-right font-medium tabular-nums">{value}</span>
    </li>
  );
}
