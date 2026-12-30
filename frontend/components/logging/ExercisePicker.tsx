"use client";

import { useEffect, useState } from "react";
import { clientApi } from "@/lib/api.client";
import { appToast } from "@/lib/toast";
import {
  asTracking,
  TRACKING_LABELS,
  type Tracking,
} from "@/lib/workouts/sets";
import type { ExerciseDto } from "@/types/workout";
import { Select } from "@/components/ui/select";
import { Icon } from "@/components/ui/icon";
import { Field } from "@/components/ui/field";

/** An exercise as the search, the recent list and a new one give it. */
export type PickedExercise = {
  id: string;
  name: string;
  category: string;
  muscleGroup?: string | null;
  tracking: string;
};

const MUSCLES = [
  "Chest",
  "Back",
  "Shoulders",
  "Arms",
  "Legs",
  "Glutes",
  "Hamstrings",
  "Core",
  "Full Body",
  "Cardio",
];

export default function ExercisePicker({
  onPick,
  recent = [],
}: {
  onPick: (exercise: PickedExercise) => void;
  /** Offered before any search. */
  recent?: PickedExercise[];
}) {
  const [search, setSearch] = useState("");
  const [muscle, setMuscle] = useState("");
  // Results belong to the query that found them, so a cleared or changed search shows none.
  const [found, setFound] = useState<{
    query: string;
    items: ExerciseDto[];
  } | null>(null);
  const query = `${search.trim()}|${muscle}`;
  const searched = found?.query === query && query !== "|";
  const results = searched ? found.items : [];
  const [showCreate, setShowCreate] = useState(false);

  // Search as the person types, after a short pause, or as soon as a muscle is picked.
  useEffect(() => {
    const term = search.trim();
    if (!term && !muscle) return;
    const key = `${term}|${muscle}`;
    let current = true;
    const timer = window.setTimeout(() => {
      const params = new URLSearchParams({ pageSize: "24" });
      if (term) params.set("searchTerm", term);
      if (muscle) params.set("muscleGroup", muscle);
      clientApi<{ items: ExerciseDto[] }>(`/api/Exercises?${params}`)
        .then((result) => {
          if (current) setFound({ query: key, items: result.items });
        })
        .catch((error) => {
          if (current) appToast.error(error, "Could not search exercises");
        });
    }, 250);
    return () => {
      current = false;
      window.clearTimeout(timer);
    };
  }, [search, muscle]);

  function add(exercise: PickedExercise) {
    onPick(exercise);
    setFound(null);
    setSearch("");
    setMuscle("");
  }

  const showRecent = !search.trim() && !muscle && recent.length > 0;
  const list: PickedExercise[] = showRecent ? recent : results;

  return (
    <div className="card p-4" data-testid="exercise-picker">
      <div className="directory-search !mb-3 max-w-none">
        <Icon name="search" size={16} aria-hidden="true" />
        <input
          value={search}
          onChange={(event) => setSearch(event.target.value)}
          onKeyDown={(event) => {
            if (event.key === "Enter") event.preventDefault();
          }}
          placeholder="Search exercises"
          aria-label="Search exercises"
        />
      </div>
      <div
        className="flex gap-1.5 overflow-x-auto pb-1"
        role="group"
        aria-label="Muscle group"
      >
        {MUSCLES.map((name) => (
          <button
            key={name}
            type="button"
            aria-pressed={muscle === name}
            className={`shrink-0 rounded-[3px] border px-3 py-1.5 text-xs font-medium ${muscle === name ? "border-foreground bg-foreground text-background" : "border-border text-muted-foreground hover:text-foreground"}`}
            onClick={() => setMuscle(muscle === name ? "" : name)}
          >
            {name}
          </button>
        ))}
      </div>
      {showRecent && <p className="eyebrow mt-3">Recent</p>}
      {list.length > 0 && (
        <ul className="mt-2 border-t border-border">
          {list.map((exercise) => (
            <li key={exercise.id}>
              <button
                type="button"
                className="ledger-row w-full text-left hover:bg-muted"
                onClick={() => add(exercise)}
              >
                <span className="min-w-0 flex-1 px-1">
                  <strong className="block text-sm">{exercise.name}</strong>
                  <span className="text-xs text-muted-foreground">
                    {[
                      exercise.muscleGroup,
                      TRACKING_LABELS[asTracking(exercise.tracking)],
                    ]
                      .filter(Boolean)
                      .join(" · ")}
                  </span>
                </span>
                <span className="px-2 text-sm font-medium text-teal">Add</span>
              </button>
            </li>
          ))}
        </ul>
      )}
      {searched && results.length === 0 && (
        <p className="mt-3 text-sm text-muted-foreground">
          Nothing matches that.
        </p>
      )}
      {(searched || search.trim()) && !showCreate && (
        <button
          type="button"
          className="text-link mt-2"
          onClick={() => setShowCreate(true)}
        >
          Can&apos;t find it? Create exercise
        </button>
      )}
      {showCreate && (
        <CreateExercise
          initialName={search}
          initialMuscle={muscle}
          onClose={() => setShowCreate(false)}
          onCreated={add}
        />
      )}
    </div>
  );
}

