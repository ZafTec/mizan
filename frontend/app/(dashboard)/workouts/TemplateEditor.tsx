"use client";

import { useState } from "react";
import { clientApi } from "@/lib/api.client";
import { appToast } from "@/lib/toast";
import { asTracking, type Tracking } from "@/lib/workouts/draft";
import type { WorkoutTemplateDto } from "@/types/workout";
import { Select } from "@/components/ui/select";
import ExercisePicker from "./ExercisePicker";

type Target = "Reps" | "Time" | "Distance";

type Row = {
  key: string;
  exerciseId: string;
  name: string;
  muscleGroup?: string | null;
  /** How reps are recorded for this exercise: with a weight or without. */
  repTracking: "WeightReps" | "Reps";
  target: Target;
  sets: number;
  reps?: number;
  seconds?: number;
  distanceKm?: number;
  weightKg?: number;
  restMin?: number;
  restMax?: number;
  superset: boolean;
  notes?: string;
  progression: "None" | "IncreaseAllEvenly" | "IncreaseLowestSet";
  progressionKg?: number;
};

export type TemplateSeed = {
  id?: string;
  name: string;
  programName?: string | null;
  sessionOrder?: number;
  notes?: string | null;
  exercises: Row[];
};

function repTracking(tracking: string): "WeightReps" | "Reps" {
  return asTracking(tracking) === "WeightReps" ? "WeightReps" : "Reps";
}

/** A template as rows the editor can change. */
export function seedFromTemplate(template: WorkoutTemplateDto): TemplateSeed {
  return {
    id: template.id,
    name: template.name,
    programName: template.programName,
    sessionOrder: template.sessionOrder,
    notes: template.notes,
    exercises: template.exercises.map((exercise) => {
      const target: Target =
        exercise.targetType === "Time" || exercise.targetType === "Distance"
          ? exercise.targetType
          : "Reps";
      return {
        key: crypto.randomUUID(),
        exerciseId: exercise.exerciseId,
        name: exercise.exerciseName,
        muscleGroup: exercise.muscleGroup,
        repTracking: repTracking(
          target === "Reps" ? exercise.tracking : "Reps",
        ),
        target,
        sets: exercise.sets,
        reps: exercise.repsPerSet ?? undefined,
        seconds: exercise.targetSeconds ?? undefined,
        distanceKm:
          exercise.targetDistanceMeters != null
            ? exercise.targetDistanceMeters / 1000
            : undefined,
        weightKg: exercise.targetWeightKg ?? undefined,
        restMin: exercise.restSecondsMin ?? undefined,
        restMax: exercise.restSecondsMax ?? undefined,
        superset: exercise.supersetWithNext,
        notes: exercise.notes ?? undefined,
        progression:
          exercise.progressionType === "IncreaseAllEvenly" ||
          exercise.progressionType === "IncreaseLowestSet"
            ? exercise.progressionType
            : "None",
        progressionKg: exercise.progressionAmountKg ?? undefined,
      };
    }),
  };
}

/** A finished workout kept as a template: its exercises with the sets done. */
export function seedFromWorkout(workout: {
  name?: string | null;
  exercises: Array<{
    exerciseId: string;
    exerciseName: string;
    muscleGroup?: string | null;
    tracking: string;
    supersetWithNext: boolean;
    sets: Array<{
      reps?: number | null;
      weightKg?: number | null;
      durationSeconds?: number | null;
      distanceMeters?: number | null;
    }>;
  }>;
}): TemplateSeed {
  return {
    name: workout.name || "My workout",
    exercises: workout.exercises.map((exercise) => {
      const tracking = asTracking(exercise.tracking);
      const first = exercise.sets[0];
      const target: Target =
        tracking === "Time"
          ? "Time"
          : tracking === "Distance"
            ? "Distance"
            : "Reps";
      return {
        key: crypto.randomUUID(),
        exerciseId: exercise.exerciseId,
        name: exercise.exerciseName,
        muscleGroup: exercise.muscleGroup,
        repTracking: tracking === "WeightReps" ? "WeightReps" : "Reps",
        target,
        sets: Math.max(1, exercise.sets.length),
        reps: first?.reps ?? undefined,
        seconds: first?.durationSeconds ?? undefined,
        distanceKm:
          first?.distanceMeters != null
            ? first.distanceMeters / 1000
            : undefined,
        weightKg: first?.weightKg ?? undefined,
        restMin: 60,
        restMax: 120,
        superset: exercise.supersetWithNext,
        progression: "None",
      };
    }),
  };
}

