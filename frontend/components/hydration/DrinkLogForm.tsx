"use client";

import { useRef, useState, type FormEvent } from "react";
import { Field } from "@/components/ui/field";
import { ErrorNote } from "@/components/ui/states";
import { dateInTimeZone } from "@/lib/log-date";
import { getErrorMessage } from "@/lib/toast";
import { drinkVolume, logDrink, type Drink } from "@/lib/api/hydration";
import { VolumeField } from "./VolumeField";

export const VOLUME_NEEDED = "Give the amount in ml, from 1 to 5,000.";

/** Any drink by its volume (#88): an amount, what it was, and the day. */
export default function DrinkLogForm({
  initialDate,
  timeZone = "UTC",
  onSaved,
  onBusyChange,
}: {
  initialDate?: string;
  timeZone?: string;
  onSaved: (drink: Drink) => void;
  onBusyChange: (busy: boolean) => void;
}) {
  const today = dateInTimeZone(timeZone);
  const [volume, setVolume] = useState("");
  const [name, setName] = useState("");
  const [date, setDate] = useState(initialDate || today);
  const [invalid, setInvalid] = useState<string | null>(null);
  const [error, setError] = useState("");
  const [busy, setBusy] = useState(false);
  // The form saves one drink, so every try of it carries one key.
  const key = useRef<string | null>(null);

  async function submit(event: FormEvent) {
    event.preventDefault();
    if (busy) return;
    const volumeMl = drinkVolume(volume);
    setInvalid(volumeMl ? null : VOLUME_NEEDED);
    if (!volumeMl) return;
    setBusy(true);
    onBusyChange(true);
    setError("");
    try {
      key.current ??= crypto.randomUUID();
      const { drink } = await logDrink(
        { volumeMl, name: name.trim() || null, date },
        key.current,
      );
      onSaved(drink);
    } catch (cause) {
      setError(getErrorMessage(cause, "Could not save your drink. Try again."));
    } finally {
      setBusy(false);
      onBusyChange(false);
    }
  }

  function changed() {
    // Another drink than the one that failed is a new write.
    key.current = null;
    setInvalid(null);
  }

  return (
    <form onSubmit={submit} className="space-y-5" noValidate>
      <fieldset disabled={busy} className="space-y-5">
        <VolumeField
          value={volume}
          onChange={(value) => {
            changed();
            setVolume(value);
          }}
          error={invalid}
        />
        <div className="grid grid-cols-2 gap-3">
          <Field label="Drink">
            <input
              value={name}
              onChange={(event) => {
                changed();
                setName(event.target.value);
              }}
              maxLength={100}
              autoComplete="off"
              placeholder="Water"
              className="input min-h-11 w-full min-w-0"
            />
          </Field>
          <Field label="Day">
            <input
              type="date"
              required
              max={today}
              value={date}
              onChange={(event) => {
                if (!event.target.value) return;
                changed();
                setDate(event.target.value);
              }}
              className="input min-h-11 w-full min-w-0"
            />
          </Field>
        </div>
      </fieldset>
      <p className="text-xs text-muted-foreground">
        This counts the volume only. Log a drink with calories as a meal, and it
        counts in both.
      </p>
      {error && <ErrorNote>{error}</ErrorNote>}
      <button
        type="submit"
        disabled={busy}
        className="btn-primary min-h-11 w-full"
      >
        {busy ? "Saving…" : "Log drink"}
      </button>
    </form>
  );
}
