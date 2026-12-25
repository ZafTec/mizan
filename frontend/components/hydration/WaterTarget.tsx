"use client";

import { useState, type FormEvent } from "react";
import { Field } from "@/components/ui/field";
import { Modal } from "@/components/ui/dialog";
import { ErrorNote } from "@/components/ui/states";
import { getErrorMessage } from "@/lib/toast";
import {
  MAX_TARGET_ML,
  MIN_TARGET_ML,
  setWaterTarget,
} from "@/lib/api/hydration";

/** The person's own daily target. Mizan names no amount as the right one for anybody. */
export default function WaterTarget({
  targetMl,
  onSaved,
  onClose,
}: {
  targetMl: number;
  onSaved: () => void;
  onClose: () => void;
}) {
  const [target, setTarget] = useState(String(targetMl));
  const [invalid, setInvalid] = useState<string | null>(null);
  const [error, setError] = useState("");
  const [busy, setBusy] = useState(false);

  async function save(event: FormEvent) {
    event.preventDefault();
    const value = Math.round(Number(target));
    if (!(value >= MIN_TARGET_ML && value <= MAX_TARGET_ML)) {
      setInvalid(
        `Give a target from ${MIN_TARGET_ML} to ${MAX_TARGET_ML.toLocaleString()} ml.`,
      );
      return;
    }
    setBusy(true);
    setInvalid(null);
    setError("");
    try {
      await setWaterTarget(value);
      onSaved();
      onClose();
    } catch (cause) {
      setError(getErrorMessage(cause, "Could not save your target."));
    } finally {
      setBusy(false);
    }
  }

  return (
    <Modal
      open
      onClose={onClose}
      title="Your water target"
      description="How much you want to drink a day, all drinks together."
      closeOnOverlayClick={!busy}
    >
      <form onSubmit={save} className="space-y-4" noValidate>
        <Field label="Daily target (ml)" error={invalid}>
          <input
            type="number"
            inputMode="numeric"
            min={MIN_TARGET_ML}
            max={MAX_TARGET_ML}
            step="any"
            className="input min-h-11 w-full tabular-nums"
            value={target}
            onChange={(event) => setTarget(event.target.value)}
          />
        </Field>
        {error && <ErrorNote>{error}</ErrorNote>}
        <div className="flex gap-3">
          <button
            type="submit"
            className="btn-primary min-h-11 flex-1"
            disabled={busy}
          >
            {busy ? "Saving…" : "Save target"}
          </button>
          <button
            type="button"
            className="btn-ghost min-h-11"
            onClick={onClose}
          >
            Cancel
          </button>
        </div>
      </form>
    </Modal>
  );
}
