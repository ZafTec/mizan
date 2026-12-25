"use client";

import { useId, useRef, useState, type FormEvent } from "react";
import { clientApi } from "@/lib/api.client";
import { publishLogFeedback } from "@/lib/log-feedback";
import type { GamificationFeedback } from "@/types/gamification";
import { getErrorMessage } from "@/lib/toast";
import { dateInTimeZone } from "@/lib/log-date";
import { Field } from "@/components/ui/field";
import { ErrorNote } from "@/components/ui/states";

const SECONDARY_MEASUREMENTS = [
  ["bodyFatPercentage", "Body fat (%)", 100],
  ["muscleMassKg", "Muscle mass (kg)", 1000],
  ["waistCm", "Waist (cm)", 500],
  ["hipsCm", "Hips (cm)", 500],
  ["chestCm", "Chest (cm)", 500],
  ["leftArmCm", "Left arm (cm)", 500],
  ["rightArmCm", "Right arm (cm)", 500],
  ["leftThighCm", "Left thigh (cm)", 500],
  ["rightThighCm", "Right thigh (cm)", 500],
] as const;

export default function MeasurementLogForm({
  initialDate,
  timeZone = "UTC",
  onSaved,
  onBusyChange,
}: {
  initialDate?: string;
  timeZone?: string;
  onSaved: (message: string) => void;
  onBusyChange: (busy: boolean) => void;
}) {
  const id = useId();
  const today = dateInTimeZone(timeZone);
  const [busy, setBusy] = useState(false);
  const [error, setError] = useState("");
  const savingRef = useRef(false);

  async function submit(event: FormEvent<HTMLFormElement>) {
    event.preventDefault();
    if (savingRef.current) return;
    const data = new FormData(event.currentTarget);
    const values = Object.fromEntries(
      ["weightKg", ...SECONDARY_MEASUREMENTS.map(([name]) => name)].map(
        (name) => [name, data.get(name) ? Number(data.get(name)) : null],
      ),
    );
    if (!Object.values(values).some((value) => value !== null)) {
      setError("Enter your weight or at least one body measurement.");
      return;
    }
    savingRef.current = true;
    setBusy(true);
    onBusyChange(true);
    setError("");
    try {
      const feedback = await clientApi<GamificationFeedback>(
        "/api/BodyMeasurements",
        {
          method: "POST",
          body: {
            date: data.get("date"),
            ...values,
            notes: String(data.get("notes") ?? "").trim() || null,
          },
        },
      );
      publishLogFeedback(feedback);
      onSaved("Measurement logged");
    } catch (cause) {
      setError(
        getErrorMessage(
          cause,
          "Could not save your measurement. Please try again.",
        ),
      );
    } finally {
      savingRef.current = false;
      setBusy(false);
      onBusyChange(false);
    }
  }

  return (
    <form onSubmit={submit} className="space-y-5">
      <fieldset disabled={busy} className="space-y-5">
        <div className="grid grid-cols-2 gap-3">
          <Field className="space-y-1.5" label="Date">
            <input
              id={`${id}-date`}
              name="date"
              type="date"
              required
              max={today}
              defaultValue={initialDate || today}
              className="input min-h-11 w-full min-w-0"
            />
          </Field>
          <Field className="space-y-1.5" label="Weight (kg)">
            <input
              id={`${id}-weightKg`}
              name="weightKg"
              type="number"
              inputMode="decimal"
              min="0.1"
              max="1000"
              step="0.1"
              placeholder="e.g. 72.5"
              className="input min-h-11 w-full"
            />
          </Field>
        </div>
        <details className="border-y border-border">
          <summary className="cursor-pointer py-4 text-sm font-medium">
            More body measurements
          </summary>
          <div className="grid grid-cols-2 gap-3 pb-5">
            {SECONDARY_MEASUREMENTS.map(([name, label, maximum]) => (
              <Field key={name} className="space-y-1.5" label={label}>
                <input
                  id={`${id}-${name}`}
                  name={name}
                  type="number"
                  inputMode="decimal"
                  min="0.1"
                  max={maximum}
                  step="0.1"
                  className="input min-h-11 w-full"
                />
              </Field>
            ))}
          </div>
        </details>
        <Field
          className="space-y-1.5"
          label={
            <>
              Notes{" "}
              <span className="font-normal text-muted-foreground">
                (optional)
              </span>
            </>
          }
        >
          <textarea
            id={`${id}-notes`}
            name="notes"
            rows={2}
            maxLength={1000}
            className="input w-full resize-y"
          />
        </Field>
      </fieldset>
      {error && <ErrorNote>{error}</ErrorNote>}
      <button
        type="submit"
        disabled={busy}
        className="btn-primary min-h-11 w-full"
      >
        {busy ? "Saving…" : "Log measurement"}
      </button>
    </form>
  );
}