const num = (value: string) => (value === "" ? undefined : Number(value));

export default function TemplateEditor({
  seed,
  onSaved,
  onCancel,
}: {
  seed: TemplateSeed;
  onSaved: (id: string) => void;
  onCancel: () => void;
}) {
  const [name, setName] = useState(seed.name);
  const [programName, setProgramName] = useState(seed.programName ?? "");
  const [sessionOrder, setSessionOrder] = useState(seed.sessionOrder ?? 1);
  const [notes, setNotes] = useState(seed.notes ?? "");
  const [rows, setRows] = useState<Row[]>(seed.exercises);
  const [adding, setAdding] = useState(seed.exercises.length === 0);
  const [saving, setSaving] = useState(false);
  const [error, setError] = useState<string | null>(null);

  const update = (key: string, patch: Partial<Row>) =>
    setRows((current) =>
      current.map((row) => (row.key === key ? { ...row, ...patch } : row)),
    );
  const move = (index: number, by: -1 | 1) =>
    setRows((current) => {
      const next = [...current];
      const [row] = next.splice(index, 1);
      next.splice(index + by, 0, row);
      return next;
    });

  async function save() {
    setError(null);
    if (!name.trim()) return setError("Give the template a name.");
    if (rows.length === 0) return setError("Add at least one exercise.");
    setSaving(true);
    const body = {
      id: seed.id ?? null,
      name: name.trim(),
      programName: programName.trim() || null,
      sessionOrder: programName.trim() ? sessionOrder : 0,
      notes: notes.trim() || null,
      exercises: rows.map((row, index) => ({
        exerciseId: row.exerciseId,
        sortOrder: index,
        sets: row.sets,
        repsPerSet: row.target === "Reps" ? (row.reps ?? null) : null,
        targetWeightKg:
          row.target === "Reps" && row.repTracking === "WeightReps"
            ? (row.weightKg ?? null)
            : null,
        restSecondsMin: row.restMin ?? null,
        restSecondsMax: row.restMax ?? null,
        restSecondsFailure: null,
        supersetWithNext: row.superset,
        notes: row.notes?.trim() || null,
        progressionType:
          row.target === "Reps" && row.repTracking === "WeightReps"
            ? row.progression
            : "None",
        progressionStrategy: "all",
        progressionAmountKg:
          row.progression === "None" ? null : (row.progressionKg ?? 2.5),
        targetType: row.target,
        targetSeconds: row.target === "Time" ? (row.seconds ?? null) : null,
        targetDistanceMeters:
          row.target === "Distance" && row.distanceKm != null
            ? Math.round(row.distanceKm * 1000)
            : null,
      })),
    };
    try {
      if (seed.id) {
        await clientApi(`/api/WorkoutTemplates/${seed.id}`, {
          method: "PUT",
          body,
        });
        onSaved(seed.id);
      } else {
        const created = await clientApi<{ id: string }>(
          "/api/WorkoutTemplates",
          { method: "POST", body },
        );
        onSaved(created.id);
      }
      appToast.success("Template saved");
    } catch (caught) {
      appToast.error(caught, "Could not save the template");
    } finally {
      setSaving(false);
    }
  }

  return (
    <section className="space-y-5" data-testid="template-editor">
      <header className="log-section-header">
        <h2>{seed.id ? "Edit template" : "New template"}</h2>
        <button type="button" className="btn-ghost btn-sm" onClick={onCancel}>
          Cancel
        </button>
      </header>
      <fieldset disabled={saving} className="space-y-5">
        <div className="grid gap-3 sm:grid-cols-[2fr_2fr_1fr]">
          <label>
            <span className="label">Name</span>
            <input
              className="input"
              value={name}
              maxLength={100}
              onChange={(event) => setName(event.target.value)}
              placeholder="Push day"
            />
          </label>
          <label>
            <span className="label">Program (optional)</span>
            <input
              className="input"
              value={programName}
              maxLength={100}
              onChange={(event) => setProgramName(event.target.value)}
              placeholder="My split"
            />
          </label>
          <label>
            <span className="label">Session</span>
            <input
              className="input"
              type="number"
              min={1}
              max={20}
              disabled={!programName.trim()}
              value={sessionOrder}
              onChange={(event) =>
                setSessionOrder(Math.max(1, Number(event.target.value) || 1))
              }
            />
          </label>
        </div>
        <label className="block">
          <span className="label">Notes</span>
          <input
            className="input"
            value={notes}
            maxLength={500}
            onChange={(event) => setNotes(event.target.value)}
          />
        </label>

        <ol className="border-t border-foreground">
          {rows.map((row, index) => (
            <li
              key={row.key}
              className="space-y-3 border-b border-border py-4"
              data-testid="template-row"
            >
              <div className="flex flex-wrap items-center gap-2">
                <span className="w-6 text-sm font-semibold text-muted-foreground tabular-nums">
                  {index + 1}
                </span>
                <div className="min-w-0 flex-1">
                  <strong className="block">{row.name}</strong>
                  {row.muscleGroup && (
                    <span className="text-xs text-muted-foreground">
                      {row.muscleGroup}
                    </span>
                  )}
                </div>
                <button
                  type="button"
                  className="btn-ghost btn-sm"
                  aria-label={`Move ${row.name} up`}
                  disabled={index === 0}
                  onClick={() => move(index, -1)}
                >
                  Up
                </button>
                <button
                  type="button"
                  className="btn-ghost btn-sm"
                  aria-label={`Move ${row.name} down`}
                  disabled={index === rows.length - 1}
                  onClick={() => move(index, 1)}
                >
                  Down
                </button>
                <button
                  type="button"
                  className="btn-ghost-destructive btn-sm"
                  onClick={() =>
                    setRows((current) =>
                      current.filter((item) => item.key !== row.key),
                    )
                  }
                >
                  Remove
                </button>
              </div>
              <div className="grid grid-cols-2 gap-3 sm:grid-cols-6">
                <label>
                  <span className="label">Target</span>
                  <Select
                    value={row.target}
                    onChange={(value) =>
                      update(row.key, { target: value as Target })
                    }
                    options={[
                      { value: "Reps", label: "Reps" },
                      { value: "Time", label: "Time" },
                      { value: "Distance", label: "Distance" },
                    ]}
                  />
                </label>
                <NumberField
                  label="Sets"
                  value={row.sets}
                  min={1}
                  max={50}
                  onChange={(value) =>
                    update(row.key, { sets: Math.max(1, value ?? 1) })
                  }
                />
                {row.target === "Reps" && (
                  <NumberField
                    label="Reps"
                    value={row.reps}
                    min={1}
                    max={1000}
                    onChange={(value) => update(row.key, { reps: value })}
                  />
                )}
                {row.target === "Time" && (
                  <NumberField
                    label="Seconds"
                    value={row.seconds}
                    min={1}
                    max={86400}
                    onChange={(value) => update(row.key, { seconds: value })}
                  />
                )}
                {row.target === "Distance" && (
                  <NumberField
                    label="Distance (km)"
                    value={row.distanceKm}
                    min={0.01}
                    step={0.01}
                    max={1000}
                    onChange={(value) => update(row.key, { distanceKm: value })}
                  />
                )}
                {row.target === "Reps" && row.repTracking === "WeightReps" && (
                  <NumberField
                    label="Start (kg)"
                    value={row.weightKg}
                    min={0}
                    max={1000}
                    step={0.5}
                    onChange={(value) => update(row.key, { weightKg: value })}
                  />
                )}
                <NumberField
                  label="Rest (s)"
                  value={row.restMax}
                  min={0}
                  max={3600}
                  onChange={(value) =>
                    update(row.key, {
                      restMax: value,
                      restMin:
                        value === undefined
                          ? undefined
                          : Math.min(row.restMin ?? value, value),
                    })
                  }
                />
              </div>
              <div className="flex flex-wrap items-end gap-3">
                {row.target === "Reps" && row.repTracking === "WeightReps" && (
                  <>
                    <label className="min-w-44">
                      <span className="label">Progression</span>
                      <Select
                        value={row.progression}
                        onChange={(value) =>
                          update(row.key, {
                            progression: value as Row["progression"],
                          })
                        }
                        options={[
                          { value: "None", label: "Keep the weight" },
                          {
                            value: "IncreaseAllEvenly",
                            label: "Add to every set",
                          },
                          {
                            value: "IncreaseLowestSet",
                            label: "Add to the lightest set",
                          },
                        ]}
                      />
                    </label>
                    {row.progression !== "None" && (
                      <NumberField
                        label="By (kg)"
                        value={row.progressionKg ?? 2.5}
                        min={0}
                        max={100}
                        step={0.5}
                        onChange={(value) =>
                          update(row.key, { progressionKg: value })
                        }
                      />
                    )}
                  </>
                )}
                {index < rows.length - 1 && (
                  <label className="flex min-h-11 items-center gap-2 text-sm">
                    <input
                      type="checkbox"
                      checked={row.superset}
                      onChange={(event) =>
                        update(row.key, { superset: event.target.checked })
                      }
                    />
                    Superset with the next
                  </label>
                )}
                <label className="min-w-0 flex-1">
                  <span className="label">Note</span>
                  <input
                    className="input"
                    value={row.notes ?? ""}
                    maxLength={500}
                    onChange={(event) =>
                      update(row.key, { notes: event.target.value })
                    }
                  />
                </label>
              </div>
            </li>
          ))}
        </ol>

        {adding ? (
          <ExercisePicker
            onPick={(exercise) => {
              const tracking: Tracking = asTracking(exercise.tracking);
              setRows((current) => [
                ...current,
                {
                  key: crypto.randomUUID(),
                  exerciseId: exercise.id,
                  name: exercise.name,
                  muscleGroup: exercise.muscleGroup,
                  repTracking:
                    tracking === "WeightReps" ? "WeightReps" : "Reps",
                  target:
                    tracking === "Time"
                      ? "Time"
                      : tracking === "Distance"
                        ? "Distance"
                        : "Reps",
                  sets: tracking === "Distance" ? 1 : 3,
                  reps:
                    tracking === "WeightReps" || tracking === "Reps"
                      ? 10
                      : undefined,
                  seconds: tracking === "Time" ? 30 : undefined,
                  restMin: 60,
                  restMax: 90,
                  superset: false,
                  progression: "None",
                },
              ]);
              setAdding(false);
            }}
          />
        ) : (
          <button
            type="button"
            className="btn-secondary"
            onClick={() => setAdding(true)}
          >
            Add an exercise
          </button>
        )}

        {error && (
          <p className="text-sm text-destructive" role="alert">
            {error}
          </p>
        )}
        <div className="flex gap-2">
          <button type="button" className="btn-primary" onClick={save}>
            {saving ? "Saving…" : "Save template"}
          </button>
          <button type="button" className="btn-ghost" onClick={onCancel}>
            Cancel
          </button>
        </div>
      </fieldset>
    </section>
  );
}

function NumberField({
  label,
  value,
  onChange,
  min,
  max,
  step = 1,
}: {
  label: string;
  value?: number;
  onChange: (value: number | undefined) => void;
  min?: number;
  max?: number;
  step?: number;
}) {
  return (
    <label>
      <span className="label">{label}</span>
      <input
        className="input"
        type="number"
        inputMode={step < 1 ? "decimal" : "numeric"}
        min={min}
        max={max}
        step={step}
        value={value ?? ""}
        onChange={(event) => onChange(num(event.target.value))}
      />
    </label>
  );
}
