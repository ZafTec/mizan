"use client";

import { useId, useState } from "react";
import type { MealPlanDetail } from "@/lib/api/mealPlans";
import { getErrorMessage } from "@/lib/toast";
import { Field } from "@/components/ui/field";
import { Select } from "@/components/ui/select";
import { ErrorNote } from "@/components/ui/states";
import { dayOptions } from "./EntryForm";

export function SessionForm({
  plan,
  initial,
  onSubmit,
  onCancel,
  title,
}: {
  plan: MealPlanDetail;
  initial: { dayIndex: number; title: string; notes: string };
  onSubmit: (value: {
    dayIndex: number;
    title: string;
    notes: string;
  }) => Promise<void>;
  onCancel: () => void;
  title: string;
}) {
  const id = useId();
  const [value, setValue] = useState(initial);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  return (
    <form
      aria-label={title}
      className="space-y-4 border-b border-border py-5"
      onSubmit={async (event) => {
        event.preventDefault();
        if (!value.title.trim()) {
          setError("Give the session a title.");
          return;
        }
        setBusy(true);
        setError(null);
        try {
          await onSubmit(value);
        } catch (caught) {
          setError(getErrorMessage(caught, "Could not save the session"));
          setBusy(false);
        }
      }}
    >
      <p className="font-medium">{title}</p>
      <div className="grid grid-cols-1 gap-4 sm:grid-cols-3">
        <Field className="sm:col-span-2" label="Title">
          <input
            id={`${id}-title`}
            type="text"
            className="input w-full"
            value={value.title}
            onChange={(event) =>
              setValue({ ...value, title: event.target.value })
            }
            placeholder="Sunday batch"
          />
        </Field>
        <Field label="Day">
          <Select
            id={`${id}-day`}
            value={String(value.dayIndex)}
            onChange={(next) => setValue({ ...value, dayIndex: Number(next) })}
            options={dayOptions(plan)}
          />
        </Field>
      </div>
      <Field label="Notes">
        <input
          id={`${id}-notes`}
          type="text"
          className="input w-full"
          value={value.notes}
          onChange={(event) =>
            setValue({ ...value, notes: event.target.value })
          }
        />
      </Field>
      {error && <ErrorNote>{error}</ErrorNote>}
      <div className="flex gap-2">
        <button
          type="submit"
          className="btn-primary btn-sm min-h-11"
          disabled={busy}
        >
          Save session
        </button>
        <button
          type="button"
          className="btn-ghost btn-sm min-h-11"
          onClick={onCancel}
        >
          Cancel
        </button>
      </div>
    </form>
  );
}
