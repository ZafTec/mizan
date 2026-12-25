"use client";

import { Field } from "@/components/ui/field";
import { BOTTLE_ML, GLASS_ML, formatMl } from "@/lib/api/hydration";

const USUAL = [
  ["Glass", GLASS_ML],
  ["Bottle", BOTTLE_ML],
] as const;

/** The two usual amounts as buttons, for a drink whose volume is not known. */
export function UsualVolumes({
  name,
  disabled,
  onPick,
}: {
  name: string;
  disabled?: boolean;
  onPick: (volumeMl: number) => void;
}) {
  return (
    <div role="group" aria-label={`How much ${name}?`} className="flex gap-2">
      {USUAL.map(([label, volume]) => (
        <button
          key={label}
          type="button"
          disabled={disabled}
          onClick={() => onPick(volume)}
          className="min-h-11 flex-1 rounded-sm border border-border px-3 text-sm hover:bg-muted disabled:opacity-60"
        >
          {label}{" "}
          <span className="text-xs text-muted-foreground tabular-nums">
            {formatMl(volume)}
          </span>
        </button>
      ))}
    </div>
  );
}

/** A drink's volume: typed in ml, or one of the usual amounts. */
export function VolumeField({
  value,
  onChange,
  error,
  autoFocus,
}: {
  value: string;
  onChange: (value: string) => void;
  error?: string | null;
  autoFocus?: boolean;
}) {
  return (
    <div className="space-y-3">
      <Field label="Amount (ml)" error={error}>
        <input
          type="number"
          inputMode="numeric"
          min={1}
          step="any"
          placeholder="e.g. 330"
          className="input min-h-11 w-full tabular-nums"
          value={value}
          onChange={(event) => onChange(event.target.value)}
          autoFocus={autoFocus}
        />
      </Field>
      <UsualVolumes
        name="did you drink"
        onPick={(volume) => onChange(String(volume))}
      />
    </div>
  );
}
