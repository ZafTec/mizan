"use client";

import { useId, useState } from "react";
import { getErrorMessage } from "@/lib/toast";
import { Field } from "@/components/ui/field";
import { ErrorNote } from "@/components/ui/states";

export function ItemForm({
  initial,
  title,
  onSubmit,
  onCancel,
  onRemove,
}: {
  initial: { name: string; amount: string; unit: string };
  title: string;
  onSubmit: (value: {
    name: string;
    amount: string;
    unit: string;
  }) => Promise<void>;
  onCancel: () => void;
  /** Editing an item: removing it is part of the form, not a button on every row (#227). */
  onRemove?: () => Promise<void>;
}) {
  const id = useId();
  const [value, setValue] = useState(initial);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);
  return (
    <form
      aria-label={title}
      className="flex flex-wrap items-end gap-3 border-b border-border py-4"
      onSubmit={async (event) => {
        event.preventDefault();
        if (!value.name.trim()) {
          setError("Name the item.");
          return;
        }
        if (value.amount && !(Number(value.amount) > 0)) {
          setError("Amount must be above zero.");
          return;
        }
        setBusy(true);
        setError(null);
        try {
          await onSubmit(value);
        } catch (caught) {
          setError(getErrorMessage(caught, "Could not save the item"));
          setBusy(false);
        }
      }}
    >
      <Field className="min-w-0 flex-1 basis-40" label="Item">
        <input
          id={`${id}-name`}
          type="text"
          className="input w-full"
          value={value.name}
          onChange={(event) => setValue({ ...value, name: event.target.value })}
          placeholder="Tomatoes"
        />
      </Field>
      <Field className="w-24" label="Amount">
        <input
          id={`${id}-amount`}
          type="number"
          inputMode="decimal"
          min={0}
          step="any"
          className="input tabular-nums w-full"
          value={value.amount}
          onChange={(event) =>
            setValue({ ...value, amount: event.target.value })
          }
        />
      </Field>
      <Field className="w-24" label="Unit">
        <input
          id={`${id}-unit`}
          type="text"
          className="input w-full"
          value={value.unit}
          onChange={(event) => setValue({ ...value, unit: event.target.value })}
          placeholder="g, kg, lb, pieces"
        />
      </Field>
      <div className="flex gap-2">
        <button
          type="submit"
          className="btn-primary btn-sm min-h-11"
          disabled={busy}
        >
          Save item
        </button>
        <button
          type="button"
          className="btn-ghost btn-sm min-h-11"
          onClick={onCancel}
        >
          Cancel
        </button>
        {onRemove && (
          <button
            type="button"
            className="btn-ghost-destructive btn-sm min-h-11"
            disabled={busy}
            onClick={async () => {
              setBusy(true);
              try {
                await onRemove();
              } catch (caught) {
                setError(getErrorMessage(caught, "Could not remove the item"));
                setBusy(false);
              }
            }}
          >
            Remove
          </button>
        )}
      </div>
      {error && <ErrorNote className="basis-full">{error}</ErrorNote>}
    </form>
  );
}
