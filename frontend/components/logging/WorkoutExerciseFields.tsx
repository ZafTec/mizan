import { Trash2 } from "lucide-react";
import { Select } from "@/components/ui/select";
import { Field } from "@/components/ui/field";
import { addSet, trackAs, type EntryExercise } from "@/lib/workouts/entry";
import { asTracking, TRACKING_LABELS } from "@/lib/workouts/sets";
import { SET_COLUMNS, setGrid, WorkoutSetRow } from "./WorkoutSetRow";

/** One exercise of a workout being logged or corrected, with its sets. */
export function WorkoutExerciseFields({
  exercise,
  onChange,
  onRemove,
}: {
  exercise: EntryExercise;
  onChange: (exercise: EntryExercise) => void;
  onRemove: () => void;
}) {
  return (
    <section
      aria-label={exercise.name}
      className="border-t border-foreground pt-3"
    >
      <header className="flex items-center gap-2">
        <h3 className="min-w-0 flex-1 font-semibold">{exercise.name}</h3>
        <button
          type="button"
          className="icon-button-destructive"
          aria-label={`Remove ${exercise.name}`}
          onClick={onRemove}
        >
          <Trash2 size={15} aria-hidden="true" />
        </button>
      </header>
      <Field label={`How ${exercise.name} is recorded`} hideLabel>
        <Select
          value={exercise.tracking}
          onChange={(value) => onChange(trackAs(exercise, asTracking(value)))}
          options={Object.entries(TRACKING_LABELS).map(([value, label]) => ({
            value,
            label,
          }))}
        />
      </Field>
      {exercise.sets.length > 0 && (
        <div
          aria-hidden="true"
          className={`mt-3 grid ${setGrid(exercise.tracking)} gap-2 text-xs text-muted-foreground`}
        >
          <span>Set</span>
          {SET_COLUMNS[exercise.tracking].map((column) => (
            <span key={column.measure} className="text-center">
              {column.heading}
            </span>
          ))}
        </div>
      )}
      <ol>
        {exercise.sets.map((set, index) => (
          <WorkoutSetRow
            key={set.key}
            exerciseName={exercise.name}
            tracking={exercise.tracking}
            set={set}
            number={index + 1}
            onChange={(patch) =>
              onChange({
                ...exercise,
                sets: exercise.sets.map((item) =>
                  item.key === set.key ? { ...item, ...patch } : item,
                ),
              })
            }
            onRemove={() =>
              onChange({
                ...exercise,
                sets: exercise.sets.filter((item) => item.key !== set.key),
              })
            }
          />
        ))}
      </ol>
      <button
        type="button"
        className="text-link min-h-11"
        aria-label={`Add a set to ${exercise.name}`}
        onClick={() => onChange(addSet(exercise))}
      >
        Add set
      </button>
    </section>
  );
}
