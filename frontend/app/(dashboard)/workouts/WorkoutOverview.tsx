"use client";

import { useState } from "react";
import { ConfirmDialog } from "@/components/ConfirmDialog";
import { RemindMeButton } from "@/components/reminders/RemindMeButton";
import {
  describeSet,
  formatDistance,
  formatSeconds,
} from "@/lib/workouts/draft";
import type {
  WorkoutStatsDto,
  WorkoutSummaryDto,
  WorkoutTemplateDto,
} from "@/types/workout";
import { EmptyState } from "@/components/ui/states";

function shortDate(value: string) {
  return new Date(`${value}T00:00:00`).toLocaleDateString(undefined, {
    day: "numeric",
    month: "short",
  });
}

export function WorkoutHistory({
  workouts,
  totalCount,
  loadingMore = false,
  onRepeat,
  onEdit,
  onSaveAsTemplate,
  onLoadMore,
}: {
  workouts: WorkoutSummaryDto[];
  totalCount: number;
  loadingMore?: boolean;
  onRepeat: (workout: WorkoutSummaryDto) => void;
  onEdit: (workout: WorkoutSummaryDto) => void;
  onSaveAsTemplate: (workout: WorkoutSummaryDto) => void;
  onLoadMore: () => void;
}) {
  if (workouts.length === 0) {
    return (
      <EmptyState>
        No workouts yet. Start one from a template or an empty workout.
      </EmptyState>
    );
  }

  return (
    <div>
      <ul className="border-t border-foreground">
        {workouts.map((workout) => {
          const notDone =
            workout.exercises.reduce(
              (total, exercise) => total + exercise.sets.length,
              0,
            ) - workout.completedSets;
          return (
            <li key={workout.id} className="relative">
              <details className="group border-b border-border">
                <summary className="flex min-h-14 cursor-pointer list-none items-center gap-4 py-3 pr-24">
                  <span className="min-w-0 flex-1">
                    <strong className="block truncate">
                      {workout.name || "Workout"}
                    </strong>
                    <span className="tabular-nums text-sm text-muted-foreground">
                      {[
                        shortDate(workout.workoutDate),
                        `${workout.exercises.length} ${workout.exercises.length === 1 ? "exercise" : "exercises"}`,
                        `${workout.completedSets} ${workout.completedSets === 1 ? "set" : "sets"}`,
                        workout.durationMinutes
                          ? `${workout.durationMinutes} min`
                          : null,
                      ]
                        .filter(Boolean)
                        .join(" · ")}
                    </span>
                  </span>
                  {workout.volumeKg > 0 && (
                    <span className="tabular-nums hidden text-sm sm:block">
                      <span className="font-semibold">
                        {Math.round(workout.volumeKg).toLocaleString()}
                      </span>{" "}
                      <span className="text-muted-foreground">kg</span>
                    </span>
                  )}
                </summary>
                <ul className="border-t border-border pb-1 pl-1">
                  {workout.exercises.map((exercise) => {
                    const done = exercise.sets.filter((set) => set.completed);
                    const skipped = exercise.sets.length - done.length;
                    return (
                      <li
                        key={exercise.id}
                        className="flex items-baseline justify-between gap-4 py-2 text-sm"
                      >
                        <span className="font-medium">
                          {exercise.exerciseName}
                        </span>
                        <span className="tabular-nums text-right text-muted-foreground">
                          {done.map(describeSet).join(" · ") || "No set done"}
                          {skipped > 0 ? ` · ${skipped} not done` : ""}
                        </span>
                      </li>
                    );
                  })}
                </ul>
                <div className="flex flex-wrap gap-2 pb-3">
                  <button
                    className="btn-secondary btn-sm"
                    onClick={() => onEdit(workout)}
                  >
                    Edit
                  </button>
                  <button
                    className="btn-ghost btn-sm"
                    onClick={() => onSaveAsTemplate(workout)}
                  >
                    Save as template
                  </button>
                  {notDone > 0 && (
                    <span className="self-center text-xs text-muted-foreground">
                      Sets not done are not counted.
                    </span>
                  )}
                </div>
              </details>
              {/* Beside the summary, not in it: a control inside another is out of reach for a screen reader. */}
              <button
                type="button"
                className="btn-ghost btn-sm absolute top-2.5 right-0 min-h-11"
                onClick={() => onRepeat(workout)}
              >
                Repeat
                <span className="sr-only">{workout.name || "Workout"}</span>
              </button>
            </li>
          );
        })}
      </ul>
      {workouts.length < totalCount && (
        <button
          className="btn-secondary mt-4"
          disabled={loadingMore}
          onClick={onLoadMore}
        >
          {loadingMore
            ? "Loading…"
            : `Show more (${totalCount - workouts.length} older)`}
        </button>
      )}
    </div>
  );
}

