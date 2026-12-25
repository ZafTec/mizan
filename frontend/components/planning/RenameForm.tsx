"use client";

import { useState } from "react";
import { Field } from "@/components/ui/field";
import { appToast } from "@/lib/toast";

/** Changes a shopping list's name in place of its title. */
export function RenameForm({
  name: current,
  onSave,
  onCancel,
}: {
  name: string;
  onSave: (name: string) => Promise<void>;
  onCancel: () => void;
}) {
  const [name, setName] = useState(current);
  const [busy, setBusy] = useState(false);

  const submit = async (event: React.FormEvent) => {
    event.preventDefault();
    if (!name.trim()) return;
    setBusy(true);
    try {
      await onSave(name.trim());
    } catch (error) {
      appToast.error(error, "Could not rename the list");
      setBusy(false);
    }
  };

  return (
    <form onSubmit={submit} className="mt-1 flex flex-wrap gap-2">
      <Field className="min-w-0 flex-1" label="List name" hideLabel>
        <input
          type="text"
          className="input"
          value={name}
          onChange={(event) => setName(event.target.value)}
          autoFocus
        />
      </Field>
      <button type="submit" className="btn-primary btn-sm" disabled={busy}>
        Save name
      </button>
      <button type="button" className="btn-ghost btn-sm" onClick={onCancel}>
        Cancel
      </button>
    </form>
  );
}