const EQUIPMENT = [
  "Bodyweight",
  "Barbell",
  "Dumbbell",
  "Kettlebell",
  "Cable",
  "Machine",
  "Band",
  "Other",
];

function CreateExercise({
  initialName,
  initialMuscle,
  onClose,
  onCreated,
}: {
  initialName: string;
  initialMuscle: string;
  onClose: () => void;
  onCreated: (exercise: PickedExercise) => void;
}) {
  const [name, setName] = useState(initialName);
  const [category, setCategory] = useState("Strength");
  const [muscleGroup, setMuscleGroup] = useState(initialMuscle);
  const [equipment, setEquipment] = useState("Bodyweight");
  const [saving, setSaving] = useState(false);

  async function create() {
    setSaving(true);
    try {
      const result = await clientApi<{ id: string; name: string }>(
        "/api/Exercises",
        {
          method: "POST",
          body: {
            name: name.trim(),
            category,
            muscleGroup: muscleGroup || null,
            equipment: equipment === "Other" ? null : equipment,
          },
        },
      );
      onCreated({
        id: result.id,
        name: result.name,
        category,
        muscleGroup,
        tracking: guessTracking(category, equipment),
      });
      onClose();
    } catch (error) {
      appToast.error(error, "Could not create exercise");
    } finally {
      setSaving(false);
    }
  }

  return (
    <div className="mt-4 grid gap-3 border-t border-foreground pt-4">
      <h3 className="font-semibold">Create custom exercise</h3>
      <Field label="Name">
        <input
          className="input"
          value={name}
          onChange={(event) => setName(event.target.value)}
          onKeyDown={(event) => {
            // The picker sits in a form that saves the whole workout.
            if (event.key === "Enter") event.preventDefault();
          }}
          placeholder="Exercise name"
        />
      </Field>
      <div className="grid gap-3 sm:grid-cols-3">
        <Field label="Kind">
          <Select
            value={category}
            onChange={setCategory}
            options={["Strength", "Cardio", "Flexibility", "Balance"].map(
              (value) => ({ value, label: value }),
            )}
          />
        </Field>
        <Field label="Equipment">
          <Select
            value={equipment}
            onChange={setEquipment}
            options={EQUIPMENT.map((value) => ({ value, label: value }))}
          />
        </Field>
        <Field label="Muscle group">
          <Select
            value={muscleGroup}
            onChange={setMuscleGroup}
            placeholder="Choose"
            options={MUSCLES.map((value) => ({ value, label: value }))}
          />
        </Field>
      </div>
      <p className="text-xs text-muted-foreground">
        Logged as{" "}
        {TRACKING_LABELS[guessTracking(category, equipment)].toLowerCase()}; you
        can change that below.
      </p>
      <div className="flex gap-2">
        <button
          type="button"
          className="btn-primary btn-sm"
          onClick={create}
          disabled={!name.trim() || saving}
        >
          {saving ? "Creating…" : "Create and add"}
        </button>
        <button type="button" className="btn-ghost btn-sm" onClick={onClose}>
          Cancel
        </button>
      </div>
    </div>
  );
}

/** What the API will answer for a new exercise, shown before it is saved. */
function guessTracking(category: string, equipment: string): Tracking {
  if (category === "Cardio") return "Distance";
  if (category === "Flexibility" || category === "Balance") return "Time";
  return equipment === "Bodyweight" ? "Reps" : "WeightReps";
}