/** "Bench Press 4 × 6 · Plank 3 × 45 s": what a template holds, on one line. */
export function templateSummary(template: WorkoutTemplateDto) {
  return template.exercises
    .map((exercise) => {
      const each =
        exercise.targetType === "Time"
          ? exercise.targetSeconds
            ? formatSeconds(exercise.targetSeconds)
            : "time"
          : exercise.targetType === "Distance"
            ? exercise.targetDistanceMeters
              ? formatDistance(exercise.targetDistanceMeters)
              : "distance"
            : (exercise.repsPerSet ?? "max");
      return `${exercise.exerciseName} ${exercise.sets} × ${each}`;
    })
    .join(" · ");
}

type Group = { key: string; title: string; templates: WorkoutTemplateDto[] };

/** Your programs, then your own templates outside a program, then the built-in programs. */
export function groupTemplates(templates: WorkoutTemplateDto[]): Group[] {
  const groups = new Map<string, Group>();
  const order = (t: WorkoutTemplateDto) =>
    t.isBuiltIn ? 2 : t.programName ? 0 : 1;
  for (const template of [...templates].sort(
    (a, b) =>
      order(a) - order(b) ||
      (a.programName ?? "").localeCompare(b.programName ?? "") ||
      a.sessionOrder - b.sessionOrder ||
      a.name.localeCompare(b.name),
  )) {
    const key = template.programName
      ? `${template.isBuiltIn ? "b" : "o"}:${template.programName}`
      : template.isBuiltIn
        ? "b:"
        : "o:";
    const title =
      template.programName ??
      (template.isBuiltIn ? "Built-in" : "Your templates");
    const group = groups.get(key) ?? { key, title, templates: [] };
    group.templates.push(template);
    groups.set(key, group);
  }
  return [...groups.values()];
}

export function TemplateList({
  templates,
  onStart,
  onEdit,
  onCopy,
  onDelete,
  onNew,
}: {
  templates: WorkoutTemplateDto[];
  onStart: (id: string) => void;
  onEdit: (template: WorkoutTemplateDto) => void;
  onCopy: (template: WorkoutTemplateDto) => void;
  onDelete: (template: WorkoutTemplateDto) => Promise<void>;
  onNew: () => void;
}) {
  const [deleting, setDeleting] = useState<WorkoutTemplateDto | null>(null);
  return (
    <div className="space-y-8">
      <div className="flex justify-end">
        <button className="btn-primary" onClick={onNew}>
          New template
        </button>
      </div>
      {groupTemplates(templates).map((group) => (
        <section key={group.key}>
          <header className="log-section-header">
            <h2>{group.title}</h2>
            {group.templates[0]?.isBuiltIn && (
              <span className="text-xs text-muted-foreground">
                Copy one to change it
              </span>
            )}
          </header>
          <ul>
            {group.templates.map((template) => (
              <li
                key={template.id}
                className="border-b border-border py-3"
                data-testid="template-row"
              >
                <div className="flex flex-wrap items-start gap-3">
                  <div className="min-w-0 flex-1">
                    <strong className="block">
                      {template.name}
                      {template.programName && template.isNext && (
                        <span className="ml-2 text-xs font-semibold text-teal">
                          Next up
                        </span>
                      )}
                    </strong>
                    <p className="mt-1 line-clamp-2 text-sm text-muted-foreground">
                      {templateSummary(template)}
                    </p>
                    {template.lastLoggedOn && (
                      <p className="mt-1 text-xs text-muted-foreground tabular-nums">
                        Last done {shortDate(template.lastLoggedOn)}
                      </p>
                    )}
                  </div>
                  <div className="flex flex-wrap items-center gap-1">
                    <button
                      className="btn-primary btn-sm"
                      onClick={() => onStart(template.id)}
                    >
                      Start
                    </button>
                    {!template.isBuiltIn && (
                      <button
                        className="btn-ghost btn-sm"
                        onClick={() => onEdit(template)}
                      >
                        Edit
                      </button>
                    )}
                    <button
                      className="btn-ghost btn-sm"
                      onClick={() => onCopy(template)}
                    >
                      Copy
                    </button>
                    {!template.isBuiltIn && (
                      <button
                        className="btn-ghost-destructive btn-sm"
                        onClick={() => setDeleting(template)}
                      >
                        Delete
                      </button>
                    )}
                    <RemindMeButton
                      heading={`Remind me to train: ${template.name}`}
                      base={{ kind: "workout", workoutTemplateId: template.id }}
                      className="btn-ghost btn-sm shrink-0"
                    />
                  </div>
                </div>
              </li>
            ))}
          </ul>
        </section>
      ))}
      <ConfirmDialog
        open={deleting !== null}
        onClose={() => setDeleting(null)}
        title={`Delete ${deleting?.name ?? "this template"}?`}
        description="The template goes. Workouts you logged from it stay in your history."
        confirmLabel="Delete"
        pendingLabel="Deleting…"
        errorFallback="Could not delete the template"
        onConfirm={async () => {
          if (deleting) await onDelete(deleting);
        }}
      />
    </div>
  );
}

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
